using System.Collections.Generic;
using UnityEngine;

// A swing follows locomotion; the weapon owns cancellation and the per-swing hit list.
public sealed class MeleeSlash : MonoBehaviour
{
    private Weapon source;
    private WeaponSkill skill;
    private LineRenderer arc;
    private float startedAt;
    private readonly HashSet<Enemy> hitEnemies = new HashSet<Enemy>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private static readonly int BlockingLayers = (1 << 6) | (1 << 7);

    public static MeleeSlash Create(Weapon weapon, WeaponSkill settings, SpriteRenderer renderer)
    {
        GameObject root = new GameObject(settings.SkillName + " Slash");
        MeleeSlash slash = root.AddComponent<MeleeSlash>();
        slash.source = weapon;
        slash.skill = settings;
        slash.startedAt = Time.time;
        slash.arc = root.AddComponent<LineRenderer>();
        slash.arc.sharedMaterial = renderer.sharedMaterial;
        slash.arc.sortingLayerID = renderer.sortingLayerID;
        slash.arc.sortingOrder = renderer.sortingOrder + 1;
        slash.arc.useWorldSpace = false;
        slash.arc.positionCount = 20;
        slash.arc.numCapVertices = 3;
        slash.arc.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 0.14f), new Keyframe(1f, 0f));
        slash.UpdateSlash();
        return slash;
    }

    private void LateUpdate() => UpdateSlash();

    private void UpdateSlash()
    {
        if (source == null || !source.isActiveAndEnabled || source.Owner == null ||
            source.Owner.Health.IsDead || source.Owner.EquippedWeapon != source || !source.IsMeleeCasting)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        Player owner = source.Owner;
        int facing = owner.FacingDirection;
        Vector2 origin = owner.transform.position;
        transform.position = origin + Vector2.up * 0.1f;
        transform.localScale = new Vector3(facing, 1f, 1f);
        float elapsed = Time.time - startedAt;
        float progress = Mathf.Clamp01(elapsed / skill.ActiveDuration);
        float reach = skill.ForwardOffset + skill.Radius * 0.45f;
        for (int i = 0; i < arc.positionCount; i++)
        {
            float angle = Mathf.Lerp(95f, Mathf.Lerp(15f, -75f, progress), i / (float)(arc.positionCount - 1)) * Mathf.Deg2Rad;
            arc.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * reach);
        }
        Color color = skill.EffectColor;
        color.a *= 1f - Mathf.Clamp01((elapsed - skill.ActiveDuration) / 0.08f);
        arc.startColor = arc.endColor = color;
        if (elapsed >= skill.ActiveDuration + 0.08f)
        {
            Destroy(gameObject);
            return;
        }
        if (elapsed >= skill.ActiveDuration) return;

        Vector2 center = origin + Vector2.right * (facing * skill.ForwardOffset);
        Physics2D.OverlapBox(center, new Vector2(skill.Radius * 2f, skill.Radius * 1.6f), 0f,
            new ContactFilter2D { useTriggers = true }, overlaps);
        foreach (Collider2D hit in overlaps)
        {
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.Health.IsDead || hitEnemies.Contains(enemy) ||
                (hit.bounds.center.x - origin.x) * facing < 0f) continue;
            if (Physics2D.Linecast(origin, hit.ClosestPoint(origin), BlockingLayers).collider != null) continue;
            hitEnemies.Add(enemy);
            enemy.TakeDamage(skill.Damage, origin);
        }
    }
}
