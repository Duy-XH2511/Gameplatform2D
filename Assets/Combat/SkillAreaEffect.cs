using System.Collections.Generic;
using UnityEngine;

// Released effects own their lifetime so summons and beams can finish after a weapon swap.
public sealed class SkillAreaEffect : MonoBehaviour
{
    private WeaponSkill skill;
    private Enemy trackedTarget;
    private LineRenderer ring;
    private Transform summonVisual;
    private Vector3 visualOffset;
    private int beamFacing;
    private float beamMuzzleOffset;
    private float beamRange;
    private float beamArtReach;
    private float beamHeightOffset;
    private bool IsFalling => skill.Kind == WeaponSkillKind.Summon && skill.Motion == SummonMotion.Falling;
    private bool released;
    private bool impacted;
    private float elapsed;

    public static SkillAreaEffect Create(Vector3 position, WeaponSkill settings, Material material,
        Enemy target = null, int facing = 1, float muzzleOffset = 0f)
    {
        GameObject root = new GameObject(settings.SkillName);
        root.transform.position = position;
        SkillAreaEffect effect = root.AddComponent<SkillAreaEffect>();
        effect.skill = settings;
        bool isBeam = settings.Kind == WeaponSkillKind.Beam;
        effect.beamFacing = isBeam ? facing : 0;
        effect.beamMuzzleOffset = Mathf.Max(0f, muzzleOffset);
        effect.beamRange = effect.beamArtReach = settings.Range;
        effect.ring = effect.CreateLine("Warning", material, 0.045f);
        effect.ring.enabled = settings.ShowWarning && !isBeam;
        effect.ring.loop = true;
        effect.ring.positionCount = 48;
        effect.DrawRing(settings.Radius);
        effect.SetRingAlpha(0.55f);
        if (settings.Kind == WeaponSkillKind.Summon || isBeam)
        {
            if (!isBeam)
            {
                effect.trackedTarget = settings.FollowTargetUntilImpact ? target : null;
                effect.UpdateGroundOffset();
            }
            GameObject visual = new GameObject("SummonVisual");
            visual.transform.SetParent(root.transform, false);
            if (isBeam) visual.transform.localScale = new Vector3(facing, 1f, 1f);
            visual.SetActive(false);
            effect.summonVisual = visual.transform;
            if (settings.EffectPrefab != null)
            {
                GameObject instance = Instantiate(settings.EffectPrefab, visual.transform, false);
                if (!settings.UseEffectPrefabTransform)
                {
                    instance.transform.localPosition = Vector3.zero;
                    instance.transform.localScale = Vector3.Scale(instance.transform.localScale, settings.EffectPrefabScale);
                }
                if (isBeam)
                {
                    // The sprite's forward extent can differ from the configured damage range.
                    effect.beamArtReach = effect.MeasurePrefabBeamReach(instance);
                    if (settings.UseEffectPrefabTransform) effect.beamRange = effect.beamArtReach;
                    effect.beamHeightOffset = effect.transform.InverseTransformPoint(instance.transform.position).y;
                }
                instance.SetActive(true);
                foreach (SpellProjectile projectile in instance.GetComponentsInChildren<SpellProjectile>(true))
                {
                    projectile.enabled = false;
                    Destroy(projectile);
                }
                foreach (Collider2D collider in instance.GetComponentsInChildren<Collider2D>(true))
                    collider.enabled = false;
                foreach (Rigidbody2D body in instance.GetComponentsInChildren<Rigidbody2D>(true))
                    body.simulated = false;
            }
            else if (settings.EffectSprite != null)
            {
                SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sprite = settings.EffectSprite;
                renderer.sharedMaterial = material;
                renderer.color = settings.EffectColor;
                renderer.sortingOrder = 15;
                visual.transform.localRotation = Quaternion.Euler(0f, 0f, settings.EffectRotation);
                Vector3 bounds = renderer.sprite.bounds.size;
                visual.transform.localScale = new Vector3(
                    Mathf.Max(0.01f, settings.EffectSize.x) / bounds.x,
                    Mathf.Max(0.01f, settings.EffectSize.y) / bounds.y, 1f);
            }
            else
            {
                LineRenderer beam = effect.CreateLine("MagicColumn", material, settings.Radius * 0.45f);
                beam.transform.SetParent(visual.transform, false);
                beam.positionCount = 2;
                beam.SetPosition(0, Vector3.zero);
                beam.SetPosition(1, Vector3.up * 1.5f);
            }
        }
        return effect;
    }

    public void Release()
    {
        if (released) return;
        UpdateTrackedTarget();
        released = true;
        elapsed = 0f;
        SetRingAlpha(1f);
        if (summonVisual == null)
            Impact();
        else
        {
            summonVisual.localPosition = visualOffset + (IsFalling ? Vector3.up * skill.DropHeight : Vector3.zero);
            summonVisual.gameObject.SetActive(true);
            if (skill.ImpactDelay <= 0f) Impact();
            else if (beamFacing != 0) UpdateBeamReach();
        }
    }

    private void Update()
    {
        if (!impacted) UpdateTrackedTarget();
        if (!released) return;
        elapsed += Time.deltaTime;
        if (!impacted)
        {
            if (elapsed >= skill.ImpactDelay)
            {
                summonVisual.localPosition = visualOffset;
                Impact();
            }
            else if (beamFacing != 0)
            {
                UpdateBeamReach();
            }
            else
            {
                float height = IsFalling
                    ? Mathf.Lerp(skill.DropHeight, 0f, elapsed / skill.FallDuration)
                    : 0f;
                summonVisual.localPosition = visualOffset + Vector3.up * height;
            }
            return;
        }
        const float fadeDuration = 0.25f;
        DrawRing(skill.Radius * (1f + elapsed * 0.8f));
        SetRingAlpha(1f - elapsed / fadeDuration);
        if (elapsed >= skill.EffectDuration) Destroy(gameObject);
    }

    private void UpdateTrackedTarget()
    {
        if (trackedTarget == null) return;
        if (!trackedTarget.gameObject.activeInHierarchy || trackedTarget.Health.IsDead)
        {
            trackedTarget = null;
            return;
        }

        transform.position = trackedTarget.transform.position;
        UpdateGroundOffset();
    }

    private void UpdateGroundOffset()
    {
        if (!skill.SnapVisualToGround) return;
        Vector3 position = transform.position;
        RaycastHit2D ground = Physics2D.Raycast((Vector2)position + Vector2.up * 0.05f,
            Vector2.down, 20f, skill.GroundLayers);
        visualOffset = ground.collider != null
            ? Vector3.up * (ground.point.y + 0.02f - position.y)
            : Vector3.zero;
    }

    private void Impact()
    {
        impacted = true;
        trackedTarget = null;
        elapsed = 0f;
        if (beamFacing != 0)
        {
            Enemy target = UpdateBeamReach();
            if (target != null)
                target.TakeDamage(skill.Damage, (Vector2)transform.position - Vector2.right * beamFacing * beamMuzzleOffset);
            return;
        }

        var hitEnemies = new HashSet<Enemy>();
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(transform.position, skill.Radius))
        {
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.Health.IsDead) continue;
            if (hitEnemies.Add(enemy))
                enemy.TakeDamage(skill.Damage, transform.position);
        }
    }

    private Enemy UpdateBeamReach()
    {
        const float castHalfWidth = 0.01f;
        Vector2 direction = Vector2.right * beamFacing;
        // Start the leading edge at the caster so a blocker between the caster and muzzle counts.
        Vector2 origin = (Vector2)transform.position + Vector2.up * beamHeightOffset - direction * (beamMuzzleOffset + castHalfWidth);
        Vector2 size = new Vector2(castHalfWidth * 2f, skill.Radius * 2f);
        float closestDistance = float.PositiveInfinity;
        Enemy target = null;
        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(origin, size, 0f, direction, beamRange + beamMuzzleOffset))
        {
            if (hit.distance > closestDistance)
                continue;

            Collider2D collider = hit.collider;
            Enemy enemy = collider.GetComponentInParent<Enemy>();
            if (enemy != null)
            {
                if (enemy.Health.IsDead || (hit.distance == closestDistance && target == null))
                    continue;
            }
            else if (collider.isTrigger || collider.GetComponentInParent<Player>() != null ||
                collider.GetComponentInParent<Weapon>() != null)
            {
                continue;
            }

            closestDistance = hit.distance;
            target = enemy;
        }

        float visibleReach = Mathf.Clamp(closestDistance - beamMuzzleOffset, 0f, beamRange);
        summonVisual.localScale = new Vector3(beamFacing * visibleReach / beamArtReach, 1f, 1f);
        return target;
    }

    private float MeasurePrefabBeamReach(GameObject instance)
    {
        float reach = 0f;
        foreach (SpriteRenderer renderer in instance.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (renderer.sprite == null) continue;
            Bounds bounds = renderer.sprite.bounds;
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (i & 2) == 0 ? bounds.min.y : bounds.max.y, 0f);
                Vector3 point = transform.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                reach = Mathf.Max(reach, point.x * beamFacing);
            }
        }
        return reach > 0.01f ? reach : skill.Range;
    }

    private LineRenderer CreateLine(string lineName, Material material, float width)
    {
        GameObject root = new GameObject(lineName);
        root.transform.SetParent(transform, false);
        LineRenderer line = root.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.sharedMaterial = material;
        line.startWidth = line.endWidth = width;
        line.startColor = line.endColor = skill.EffectColor;
        line.sortingOrder = 14;
        return line;
    }

    private void DrawRing(float radius)
    {
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / ring.positionCount;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
        }
    }

    private void SetRingAlpha(float alpha)
    {
        Color color = skill.EffectColor;
        color.a *= Mathf.Clamp01(alpha);
        ring.startColor = ring.endColor = color;
    }
}
