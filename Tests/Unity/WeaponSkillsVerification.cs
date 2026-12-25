using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

public static class WeaponSkillsVerification
{
    public static IEnumerator Verify(Action<bool, string> check)
    {
        IEnumerator prefabChecks = VerifyAuthoredBeamTransform(check);
        while (prefabChecks.MoveNext()) yield return prefabChecks.Current;
        IEnumerator columnChecks = VerifyLightningColumn(check);
        while (columnChecks.MoveNext()) yield return columnChecks.Current;
        IEnumerator beamChecks = VerifyBookPrimary(check, "LightningBook",
            "Assets/Weapons/LightningBook/Prefabs/LightningBook.prefab", 6f);
        while (beamChecks.MoveNext()) yield return beamChecks.Current;
        beamChecks = VerifyBookPrimary(check, "FireBook",
            "Assets/Weapons/firebook/Prefabs/Firebook.prefab", 4f);
        while (beamChecks.MoveNext()) yield return beamChecks.Current;
        IEnumerator fireBookChecks = VerifyFireBook(check);
        while (fireBookChecks.MoveNext()) yield return fireBookChecks.Current;
        IEnumerator stoneBookChecks = VerifyStoneBook(check);
        while (stoneBookChecks.MoveNext()) yield return stoneBookChecks.Current;
        IEnumerator animatedEffectChecks = VerifyAnimatedEffect(check);
        while (animatedEffectChecks.MoveNext()) yield return animatedEffectChecks.Current;
        MethodInfo use = typeof(Player).GetMethod("TryUseSkill");
        check(use != null, "Player supports two weapon skill slots.");
        Vector3 origin = new Vector3(200f, 200f, 0f);
        Player player = SkillPlayerAt(origin);
        GameObject root = player.gameObject;
        player.GetComponent<Animator>().runtimeAnimatorController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/TestPlayer.controller");
        Weapon template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Weapons/LightningBook/Prefabs/LightningBook.prefab").GetComponent<Weapon>();
        Weapon weapon = Object.Instantiate(template, origin, Quaternion.identity);
        check(player.EquipWeapon(weapon), "Two-skill book can be equipped.");
        object secondary = Skill(weapon, 1);
        // The generic summon checks below exercise the original falling behavior.
        JsonUtility.FromJsonOverwrite("{\"summonMotion\":0,\"snapVisualToGround\":false,\"followTargetUntilImpact\":false}", secondary);
        Set(secondary, "effectDuration", 0.25f);
        Set(secondary, "castDuration", 0.6f);
        Set(secondary, "windup", 0.3f);
        Set(secondary, "cooldown", 2f);
        Set(secondary, "damage", 2);
        Set(secondary, "range", 5f);
        Set(secondary, "radius", 0.8f);

        check(!Use(use, player, 1), "Summoning without a target does not cast.");
        check(Cooldown(weapon, 1) == 0f, "No target does not consume secondary cooldown.");
        // Keep this summon candidate within cast range but above the primary beam.
        Enemy far = EnemyAt(origin + new Vector3(4f, 2f, 0f));
        Enemy near = EnemyAt(origin + Vector3.left * 2f);
        Enemy outside = EnemyAt(origin + Vector3.up * 7f);
        Physics2D.SyncTransforms();
        // Repeated updates in the start frame cannot consume time before a boundary windup.
        Set(secondary, "windup", 0.6f);
        check(Use(use, player, 1), "Summon supports windup equal to its complete cast duration.");
        for (int i = 0; i < 100; i++) weapon.CastState.Update();
        check(weapon.IsCastingForVerification(), "A cast cannot end before its absolute windup deadline.");
        player.UnequipWeapon();
        player.EquipWeapon(weapon);
        yield return Wait(2.1f);
        Set(secondary, "windup", 0.3f);
        IEnumerator inputChecks = VerifyInput(player, weapon, check);
        while (inputChecks.MoveNext()) yield return inputChecks.Current;
        int projectiles = Object.FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None).Length;
        check(Use(use, player, 1), "Secondary selects a nearby enemy even behind the player.");
        check(!Use(use, player, 0) && !Use(use, player, 1), "Active secondary blocks both slots.");
        check(Cooldown(weapon, 0) == 0f && Cooldown(weapon, 1) > 0f, "Secondary starts only its own cooldown.");
        check(Object.FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None).Length == projectiles, "Summoned attack creates no flying projectile.");
        check(near.Health.CurrentHealth == 5, "Summon does not damage before windup.");
        near.transform.position = origin + Vector3.down * 3f;
        Physics2D.SyncTransforms();
        yield return Wait(0.55f);
        check(near.Health.CurrentHealth == 5 && far.Health.CurrentHealth == 5 && outside.Health.CurrentHealth == 5,
            "Nearest target can dodge the fixed marker; farther enemies are not retargeted.");
        yield return Wait(0.1f);
        player.CombatState.Update();
        check(Use(use, player, 0), "Primary is available after secondary cast while secondary still cools down.");
        check(!Use(use, player, 1), "Active primary blocks secondary.");
        ClearProjectiles();
        yield return Wait(0.8f);
        player.CombatState.Update();

        // Cooldown deliberately shorter than casting: the lock must outlive cooldown.
        Set(Skill(weapon, 0), "cooldown", 0f);
        Set(Skill(weapon, 0), "castDuration", 0.4f);
        check(Use(use, player, 0) && !Use(use, player, 0) && !Use(use, player, 1), "Zero cooldown cannot bypass the shared casting lock.");
        ClearProjectiles();
        player.UnequipWeapon();
        check(!Use(use, player, 0), "Unequipped player cannot use skills.");
        check(player.EquipWeapon(weapon), "Dropping cancels the cast and allows re-equipping.");
        yield return Wait(0.8f);
        player.CombatState.Update();

        near.transform.position = origin + Vector3.left * 2f;
        BoxCollider2D extra = near.gameObject.AddComponent<BoxCollider2D>();
        extra.size = Vector2.one * 0.3f;
        Physics2D.SyncTransforms();
        check(Use(use, player, 1), "Secondary can be used again after its cooldown.");
        yield return Wait(0.55f);
        check(near.Health.CurrentHealth == 3 && far.Health.CurrentHealth == 5, "Summoned impact hits nearest enemy once despite multiple colliders.");
        yield return Wait(0.1f);
        player.CombatState.Update();
        float remaining = Cooldown(weapon, 1);
        player.UnequipWeapon();
        player.EquipWeapon(weapon);
        check(remaining > 0f && !Use(use, player, 1), "Drop and re-equip do not reset skill cooldown.");

        // A melee-only weapon must work without a projectile and remain chest eligible.
        Weapon melee = Object.Instantiate(template, origin, Quaternion.identity);
        Set(melee, "spellPrefab", null);
        foreach (int slot in new[] { 0, 1 })
        {
            object settings = Skill(melee, slot);
            Set(settings, "kind", Enum.ToObject(settings.GetType().GetField("kind", BindingFlags.Instance | BindingFlags.NonPublic).FieldType, 2));
            Set(settings, "projectilePrefab", null);
            Set(settings, "windup", 0.1f);
            Set(settings, "castDuration", 0.3f);
            Set(settings, "radius", 0.6f);
            Set(settings, "forwardOffset", 1f);
            Set(settings, "damage", 1);
        }
        check(melee.CanBePickedUp, "Melee weapon needs no projectile to be picked up.");
        MethodInfo eligible = typeof(WeaponLootTable).GetMethod("IsUsableWeapon", BindingFlags.Static | BindingFlags.NonPublic);
        check((bool)eligible.Invoke(null, new object[] { melee }), "Melee weapon is eligible for chest rewards.");
        check(player.EquipWeapon(melee), "Melee-only weapon can be equipped.");
        player.Flip(1f);
        near.transform.position = origin + Vector3.right;
        far.transform.position = origin + Vector3.left;
        Physics2D.SyncTransforms();
        projectiles = Object.FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None).Length;
        check(Use(use, player, 0), "Melee skill starts without a projectile.");
        yield return Wait(0.18f);
        check(near.Health.CurrentHealth == 2 && far.Health.CurrentHealth == 5,
            "Melee damages only enemies in front and deduplicates colliders.");
        check(Object.FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None).Length <= projectiles, "Melee spawns no projectile.");
        player.UnequipWeapon();
        yield return Wait(2f);
        player.EquipWeapon(weapon);
        near.transform.position = origin + Vector3.left * 2f;
        far.transform.position = origin + Vector3.right * 4f;
        Physics2D.SyncTransforms();
        check(Use(use, player, 1), "Summon can begin before interruption.");
        player.EquipWeapon(melee);
        yield return Wait(0.55f);
        check(near.Health.CurrentHealth == 2, "Swapping weapons cancels unreleased summon damage.");
        yield return Wait(1.5f);
        player.EquipWeapon(weapon);
        check(Use(use, player, 1), "Summon begins before weapon disable.");
        weapon.enabled = false;
        yield return Wait(0.55f);
        check(near.Health.CurrentHealth == 2 && Object.FindObjectsByType<SkillAreaEffect>(FindObjectsSortMode.None).Length == 0,
            "Disabling a weapon cancels unreleased damage and removes its marker.");
        weapon.enabled = true;
        player.CombatState.Update();
        yield return Wait(2.1f);
        player.enabled = true;
        check(Use(use, player, 1), "Summon begins before disabling Player.");
        player.enabled = false;
        yield return Wait(0.55f);
        check(near.Health.CurrentHealth == 2 && Object.FindObjectsByType<SkillAreaEffect>(FindObjectsSortMode.None).Length == 0,
            "Disabling Player cancels unreleased damage and removes its marker.");
        player.CombatState.Update();
        yield return Wait(2.1f);
        check(Use(use, player, 1), "Summon can be released before swapping.");
        yield return Wait(0.32f);
        player.EquipWeapon(melee);
        yield return Wait(0.3f);
        check(near.Health.CurrentHealth == 0, "Already released summon finishes after switching weapons.");
        Object.Destroy(near.gameObject);
        near = EnemyAt(origin + Vector3.left * 2f);
        Physics2D.SyncTransforms();
        yield return Wait(1.5f);
        player.EquipWeapon(weapon);
        check(Use(use, player, 1), "Summon can begin before death.");
        player.Health.TakeDamage(999);
        yield return Wait(0.55f);
        check(near.Health.CurrentHealth == 5 && !Use(use, player, 0), "Death cancels unreleased summon and blocks both skills.");

        Object.Destroy(root);
        Object.Destroy(weapon.gameObject);
        Object.Destroy(melee.gameObject);
        Object.Destroy(near.gameObject);
        Object.Destroy(far.gameObject);
        Object.Destroy(outside.gameObject);
        yield return null;
    }

    private static IEnumerator VerifyAuthoredBeamTransform(Action<bool, string> check)
    {
        GameObject prefab = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Weapons/firebook/Prefabs/FireballSeal.prefab"));
        prefab.SetActive(false);
        prefab.transform.localPosition = new Vector3(-0.4f, 0.3f, 0f);
        prefab.transform.localScale = new Vector3(2.5f, 1.25f, 1f);
        Vector3 origin = new Vector3(1200f, 200f);
        WeaponSkill skill = new WeaponSkill();
        Set(skill, "kind", WeaponSkillKind.Beam);
        Set(skill, "effectPrefab", prefab);
        Set(skill, "effectPrefabScale", new Vector2(0.2f, 0.3f));
        Set(skill, "range", 7f);
        Set(skill, "radius", 0.1f);
        Set(skill, "effectDuration", 0.1f);
        JsonUtility.FromJsonOverwrite("{\"useEffectPrefabTransform\":true}", skill);

        foreach (int facing in new[] { 1, -1 })
        {
            SkillAreaEffect effect = SkillAreaEffect.Create(origin, skill, null, facing: facing);
            Transform artwork = effect.transform.GetChild(1).GetChild(0);
            check(artwork.localPosition == prefab.transform.localPosition && artwork.localScale == prefab.transform.localScale,
                "Authored effects preserve prefab position and scale instead of resetting or multiplying them.");
            effect.Release();
            check(Vector3.Distance(artwork.position, origin + new Vector3(-0.4f * facing, 0.3f)) < 0.001f &&
                Mathf.Approximately(artwork.lossyScale.x, 2.5f * facing),
                "An unobstructed authored effect mirrors its offset and full scale with the firing direction.");
            Object.Destroy(effect.gameObject);
            yield return null;

            Enemy target = EnemyAt(origin + new Vector3(12f * facing, 0.3f));
            Enemy outside = EnemyAt(origin + new Vector3(14f * facing, 0.3f));
            Physics2D.SyncTransforms();
            effect = SkillAreaEffect.Create(origin, skill, null, facing: facing);
            effect.Release();
            check(target.Health.CurrentHealth == 4 && outside.Health.CurrentHealth == 5,
                "Authored beam reach and height follow the prefab instead of the old configured range.");
            SpriteRenderer renderer = effect.GetComponentInChildren<SpriteRenderer>();
            float artworkEnd = facing > 0 ? renderer.bounds.max.x : renderer.bounds.min.x;
            float bodyEdge = facing > 0 ? target.GetComponent<Collider2D>().bounds.min.x : target.GetComponent<Collider2D>().bounds.max.x;
            check(Mathf.Abs(artworkEnd - bodyEdge) < 0.05f,
                "Authored beam artwork stops at the same first enemy as its damage.");
            Object.Destroy(effect.gameObject);
            yield return null;

            GameObject wall = new GameObject("AuthoredBeamWall", typeof(BoxCollider2D));
            wall.layer = 7;
            wall.transform.position = origin + new Vector3(3f * facing, 0.3f);
            wall.GetComponent<BoxCollider2D>().size = new Vector2(0.1f, 3f);
            Physics2D.SyncTransforms();
            effect = SkillAreaEffect.Create(origin, skill, null, facing: facing);
            effect.Release();
            check(target.Health.CurrentHealth == 4, "Terrain still blocks damage from an authored prefab beam.");
            Object.Destroy(effect.gameObject);
            Object.Destroy(wall);
            Object.Destroy(target.gameObject);
            Object.Destroy(outside.gameObject);
            yield return null;
        }
        Object.Destroy(prefab);
        yield return null;
    }

    public static IEnumerator VerifyLightningColumn(Action<bool, string> check)
    {
        IEnumerator groundedChecks = VerifyGroundedVisual(check);
        while (groundedChecks.MoveNext()) yield return groundedChecks.Current;
        Vector3 position = new Vector3(280f, 200f, 0f);
        Enemy enemy = EnemyAt(position);
        enemy.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one * 0.3f;
        Physics2D.SyncTransforms();
        WeaponSkill stationary = WeaponSkill.CreateSecondary();
        JsonUtility.FromJsonOverwrite("{\"summonMotion\":1,\"impactDelay\":0.3,\"effectDuration\":0.4}", stationary);
        SkillAreaEffect effect = SkillAreaEffect.Create(position, stationary, null);
        Transform visual = effect.transform.GetChild(1);
        effect.Release();
        check(visual.localPosition == Vector3.zero, "Stationary summons start at their target instead of falling from above.");
        check(enemy.Health.CurrentHealth == 5, "A stationary summon waits for its animation's impact delay.");
        yield return Wait(0.15f);
        check(visual.localPosition == Vector3.zero && enemy.Health.CurrentHealth == 5,
            "Stationary visuals stay fixed and cannot damage early.");
        yield return Wait(0.2f);
        check(enemy.Health.CurrentHealth == 3 && visual.localPosition == Vector3.zero,
            "Stationary impact deals damage once despite multiple enemy colliders.");
        effect.Release();
        yield return Wait(0.12f);
        check(enemy.Health.CurrentHealth == 3, "Releasing an active summon twice cannot repeat damage.");
        yield return Wait(0.35f);
        check(effect == null, "Stationary summons clean up after their configured display duration.");
        Object.Destroy(enemy.gameObject);

        position += Vector3.right * 10f;
        enemy = EnemyAt(position);
        Physics2D.SyncTransforms();
        WeaponSkill falling = WeaponSkill.CreateSecondary();
        effect = SkillAreaEffect.Create(position, falling, null);
        visual = effect.transform.GetChild(1);
        effect.Release();
        check(Mathf.Approximately(visual.localPosition.y, 4f), "Existing summons still default to falling from their configured height.");
        yield return Wait(0.07f);
        check(visual.localPosition.y > 0f && visual.localPosition.y < 4f && enemy.Health.CurrentHealth == 5,
            "Falling summons descend before impact without applying early damage.");
        yield return Wait(0.12f);
        check(visual.localPosition == Vector3.zero && enemy.Health.CurrentHealth == 3,
            "Falling summons land exactly on their target and damage once.");
        Object.Destroy(effect.gameObject);
        Object.Destroy(enemy.gameObject);
        yield return null;

        position += Vector3.right * 10f;
        enemy = EnemyAt(position);
        Physics2D.SyncTransforms();
        WeaponSkill instant = WeaponSkill.CreateSecondary();
        JsonUtility.FromJsonOverwrite("{\"summonMotion\":1,\"impactDelay\":0}", instant);
        effect = SkillAreaEffect.Create(position, instant, null);
        effect.Release();
        check(effect.transform.GetChild(1).localPosition == Vector3.zero && enemy.Health.CurrentHealth == 3,
            "Zero-delay stationary summons impact immediately at their target.");
        Object.Destroy(effect.gameObject);
        Object.Destroy(enemy.gameObject);
        yield return null;

        GameObject book = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Weapons/LightningBook/Prefabs/LightningBook.prefab");
        WeaponSkill column = book.GetComponent<Weapon>().GetSkill(1);
        check(column.EffectPrefab != null && column.EffectPrefab.GetComponent<Animator>() != null && column.SnapVisualToGround,
            "LightningBook secondary plays its animated seal on the ground beneath the target.");
        Animator animator = column.EffectPrefab.GetComponent<Animator>();
        AnimationClip clip = animator.runtimeAnimatorController.animationClips[0];
        ObjectReferenceKeyframe[] frames = AnimationUtility.GetObjectReferenceCurve(clip,
            EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"));
        check(frames.Length == 84 && clip.frameRate == 30f && !AnimationUtility.GetAnimationClipSettings(clip).loopTime,
            "The lightning seal plays all 84 sprites at 30 fps without looping.");
        Sprite sprite = (Sprite)frames[27].value;
        check(sprite != null && frames[27].time == column.ImpactDelay &&
            sprite.rect.size == new Vector2(240f, 336f) &&
            Vector2.Distance(sprite.pivot, new Vector2(120f, 32f)) < 0.01f,
            "The impact frame is centered at the bolt tip when damage is applied.");
        RuntimeAnimatorController oldController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/Weapons/LightningBook/Animations/LightningProjectile2.controller");
        check(oldController != null, "The old lightning projectile and other weapons' visual assets are preserved.");
        position += Vector3.right * 10f;
        enemy = EnemyAt(position);
        GameObject upper = GroundAt(position + Vector3.down * 1.4f);
        Vector3 lowerTarget = position + new Vector3(5f, -3f, 0f);
        GameObject lower = GroundAt(lowerTarget + Vector3.down * 1.4f);
        Player player = SkillPlayerAt(position + Vector3.left * 2f);
        Weapon weapon = Object.Instantiate(book.GetComponent<Weapon>());
        Set(weapon.GetSkill(1), "damage", 3);
        check(player.EquipWeapon(weapon), "LightningBook can be equipped for a moving-target cast.");
        Physics2D.SyncTransforms();
        check(weapon.TryUseSkill(1, Vector3.zero), "LightningBook locks on to a nearby enemy.");
        effect = Object.FindAnyObjectByType<SkillAreaEffect>();
        visual = effect.transform.GetChild(1);
        yield return Wait(column.Windup + 0.1f);
        check(Vector3.Distance(visual.position, position + Vector3.down * 1.18f) < 0.01f &&
            enemy.Health.CurrentHealth == 5, "The charging seal starts above the original platform without applying early damage.");
        enemy.transform.position = lowerTarget;
        Enemy bystander = EnemyAt(position);
        Physics2D.SyncTransforms();
        yield return Wait(0.15f);
        Vector3 landingPoint = lowerTarget + Vector3.down * 1.18f;
        check(Vector3.Distance(effect.transform.position, lowerTarget) < 0.01f &&
            Vector3.Distance(visual.position, landingPoint) < 0.01f && enemy.Health.CurrentHealth == 5,
            "During charge, the seal follows the chosen enemy and finds the lower platform.");
        yield return Wait(0.72f);
        check(enemy.Health.CurrentHealth == 2 && bystander.Health.CurrentHealth == 5 &&
            Vector3.Distance(visual.position, landingPoint) < 0.01f,
            "At impact, the bolt touches the lower platform and damages the chosen enemy once.");
        enemy.transform.position = lowerTarget + Vector3.right * 2f;
        yield return Wait(0.1f);
        check(Vector3.Distance(visual.position, landingPoint) < 0.01f && enemy.Health.CurrentHealth == 2,
            "After impact, the seal fades at its landing point without following or hitting again.");
        yield return Wait(2f);
        check(effect == null, "LightningBook finishes its animation and removes the column.");
        Object.Destroy(enemy.gameObject);
        Object.Destroy(bystander.gameObject);
        Object.Destroy(upper);
        Object.Destroy(lower);
        Object.Destroy(player.gameObject);
        yield return null;
    }

    private static IEnumerator VerifyBookPrimary(Action<bool, string> check, string bookName,
        string prefabPath, float targetDistance)
    {
        Vector3 origin = new Vector3(600f, 200f, 0f);
        Player player = SkillPlayerAt(origin);
        Weapon template = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<Weapon>();
        Weapon weapon = Object.Instantiate(template);
        Set(weapon.GetSkill(0), "damage", 2);
        check(player.EquipWeapon(weapon), bookName + " can be equipped with a beam primary.");
        Enemy enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Enemy/Prefabs/Enemy.prefab").GetComponent<Enemy>();
        Enemy near = Object.Instantiate(enemyPrefab, origin + Vector3.left * targetDistance, Quaternion.identity);
        near.enabled = false;
        near.Rb.gravityScale = 0f;
        near.StateMachine.Initialize(near.PatrolState);
        near.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one * 0.3f;
        near.Rb.linearVelocity = Vector2.right;
        Enemy farther = EnemyAt(origin + Vector3.left * (targetDistance + 2f));
        Enemy behind = EnemyAt(origin + Vector3.right * 2f);
        Physics2D.SyncTransforms();

        player.Flip(-1f);
        Vector3 offset = new Vector3(-0.65f, 0.1f, 0f);
        int projectiles = Object.FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None).Length;
        check(player.TryUseSkill(0), bookName + " primary casts in the direction the player faces.");
        SkillAreaEffect beam = Object.FindAnyObjectByType<SkillAreaEffect>();
        check(beam != null && beam.transform.GetChild(1).localScale.x < 0f &&
            Object.FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None).Length == projectiles,
            "The beam mirrors its artwork to the left and creates no flying projectile.");
        player.transform.position += Vector3.up * 2f;
        player.Flip(1f);
        yield return Wait(0.1f);
        check(beam.transform.position == origin + offset && near.Health.CurrentHealth == 5,
            "The beam keeps its cast position while charging and does not hit early.");
        yield return Wait(0.18f);
        check(near.Health.CurrentHealth == 3 && near.Rb.linearVelocity.x == 0f &&
            near.StateMachine.CurrentState == near.IdleState,
            bookName + " damages and staggers the first enemy within the visible attack range.");
        check(farther.Health.CurrentHealth == 5 && behind.Health.CurrentHealth == 5,
            "Enemies beyond the impact or behind the caster are untouched.");
        SpriteRenderer beamArt = beam.GetComponentInChildren<SpriteRenderer>();
        float visibleReach = beam.transform.position.x - beamArt.bounds.min.x;
        float targetReach = beam.transform.position.x - near.GetComponent<Collider2D>().bounds.max.x;
        check(Mathf.Abs(visibleReach - targetReach) < 0.05f, "The artwork ends at the first enemy.");
        yield return Wait(Mathf.Max(0.5f, weapon.GetSkill(0).Cooldown));
        check(beam == null && near.Health.CurrentHealth == 3,
            "The beam expires after its clip without dealing repeat damage.");

        player.transform.position = origin;
        GameObject wall = new GameObject("BeamTestWall", typeof(BoxCollider2D));
        wall.transform.position = origin + Vector3.right * 0.6f;
        wall.GetComponent<BoxCollider2D>().size = new Vector2(0.05f, 1.5f);
        Physics2D.SyncTransforms();
        check(weapon.TryUseSkill(0, new Vector3(0.65f, 0.1f, 0f)), "The beam casts to the right.");
        yield return Wait(0.26f);
        beam = Object.FindAnyObjectByType<SkillAreaEffect>();
        check(behind.Health.CurrentHealth == 5 && beam != null && beam.transform.GetChild(1).localScale.x == 0f,
            "A solid object before the muzzle blocks damage and the outgoing artwork.");
        yield return Wait(Mathf.Max(0.5f, weapon.GetSkill(0).Cooldown));
        wall.transform.position = origin + Vector3.right * 1.4f;
        Physics2D.SyncTransforms();
        check(weapon.TryUseSkill(0, new Vector3(0.65f, 0.1f, 0f)), "The beam casts into a solid object beyond the muzzle.");
        yield return Wait(0.26f);
        beam = Object.FindAnyObjectByType<SkillAreaEffect>();
        visibleReach = beam.GetComponentInChildren<SpriteRenderer>().bounds.max.x - beam.transform.position.x;
        targetReach = wall.GetComponent<Collider2D>().bounds.min.x - beam.transform.position.x;
        check(behind.Health.CurrentHealth == 5 && Mathf.Abs(visibleReach - targetReach) < 0.05f,
            "The artwork ends at the wall and protects the enemy behind it.");
        yield return Wait(0.5f);
        Object.Destroy(wall);
        Object.Destroy(near.gameObject);
        Object.Destroy(farther.gameObject);
        Object.Destroy(behind.gameObject);
        Object.Destroy(player.gameObject);
        yield return null;
    }

    private static IEnumerator VerifyFireBook(Action<bool, string> check)
    {
        Weapon template = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Weapons/firebook/Prefabs/Firebook.prefab").GetComponent<Weapon>();
        Weapon lightning = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Weapons/LightningBook/Prefabs/LightningBook.prefab").GetComponent<Weapon>();
        for (int slot = 0; slot < 2; slot++)
        {
            WeaponSkill fire = template.GetSkill(slot);
            WeaponSkill reference = lightning.GetSkill(slot);
            check(fire.Kind == reference.Kind &&
                fire.CastDuration == reference.CastDuration && fire.Windup == reference.Windup &&
                fire.Radius == reference.Radius &&
                fire.ImpactDelay == reference.ImpactDelay && fire.EffectDuration == reference.EffectDuration &&
                fire.Motion == reference.Motion && fire.FollowTargetUntilImpact == reference.FollowTargetUntilImpact &&
                fire.SnapVisualToGround == reference.SnapVisualToGround && fire.GroundLayers == reference.GroundLayers,
                $"FireBook slot {slot + 1} preserves shared animation timing and placement.");
            check(fire.EffectPrefab != null && fire.EffectPrefab != reference.EffectPrefab &&
                AssetDatabase.GetAssetPath(fire.EffectPrefab).StartsWith("Assets/Weapons/firebook/", StringComparison.OrdinalIgnoreCase),
                $"FireBook slot {slot + 1} uses its own fire effect.");
            Animator animator = fire.EffectPrefab.GetComponent<Animator>();
            AnimationClip clip = animator.runtimeAnimatorController.animationClips[0];
            ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"));
            int impactFrame = Mathf.RoundToInt(fire.ImpactDelay * clip.frameRate);
            check(keys != null && keys.Length > impactFrame && keys[impactFrame].value is Sprite &&
                Mathf.Approximately(keys[impactFrame].time, fire.ImpactDelay) &&
                Mathf.Abs(clip.length - fire.ImpactDelay - fire.EffectDuration) <= 1f / clip.frameRate + 0.001f,
                $"FireBook slot {slot + 1} imports sprites at the configured impact and display times.");
        }

        Vector3 origin = new Vector3(700f, 200f, 0f);
        Player player = SkillPlayerAt(origin);
        Weapon weapon = Object.Instantiate(template);
        check(player.EquipWeapon(weapon), "FireBook is an equippable two-skill weapon.");
        Enemy enemy = EnemyAt(origin + Vector3.right * 2f);
        Physics2D.SyncTransforms();
        int projectiles = Object.FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None).Length;
        check(weapon.TryUseSkill(0, new Vector3(0.65f, 0.1f, 0f)), "FireBook casts the horizontal fireball.");
        yield return Wait(0.28f);
        check(enemy.Health.CurrentHealth == 3 &&
            Object.FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None).Length == projectiles,
            "Fireball uses the directional hit once, with movement supplied by its clip.");
        yield return Wait(0.5f);
        check(weapon.TryUseSkill(1, Vector3.zero), "FireBook casts the ground-following fire column.");
        yield return Wait(weapon.GetSkill(1).Windup + 0.1f);
        Vector3 target = origin + new Vector3(5f, -2f, 0f);
        GameObject ground = GroundAt(target + Vector3.down * 1.4f);
        enemy.transform.position = target;
        Physics2D.SyncTransforms();
        yield return Wait(0.15f);
        SkillAreaEffect column = Object.FindAnyObjectByType<SkillAreaEffect>();
        check(column != null && Vector3.Distance(column.transform.position, target) < 0.01f &&
            Vector3.Distance(column.transform.GetChild(1).position, target + Vector3.down * 1.18f) < 0.01f &&
            enemy.Health.CurrentHealth == 3, "The fire column follows a moving enemy and finds the platform beneath it.");
        yield return Wait(0.74f);
        check(enemy.Health.CurrentHealth == 0, "The fire column deals three damage at impact.");
        Object.Destroy(column.gameObject);
        Object.Destroy(ground);
        Object.Destroy(enemy.gameObject);
        Object.Destroy(player.gameObject);
        yield return null;
    }

    public static IEnumerator VerifyStoneBook(Action<bool, string> check)
    {
        Weapon template = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Weapons/StoneBook/Prefabs/StoneBook.prefab").GetComponent<Weapon>();
        Vector3 origin = new Vector3(820f, 200f, 0f);
        Player player = SkillPlayerAt(origin);
        Weapon weapon = Object.Instantiate(template);
        check(player.EquipWeapon(weapon), "StoneBook can be equipped with both skills.");
        WeaponSkill rollingStone = weapon.GetSkill(0);
        Set(rollingStone, "damage", 2);
        CircleCollider2D stoneCollider = rollingStone.ProjectilePrefab.GetComponent<CircleCollider2D>();
        Vector3 stoneScale = stoneCollider.transform.lossyScale;
        float stoneRadius = stoneCollider.radius * Mathf.Max(Mathf.Abs(stoneScale.x), Mathf.Abs(stoneScale.y));
        Vector3 muzzle = new Vector3(0.65f, 0.1f, 0f);
        Enemy enemy = EnemyAt(origin + Vector3.right * (muzzle.x + stoneRadius + 2.25f));
        GameObject floor = GroundAt(origin + Vector3.down * (stoneRadius + 0.45f));
        floor.GetComponent<BoxCollider2D>().size = new Vector2(10f, 0.4f);
        Physics2D.SyncTransforms();

        float originalRange = rollingStone.Range;
        Set(rollingStone, "range", 1.4f);
        check(weapon.TryUseSkill(0, muzzle), "StoneBook can cast with a shorter skill range.");
        yield return Wait(0.47f);
        check(Object.FindAnyObjectByType<SpellProjectile>() == null && enemy.Health.CurrentHealth == 5,
            "Changing StoneBook's primary Range shortens actual projectile travel.");
        GameObject crumble = GameObject.Find("StoneCrumble(Clone)");
        check(crumble != null && Mathf.Abs(crumble.transform.position.x - (origin.x + muzzle.x + 1.4f)) < 0.04f &&
            GameObject.Find("StoneImpactBurst(Clone)") == null, "The stone crumbles exactly at its range limit.");
        yield return Wait(0.5f);
        Set(rollingStone, "range", originalRange);
        Set(rollingStone, "effectPrefabScale", new Vector2(1.5f, 0.75f));

        check(weapon.TryUseSkill(0, muzzle), "StoneBook casts the rolling stone.");
        GameObject portal = GameObject.Find("StonePortal(Clone)");
        check(portal != null && Object.FindAnyObjectByType<SpellProjectile>() == null,
            "The vertical seal appears before the stone is released.");
        check(portal.transform.localScale == Vector3.Scale(rollingStone.EffectPrefab.transform.localScale,
            new Vector3(1.5f, 0.75f, 1f)),
            "StoneBook's primary scale changes the animated seal independently of the stone.");
        yield return Wait(0.38f);
        SpellProjectile stone = Object.FindAnyObjectByType<SpellProjectile>();
        check(stone != null && stone.transform.position.x > origin.x + 1f &&
            Mathf.Abs(stone.transform.position.y - (origin.y - 0.23f)) < 0.03f &&
            enemy.Health.CurrentHealth == 5, "The round stone advances along the ground before it hits.");
        yield return Wait(0.39f);
        check(stone == null && enemy.Health.CurrentHealth == 3, "The stone deals damage when it reaches the enemy.");
        GameObject burst = GameObject.Find("StoneImpactBurst(Clone)");
        check(burst != null && burst.transform.position.x > origin.x + 1f &&
            burst.transform.position.x < enemy.transform.position.x,
            "Enemy contact spawns the burst at the stone's collision position.");

        WeaponSkill wallSkill = weapon.GetSkill(1);
        enemy.transform.position = origin + Vector3.right * 3.5f;
        Physics2D.SyncTransforms();
        float originalWallRange = wallSkill.Range;
        Set(wallSkill, "range", 2f);
        check(!weapon.TryUseSkill(1, Vector3.zero), "StoneBook's secondary Range limits target selection.");
        Set(wallSkill, "range", originalWallRange);
        Set(wallSkill, "effectPrefabScale", new Vector2(0.8f, 1.4f));
        check(weapon.TryUseSkill(1, Vector3.zero), "StoneBook casts the two falling walls.");
        yield return Wait(wallSkill.Windup + 0.1f);
        Vector3 target = origin + new Vector3(6f, -2f, 0f);
        GameObject lowerFloor = GroundAt(target + Vector3.down * 1.4f);
        enemy.transform.position = target;
        Physics2D.SyncTransforms();
        yield return Wait(0.13f);
        SkillAreaEffect walls = Object.FindAnyObjectByType<SkillAreaEffect>();
        check(walls != null && walls.transform.GetChild(1).GetChild(0).name == "StoneWallCrush(Clone)" &&
            Vector3.Distance(walls.transform.GetChild(1).position, target + Vector3.down * 1.18f) < 0.01f &&
            enemy.Health.CurrentHealth == 3, "The walls are placed on the terrain beneath the selected enemy during the cast.");
        check(walls.transform.GetChild(1).GetChild(0).localScale == Vector3.Scale(
            wallSkill.EffectPrefab.transform.localScale, new Vector3(0.8f, 1.4f, 1f)),
            "StoneBook's secondary effect scales around its grounded pivot.");
        yield return Wait(0.75f);
        check(enemy.Health.CurrentHealth == 0 && portal == null, "The walls damage the enemy at impact and the earlier seal has expired.");
        Object.Destroy(walls.gameObject);
        Object.Destroy(enemy.gameObject);
        Object.Destroy(floor);
        Object.Destroy(lowerFloor);
        Object.Destroy(player.gameObject);
        yield return null;

        Vector3 rampOrigin = origin + Vector3.right * 35f;
        GameObject ramp = new GameObject("RollingStoneTestRamp", typeof(PolygonCollider2D));
        ramp.layer = LayerMask.NameToLayer("Ground");
        ramp.transform.position = rampOrigin;
        ramp.GetComponent<PolygonCollider2D>().points = new[]
        {
            new Vector2(-5f, -2f), new Vector2(15f, -2f), new Vector2(15f, 2f),
            new Vector2(12f, 2f), new Vector2(2f, 0f), new Vector2(-5f, 0f)
        };
        Physics2D.SyncTransforms();
        Vector3 start = rampOrigin + Vector3.up * (stoneRadius + 0.03f);
        stone = Object.Instantiate(rollingStone.ProjectilePrefab, start, Quaternion.identity);
        stone.Launch(null, 1, rangeOverride: 10f);
        yield return Wait(0.73f);
        check(stone != null && stone.transform.position.x > start.x + 7f,
            "A Range of 10 lets the rolling stone continue uphill beyond its prefab distance.");
        yield return Wait(0.25f);
        check(stone == null, "The rolling stone expires after using the configured range.");

        GameObject wall = GroundAt(rampOrigin + new Vector3(6f, 4f, 0f));
        wall.GetComponent<BoxCollider2D>().size = new Vector2(0.4f, 8f);
        Physics2D.SyncTransforms();
        stone = Object.Instantiate(rollingStone.ProjectilePrefab, start, Quaternion.identity);
        stone.Launch(null, 1, rangeOverride: 10f);
        yield return Wait(0.65f);
        check(stone == null, "A vertical obstruction on the Ground layer still stops the rolling stone.");
        burst = GameObject.Find("StoneImpactBurst(Clone)");
        check(burst != null && Mathf.Abs(burst.transform.position.x - (wall.transform.position.x - 0.2f - stoneRadius)) < 0.07f,
            "Wall contact bursts at the swept impact position.");
        yield return Wait(0.85f);
        check(burst == null && crumble == null, "Stone break effects clean themselves up.");
        Object.Destroy(wall);
        Object.Destroy(ramp);
        yield return null;
    }

    private static IEnumerator VerifyGroundedVisual(Action<bool, string> check)
    {
        foreach (float floorHeight in new[] { 198.8f, 204.2f })
        {
            Vector3 target = new Vector3(floorHeight + 240f, floorHeight + 1.2f, 0f);
            GameObject floor = new GameObject("ColumnTestGround", typeof(BoxCollider2D));
            floor.layer = LayerMask.NameToLayer("Ground");
            floor.transform.position = new Vector3(target.x, floorHeight - 0.2f, 0f);
            floor.GetComponent<BoxCollider2D>().size = new Vector2(4f, 0.4f);
            Enemy enemy = EnemyAt(target);
            Enemy below = EnemyAt(new Vector3(target.x, floorHeight + 0.2f, 0f));
            Physics2D.SyncTransforms();
            WeaponSkill settings = WeaponSkill.CreateSecondary();
            JsonUtility.FromJsonOverwrite("{\"summonMotion\":1,\"snapVisualToGround\":true,\"showWarning\":false,\"impactDelay\":0.3,\"radius\":0.35}", settings);
            SkillAreaEffect effect = SkillAreaEffect.Create(target, settings, null);
            Transform visual = effect.transform.GetChild(1);
            effect.Release();
            check(Mathf.Abs(visual.position.y - (floorHeight + 0.02f)) < 0.01f && Mathf.Approximately(visual.position.x, target.x),
                "Grounded column touches the platform below its target at different terrain heights.");
            check(effect.transform.position == target,
                "Ground snapping moves only the artwork, preserving the enemy-position damage center.");
            LineRenderer warning = effect.transform.GetChild(0).GetComponent<LineRenderer>();
            check(!warning.enabled, "The column's procedural warning ring is disabled independently of its artwork.");
            yield return Wait(0.35f);
            check(enemy.Health.CurrentHealth == 3 && below.Health.CurrentHealth == 5,
                "The grounded column damages the target position rather than enemies near its visual ground point.");
            check(Mathf.Abs(visual.position.y - (floorHeight + 0.02f)) < 0.01f,
                "Impact does not reset grounded artwork back to the enemy's center.");
            Object.Destroy(effect.gameObject);
            Object.Destroy(enemy.gameObject);
            Object.Destroy(below.gameObject);
            Object.Destroy(floor);
            yield return null;
        }

        Vector3 airborneTarget = new Vector3(470f, 220f, 0f);
        WeaponSkill airborne = WeaponSkill.CreateSecondary();
        JsonUtility.FromJsonOverwrite("{\"summonMotion\":1,\"snapVisualToGround\":true}", airborne);
        SkillAreaEffect fallback = SkillAreaEffect.Create(airborneTarget, airborne, null);
        fallback.Release();
        check(fallback.transform.GetChild(1).position == airborneTarget,
            "No ground hit safely preserves the original visual position.");
        check(fallback.transform.GetChild(0).GetComponent<LineRenderer>().enabled,
            "Other skills retain their warning ring by default.");
        Object.Destroy(fallback.gameObject);
        yield return null;
    }

    private static IEnumerator VerifyAnimatedEffect(Action<bool, string> check)
    {
        FieldInfo prefabField = typeof(WeaponSkill).GetField("effectPrefab", BindingFlags.Instance | BindingFlags.NonPublic);
        check(prefabField != null, "Summon supports an animated effect prefab.");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Weapons/LightningBook/Prefabs/LightningProjectile2.prefab");
        check(prefab != null, "The authored LightningProjectile2 prefab is available.");
        WeaponSkill settings = WeaponSkill.CreateSecondary();
        prefabField.SetValue(settings, prefab);
        Set(settings, "effectDuration", 1.2f);
        Vector3 position = new Vector3(250f, 200f, 0f);
        Enemy enemy = EnemyAt(position);
        Physics2D.SyncTransforms();
        SkillAreaEffect effect = SkillAreaEffect.Create(position, settings, prefab.GetComponent<SpriteRenderer>().sharedMaterial);
        Animator animator = effect.GetComponentInChildren<Animator>(true);
        check(animator != null && animator.runtimeAnimatorController == prefab.GetComponent<Animator>().runtimeAnimatorController,
            "Summon clones the authored Animator controller.");
        check(!animator.gameObject.activeInHierarchy, "Effect animation waits until the summon is released.");
        check(animator.transform.localPosition == Vector3.zero && animator.transform.localScale == prefab.transform.localScale,
            "Effect ignores the prefab's saved world position and preserves its authored scale.");
        check(animator.GetComponent<SpriteRenderer>().color == prefab.GetComponent<SpriteRenderer>().color,
            "Animated effect preserves the prefab's authored sprite color.");
        effect.Release();
        yield return null;
        foreach (Rigidbody2D body in effect.GetComponentsInChildren<Rigidbody2D>(true))
            check(!body.simulated, "Visual-only summon does not simulate projectile physics.");
        foreach (Collider2D collider in effect.GetComponentsInChildren<Collider2D>(true))
            check(!collider.enabled, "Visual-only summon cannot block movement or cause a second collision hit.");
        foreach (SpellProjectile projectile in effect.GetComponentsInChildren<SpellProjectile>(true))
            check(!projectile.enabled, "Visual-only summon does not run projectile behavior.");
        SpriteRenderer renderer = animator.GetComponent<SpriteRenderer>();
        animator.Update(0f);
        Sprite first = renderer.sprite;
        animator.Update(0.25f);
        check(renderer.sprite != first && animator.GetCurrentAnimatorStateInfo(0).IsName("Spell2"),
            "The user's Spell2 animation advances its actual sprite frames.");
        yield return Wait(0.5f);
        check(effect != null && enemy.Health.CurrentHealth == 3,
            "The full animation remains visible after impact and area damage is applied once.");
        yield return Wait(1f);
        check(effect == null, "Animated summon is cleaned up after its configured display duration.");
        Object.Destroy(enemy.gameObject);
        yield return null;
    }

    private static IEnumerator VerifyInput(Player player, Weapon weapon, Action<bool, string> check)
    {
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        PlayerInput input = player.gameObject.AddComponent<PlayerInput>();
        input.notificationBehavior = PlayerNotifications.InvokeUnityEvents;
        input.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Player/Input/Player.inputactions");
        input.defaultActionMap = "Player";
        InputAction secondAction = input.actions.FindAction("Player/SecondaryAttack", true);
        PlayerInput.ActionEvent firstEvent = new PlayerInput.ActionEvent(input.actions.FindAction("Player/Attack", true));
        firstEvent.AddListener(player.OnAttack);
        PlayerInput.ActionEvent secondEvent = new PlayerInput.ActionEvent(secondAction);
        secondEvent.AddListener(player.OnSecondaryAttack);
        var moveEvent = new PlayerInput.ActionEvent(input.actions.FindAction("Player/Move", true));
        moveEvent.AddListener(player.OnMove);
        var jumpEvent = new PlayerInput.ActionEvent(input.actions.FindAction("Player/Jump", true));
        jumpEvent.AddListener(player.OnJump);
        var dashEvent = new PlayerInput.ActionEvent(input.actions.FindAction("Player/Dash", true));
        dashEvent.AddListener(player.OnDash);
        input.actionEvents = new[] { firstEvent, secondEvent, moveEvent, jumpEvent, dashEvent };
        input.SwitchCurrentControlScheme("Keyboard", keyboard, mouse);
        input.ActivateInput();
        input.SwitchCurrentActionMap("Player");
        int before = Object.FindObjectsByType<SkillAreaEffect>(FindObjectsSortMode.None).Length;
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
        InputSystem.Update();
        InvokeUpdate(player);
        int after = Object.FindObjectsByType<SkillAreaEffect>(FindObjectsSortMode.None).Length;
        bool primaryStarted = Cooldown(weapon, 0) > 0f;
        check(primaryStarted != (Cooldown(weapon, 1) > 0f), "Simultaneous mouse buttons start exactly one of two ready skills.");
        check(after == before + 1, "Simultaneous input creates exactly one spell effect.");
        ClearProjectiles();
        player.UnequipWeapon();
        player.EquipWeapon(weapon);
        InputSystem.QueueStateEvent(mouse, new MouseState());
        InputSystem.Update();
        yield return Wait(2.1f);
        const float airborneGravity = 2.4f;
        player.Rb.gravityScale = airborneGravity;
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        InputSystem.Update();
        InvokeUpdate(player);
        check(weapon.IsCasting, "Left mouse starts primary through PlayerInput.");
        check(player.Rb.gravityScale == 0f, "Airborne book primary suspends gravity.");
        int activeEffects = Object.FindObjectsByType<SkillAreaEffect>(FindObjectsSortMode.None).Length;
        ClearProjectiles();
        InputSystem.QueueStateEvent(mouse, new MouseState());
        InputSystem.Update();
        yield return null;
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
        InputSystem.Update();
        InvokeUpdate(player);
        InputSystem.QueueStateEvent(mouse, new MouseState());
        InputSystem.Update();
        check(Object.FindObjectsByType<SkillAreaEffect>(FindObjectsSortMode.None).Length == activeEffects,
            "Fresh attack presses during a cast do not start another skill.");
        yield return Wait(0.8f);
        InvokeUpdate(player);
        InvokeUpdate(player);
        check(!weapon.IsCasting && Object.FindObjectsByType<SkillAreaEffect>(FindObjectsSortMode.None).Length == 0,
            "Inputs during casting are ignored rather than queued for later.");
        check(player.Rb.gravityScale == airborneGravity, "Completing an airborne cast restores gravity.");
        player.Rb.linearVelocity = new Vector2(3f, -1f);
        int castFacing = player.FacingDirection;
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
        InputSystem.Update();
        InvokeUpdate(player);
        check(weapon.IsCasting && Cooldown(weapon, 1) > 0f, "Right mouse independently starts secondary through PlayerInput.");
        check(player.Rb.linearVelocity == Vector2.zero && player.Rb.gravityScale == 0f,
            "Airborne book secondary stops momentum on both axes and suspends gravity.");
        Set(player, "moveAcceleration", 40f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(castFacing == 1 ? Key.A : Key.D, Key.Space, Key.LeftShift));
        InputSystem.Update();
        InvokeUpdate(player);
        MethodInfo fixedUpdate = typeof(Player).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        fixedUpdate.Invoke(player, null);
        check(player.MoveInput.x == -castFacing && player.FacingDirection == castFacing &&
            player.Rb.linearVelocity == Vector2.zero && !player.JumpPressed && !player.DashPressed,
            "Locked casting ignores horizontal acceleration, turning, jump and dash input.");
        player.UnequipWeapon();
        check(player.Rb.gravityScale == airborneGravity, "Interrupting an airborne cast restores its previous gravity scale.");
        fixedUpdate.Invoke(player, null);
        check(player.Rb.linearVelocity.x * castFacing < 0f, "Interrupting the cast restores movement immediately.");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
        Set(player, "moveAcceleration", 0f);
        player.Rb.gravityScale = 0f;
        player.Rb.linearVelocity = Vector2.zero;
        player.EquipWeapon(weapon);
        yield return Wait(2.1f);
        InputSystem.RemoveDevice(mouse);
        InputSystem.RemoveDevice(keyboard);
        Object.Destroy(input);
        yield return null;
    }

    private static void InvokeUpdate(Player player) => typeof(Player).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(player, null);

    private static Player SkillPlayerAt(Vector3 position)
    {
        GameObject root = new GameObject("SkillPlayer", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(Animator));
        root.SetActive(false);
        root.transform.position = position;
        Player player = root.AddComponent<Player>();
        Transform ground = new GameObject("GroundCheck").transform;
        ground.SetParent(root.transform, false);
        Set(player, "groundCheck", ground);
        root.SetActive(true);
        player.enabled = false;
        player.Rb.gravityScale = 0f;
        player.StateMachine.Initialize(new PlayerState(player, player.StateMachine));
        return player;
    }

    private static GameObject GroundAt(Vector3 position)
    {
        GameObject ground = new GameObject("LightningTestGround", typeof(BoxCollider2D));
        ground.layer = LayerMask.NameToLayer("Ground");
        ground.transform.position = position;
        ground.GetComponent<BoxCollider2D>().size = new Vector2(3f, 0.4f);
        return ground;
    }

    private static Enemy EnemyAt(Vector3 position)
    {
        GameObject root = new GameObject("SkillEnemy", typeof(SpriteRenderer), typeof(BoxCollider2D));
        root.transform.position = position;
        root.GetComponent<BoxCollider2D>().size = Vector2.one * 0.3f;
        Enemy enemy = root.AddComponent<Enemy>();
        enemy.enabled = false;
        enemy.Rb.gravityScale = 0f;
        return enemy;
    }

    private static void ClearProjectiles()
    {
        foreach (SpellProjectile projectile in Object.FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None))
            Object.Destroy(projectile.gameObject);
    }

    private static bool IsCastingForVerification(this Weapon weapon) =>
        (bool)typeof(Weapon).GetProperty("IsCasting").GetValue(weapon);

    private static IEnumerator Wait(float seconds)
    {
        float deadline = Time.time + seconds;
        while (Time.time < deadline) yield return null;
    }

    private static bool Use(MethodInfo method, Player player, int slot) => (bool)method.Invoke(player, new object[] { slot });
    private static object Skill(Weapon weapon, int slot) => typeof(Weapon).GetMethod("GetSkill").Invoke(weapon, new object[] { slot });
    private static float Cooldown(Weapon weapon, int slot) => (float)typeof(Weapon).GetMethod("GetCooldownRemaining").Invoke(weapon, new object[] { slot });
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}
