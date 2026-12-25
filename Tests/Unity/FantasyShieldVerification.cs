using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Runs through the full combat project's real projectile, beam and melee hit paths.
[InitializeOnLoad]
public static class FantasyShieldVerification
{
    private const string Pending = "FantasyShieldVerification.Pending";
    private static double started;

    static FantasyShieldVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            Time.captureDeltaTime = 1f / 60f;
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Pump;
            new GameObject("VerificationDriver").AddComponent<CombatVerificationDriver>().Run(
                SessionState.GetBool(Pending + ".Balance", false) ? CombatBalanceVerification.Verify(Check) : Verify(), Finish);
        };
    }

    public static void Run()
    {
        SessionState.SetBool(Pending + ".Balance", false);
        StartChecks();
    }

    public static void RunBalance()
    {
        SessionState.SetBool(Pending + ".Balance", true);
        StartChecks();
    }

    private static void StartChecks()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        File.WriteAllText("combat-verification-results.txt", "");
        SessionState.SetBool(Pending, true);
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    private static void Pump()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup - started > 90d) Finish(1, "FAIL: combat checks timed out.");
    }

    private static void Finish(int code, string message)
    {
        EditorApplication.update -= Pump;
        SessionState.SetBool(Pending, false);
        File.AppendAllText("combat-verification-results.txt", message + "\n");
        EditorApplication.Exit(code);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText("combat-verification-results.txt", "PASS: " + message + "\n");
    }

    private static IEnumerator Verify()
    {
        GameObject skeletonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Enemy/Fantasy/Prefabs/Skeleton.prefab");
        foreach (string attack in new[] { "Projectile", "Beam", "Melee" })
        {
            foreach (int side in new[] { 1, -1 })
            {
                Enemy skeleton = Object.Instantiate(skeletonPrefab).GetComponent<Enemy>();
                skeleton.enabled = false;
                skeleton.Rb.bodyType = RigidbodyType2D.Kinematic;
                skeleton.StateMachine.Initialize(skeleton.GuardState);
                Physics2D.SyncTransforms();
                Check(skeleton.IsGuarding && skeleton.Health.CurrentHealth == 6, "Skeleton starts with full health and an active shield.");
                Player player = null;
                if (attack == "Projectile")
                {
                    SpellProjectile template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Combat/Prefabs/SpellProjectile.prefab")
                        .GetComponent<SpellProjectile>();
                    SpellProjectile spell = Object.Instantiate(template, new Vector3(side * 2f, 1.75f), Quaternion.identity);
                    spell.Launch(null, -side, 1);
                }
                else if (attack == "Beam")
                {
                    WeaponSkill skill = new WeaponSkill();
                    Set(skill, "kind", WeaponSkillKind.Beam);
                    Set(skill, "range", 5f);
                    Set(skill, "radius", 0.1f);
                    Set(skill, "damage", 1);
                    SkillAreaEffect.Create(new Vector3(side * 2f, 1f), skill, null, facing: -side).Release();
                }
                else
                {
                    GameObject root = new GameObject("ShieldTestPlayer", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(Animator));
                    root.SetActive(false);
                    root.transform.position = new Vector3(side, 1f);
                    player = root.AddComponent<Player>();
                    Transform ground = new GameObject("GroundCheck").transform;
                    ground.SetParent(root.transform, false);
                    Set(player, "groundCheck", ground);
                    root.SetActive(true);
                    player.enabled = false;
                    player.Rb.bodyType = RigidbodyType2D.Kinematic;
                    player.StateMachine.Initialize(new PlayerState(player, player.StateMachine));
                    player.Flip(-side);
                    Weapon sword = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Weapons/Melee/Prefabs/FireSword.prefab"))
                        .GetComponent<Weapon>();
                    Set(sword.GetSkill(0), "damage", 1);
                    Check(player.EquipWeapon(sword) && sword.TryUseSkill(0, Vector3.zero), "An actual sword can start its attack.");
                }
                yield return new WaitForSeconds(0.3f);
                Check(skeleton.Health.CurrentHealth == (side == 1 ? 6 : 5),
                    attack + (side == 1 ? " is blocked by the front shield." : " bypasses the shield from behind.") +
                    " HP=" + skeleton.Health.CurrentHealth + ", facing=" + skeleton.FacingDirection +
                    ", guarding=" + skeleton.IsGuarding + ", state=" + skeleton.StateMachine.CurrentState.GetType().Name + ".");
                Object.Destroy(skeleton.gameObject);
                if (player != null) Object.Destroy(player.gameObject);
                yield return new WaitForSeconds(0.3f);
            }
        }
    }

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}
