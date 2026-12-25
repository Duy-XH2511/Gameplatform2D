using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CombatBalanceVerification
{
    public static IEnumerator Verify(Action<bool, string> check)
    {
        string[] paths = {
            "Assets/Combat/Prefabs/WeaponPickup.prefab",
            "Assets/Weapons/BookGreen/Prefabs/BookGreen.prefab",
            "Assets/Weapons/LightningBook/Prefabs/LightningBook.prefab",
            "Assets/Weapons/firebook/Prefabs/Firebook.prefab",
            "Assets/Weapons/StoneBook/Prefabs/StoneBook.prefab",
            "Assets/Weapons/Melee/Prefabs/FireSword.prefab",
            "Assets/Weapons/Melee/Prefabs/FrostSword.prefab"
        };
        int[] primaryDamage = { 1, 2, 1, 2, 3, 2, 2 };
        int[] secondaryDamage = { 2, 3, 2, 3, 4, 4, 3 };
        float[] primaryReach = { 6f, 6f, 8f, 7f, 4.5f, 1.25f, 1.15f };
        float[] secondaryReach = { 4.5f, 7f, 8f, 7f, 6f, 1.6f, 1.4f };

        for (int i = 0; i < paths.Length; i++)
        {
            Vector3 origin = new Vector3(1000f + i * 40f, 200f);
            Player player = CreatePlayer(origin);
            Weapon weapon = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(paths[i])).GetComponent<Weapon>();
            string label = weapon.name;
            check(player.EquipWeapon(weapon), label + " equips with both skills configured.");
            GameObject floor = new GameObject("BalanceFloor", typeof(BoxCollider2D));
            floor.layer = 6;
            floor.transform.position = origin + Vector3.down * 1.3f;
            floor.GetComponent<BoxCollider2D>().size = new Vector2(35f, 0.4f);
            bool melee = weapon.GetSkill(0).Kind == WeaponSkillKind.Melee;
            float reach = primaryReach[i];
            if (weapon.GetSkill(0).UseEffectPrefabTransform)
            {
                GameObject artwork = weapon.GetSkill(0).EffectPrefab;
                reach = artwork.transform.localPosition.x + artwork.GetComponent<SpriteRenderer>().sprite.bounds.max.x * artwork.transform.localScale.x;
            }
            Enemy target = EnemyAt(origin + Vector3.right * (melee ? 1f : i == 3 ? 6.6f : 2.5f));
            Physics2D.SyncTransforms();
            check(weapon.TryUseSkill(0, new Vector3(0.65f, 0.1f)), label + " starts its primary.");
            if (i == 3)
            {
                yield return new WaitForSeconds(0.72f);
                check(!weapon.CanUseSkill(0), "Fireball must still cool down after its cast animation ends.");
                yield return new WaitForSeconds(0.12f);
                check(weapon.CanUseSkill(0), "Fireball becomes available after its 0.8-second cooldown.");
            }
            else
                yield return new WaitForSeconds(1f);
            check(target.Health.CurrentHealth == 5 - primaryDamage[i], label + " primary applies its balanced damage once.");
            Object.Destroy(target.gameObject);
            yield return null;

            if (!melee)
            {
                target = EnemyAt(origin + Vector3.right * (secondaryReach[i] + 1f));
                Physics2D.SyncTransforms();
                check(!weapon.TryUseSkill(1, Vector3.zero) && weapon.GetCooldownRemaining(1) == 0f,
                    label + " cannot lock a secondary onto an enemy beyond its new reach.");
                Object.Destroy(target.gameObject);
                yield return null;
            }
            float targetDistance = melee ? 1.3f : secondaryReach[i] - 0.5f;
            target = EnemyAt(origin + Vector3.right * targetDistance);
            Physics2D.SyncTransforms();
            check(weapon.TryUseSkill(1, Vector3.zero), label + " can use its secondary within reach.");
            yield return new WaitForSeconds(1.75f);
            check(target.Health.CurrentHealth == 5 - secondaryDamage[i], label + " secondary applies its balanced damage once.");
            check(!weapon.CanUseSkill(1) && weapon.CanUseSkill(0), label + " leaves primary available while the strong skill cools down.");
            yield return new WaitForSeconds(2.1f);
            check(weapon.CanUseSkill(1), label + " secondary becomes available after its cooldown.");
            Object.Destroy(target.gameObject);
            yield return null;

            float clearance = melee ? 0.5f : 3f;
            SpellProjectile projectile = weapon.SpellPrefab;
            if (weapon.GetSkill(0).Kind == WeaponSkillKind.Projectile && projectile != null)
            {
                Vector3 scale = projectile.transform.lossyScale;
                float radius = projectile.GetComponent<CircleCollider2D>().radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
                clearance = 0.65f + radius + 1.1f;
            }
            target = EnemyAt(origin + Vector3.right * (reach + clearance));
            Physics2D.SyncTransforms();
            check(weapon.TryUseSkill(0, new Vector3(0.65f, 0.1f)), label + " can cast without a nearby primary target.");
            if (weapon.GetSkill(0).Kind == WeaponSkillKind.Beam)
            {
                yield return new WaitForSeconds(0.3f);
                SkillAreaEffect effect = Object.FindAnyObjectByType<SkillAreaEffect>();
                SpriteRenderer art = effect.GetComponentInChildren<SpriteRenderer>();
                check(art != null && Mathf.Abs(art.bounds.max.x - effect.transform.position.x - reach) < 0.05f,
                    label + " beam artwork ends at the configured damage reach.");
            }
            yield return new WaitForSeconds(1.5f);
            check(target.Health.CurrentHealth == 5, label + " primary cannot damage an enemy beyond its new reach.");
            Object.Destroy(target.gameObject);
            Object.Destroy(player.gameObject);
            Object.Destroy(floor);
            yield return null;
        }
    }

    private static Player CreatePlayer(Vector3 position)
    {
        GameObject root = new GameObject("BalancePlayer", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(Animator));
        root.SetActive(false);
        root.transform.position = position;
        Player player = root.AddComponent<Player>();
        Transform ground = new GameObject("GroundCheck").transform;
        ground.SetParent(root.transform, false);
        typeof(Player).GetField("groundCheck", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, ground);
        root.SetActive(true);
        player.enabled = false;
        player.Rb.bodyType = RigidbodyType2D.Kinematic;
        player.StateMachine.Initialize(new PlayerState(player, player.StateMachine));
        return player;
    }

    private static Enemy EnemyAt(Vector3 position)
    {
        GameObject root = new GameObject("BalanceTarget", typeof(SpriteRenderer), typeof(BoxCollider2D));
        root.transform.position = position;
        root.GetComponent<BoxCollider2D>().size = Vector2.one * 0.2f;
        Enemy enemy = root.AddComponent<Enemy>();
        enemy.enabled = false;
        enemy.Rb.bodyType = RigidbodyType2D.Kinematic;
        return enemy;
    }
}
