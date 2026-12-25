using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class FantasyMonsterVerification
{
    private const string Pending = "FantasyMonsterVerification.Pending";
    private const string Folder = "Assets/Enemy/Fantasy";
    private static double started;

    static FantasyMonsterVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            Time.captureDeltaTime = 1f / 60f;
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Pump;
            new GameObject("VerificationDriver").AddComponent<CombatVerificationDriver>().Run(Verify(), Finish);
        };
    }

    public static void BuildAndRun()
    {
        try
        {
            Type generator = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("FantasyMonsterAssetGenerator")).FirstOrDefault(type => type != null);
            if (generator == null) throw new Exception("Fantasy monster asset generator is missing.");
            generator.GetMethod("CreateAssets").Invoke(null, null);
            Run();
        }
        catch (Exception error) { Finish(1, "FAIL: " + error); }
    }

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        File.WriteAllText("fantasy-monster-results.txt", "");
        SessionState.SetBool(Pending, true);
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    private static void Pump()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup - started > 75d) Finish(1, "FAIL: monster checks timed out.");
    }

    private static void Finish(int code, string message)
    {
        EditorApplication.update -= Pump;
        SessionState.SetBool(Pending, false);
        File.AppendAllText("fantasy-monster-results.txt", message + "\n");
        EditorApplication.Exit(code);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText("fantasy-monster-results.txt", "PASS: " + message + "\n");
    }

    private static Enemy Spawn(string name, Vector2 position)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Prefabs/" + name + ".prefab");
        Check(prefab != null, name + " has a ready-to-place prefab.");
        Check(prefab.GetComponentsInChildren<Transform>(true)
            .All(child => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0),
            name + " has no missing script references.");
        Enemy enemy = Object.Instantiate(prefab, position, Quaternion.identity).GetComponent<Enemy>();
        Check(enemy != null && enemy.Health != null && enemy.GetComponent<EnemyHealthBar>() != null,
            name + " integrates with enemy targeting, health and the health bar.");
        return enemy;
    }

    private static GameObject PlayerAt(Vector2 position)
    {
        GameObject player = new GameObject("MonsterTarget", typeof(BoxCollider2D), typeof(Health));
        player.tag = "Player";
        player.layer = 9;
        player.transform.position = position;
        player.GetComponent<BoxCollider2D>().size = new Vector2(0.7f, 1.4f);
        return player;
    }

    private static void HitFrom(Enemy enemy, Vector2 source)
    {
        MethodInfo hit = typeof(Enemy).GetMethod("TakeDamage", new[] { typeof(int), typeof(Vector2) });
        Check(hit != null, "Combat can identify the origin of a hit for directional shields.");
        hit.Invoke(enemy, new object[] { 1, source });
    }

    private static IEnumerator Verify()
    {
        GameObject horizontalTarget = PlayerAt(new Vector2(20f, 8f));
        EnemyProjectile horizontalTemplate = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Prefabs/MushroomSpore.prefab")
            .GetComponent<EnemyProjectile>();
        foreach (Vector2 aim in new[] { new Vector2(4f, 6f), new Vector2(-4f, -6f), Vector2.up })
        {
            EnemyProjectile shot = Object.Instantiate(horizontalTemplate, new Vector3(0f, 3f), Quaternion.identity);
            shot.Launch(aim, horizontalTarget.GetComponent<Health>(), 1);
            yield return new WaitForSeconds(0.12f);
            Check(shot != null && Mathf.Abs(shot.transform.position.y - 3f) < 0.001f,
                "Enemy projectile keeps its launch height even with a diagonal or vertical aim.");
            Check(shot.transform.position.x * (aim.x < 0f ? -1f : 1f) > 0.3f,
                "Enemy projectile travels left or right at full horizontal speed.");
            Object.Destroy(shot.gameObject);
            yield return null;
        }
        Object.Destroy(horizontalTarget);
        yield return null;

        GameObject floor = new GameObject("TestFloor", typeof(BoxCollider2D));
        floor.layer = 6;
        floor.transform.position = new Vector3(0f, -0.5f);
        floor.GetComponent<BoxCollider2D>().size = new Vector2(60f, 1f);

        foreach (string name in new[] { "Goblin", "FlyingEye", "Mushroom", "Skeleton" })
        {
            Enemy enemy = Spawn(name, name == "FlyingEye" ? Vector2.up * 2f : Vector2.zero);
            yield return null;
            AnimatorController controller = enemy.Animator.runtimeAnimatorController as AnimatorController;
            Check(controller != null, name + " has an animation controller.");
            foreach (string state in new[] { "Enemy_Idle", "Enemy_Walk", "Enemy_Attack", "Enemy_Hit", "Enemy_Death" })
            {
                AnimatorState animation = controller.layers[0].stateMachine.states.Select(child => child.state)
                    .FirstOrDefault(candidate => candidate.name == state);
                Check(animation != null && animation.motion is AnimationClip clip && clip.length > 0f,
                    name + " has a playable " + state + " animation.");
            }
            // Fixed-size frames and a shared pivot prevent auto-cropped attacks from shifting the body.
            foreach (AnimationClip clip in controller.animationClips)
            {
                foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                {
                    Sprite[] sprites = AnimationUtility.GetObjectReferenceCurve(clip, binding)
                        .Select(frame => frame.value).OfType<Sprite>().ToArray();
                    Check(sprites.Length > 1 && sprites.All(sprite => sprite.rect.size == new Vector2(150f, 150f) &&
                        sprite.pivot == sprites[0].pivot), name + " keeps a stable sprite frame in " + clip.name + ".");
                }
            }
            int before = enemy.Health.CurrentHealth;
            enemy.TakeDamage(1);
            Check(enemy.Health.CurrentHealth == before - 1, name + " receives damage.");
            enemy.TakeDamage(999);
            Check(enemy.Health.IsDead && !enemy.Rb.simulated && !enemy.GetComponent<Collider2D>().enabled,
                name + " stops movement and collisions on death.");
            enemy.Animator.Update(0f);
            Check(enemy.Animator.GetCurrentAnimatorStateInfo(0).IsName("Enemy_Death"), name + " plays its death animation.");
            yield return new WaitForSeconds(0.7f);
            Check(enemy == null, name + " cleans itself up after death.");
        }

        GameObject target = PlayerAt(new Vector2(4f, 0.8f));
        Enemy goblin = Spawn("Goblin", Vector2.zero);
        yield return new WaitForSeconds(0.15f);
        Check(goblin.StateMachine.CurrentState == goblin.ChaseState && goblin.Rb.linearVelocity.x > 2.5f,
            "Goblin detects and quickly closes on the player.");
        target.transform.position = goblin.transform.position + new Vector3(0.8f, 0.8f);
        Physics2D.SyncTransforms();
        yield return new WaitForSeconds(0.8f);
        Check(target.GetComponent<Health>().CurrentHealth < 5, "Goblin's attack deals damage after windup.");
        Object.Destroy(goblin.gameObject);
        Object.Destroy(target);
        yield return null;

        target = PlayerAt(new Vector2(3f, 4f));
        Enemy eye = Spawn("FlyingEye", new Vector2(0f, 2f));
        yield return new WaitForSeconds(0.2f);
        Check(eye.Rb.gravityScale == 0f && eye.Rb.linearVelocity.y > 0f && eye.transform.position.y > 2f,
            "Flying Eye pursues an elevated player without ground checks or gravity.");
        GameObject wall = new GameObject("FlightWall", typeof(BoxCollider2D));
        wall.layer = 7;
        wall.transform.position = new Vector3(1.5f, 3f);
        wall.GetComponent<BoxCollider2D>().size = new Vector2(0.2f, 8f);
        yield return new WaitForSeconds(0.7f);
        Check(eye.transform.position.x < 1.4f, "Flying Eye cannot pass through terrain.");
        Object.Destroy(wall);
        Object.Destroy(eye.gameObject);
        Object.Destroy(target);
        yield return null;

        target = PlayerAt(new Vector2(4f, 0.8f));
        Enemy mushroom = Spawn("Mushroom", Vector2.zero);
        yield return new WaitForSeconds(0.2f);
        Check(target.GetComponent<Health>().CurrentHealth == 5, "Mushroom's windup gives time to dodge.");
        yield return new WaitForSeconds(1.4f);
        Check(target.GetComponent<Health>().CurrentHealth == 4, "A mushroom spore reaches and damages a distant player once.");
        Object.Destroy(mushroom.gameObject);
        Object.Destroy(target);
        yield return null;

        target = PlayerAt(new Vector2(4f, 0.8f));
        mushroom = Spawn("Mushroom", Vector2.zero);
        yield return new WaitForSeconds(0.4f);
        mushroom.TakeDamage(999);
        yield return new WaitForSeconds(1.5f);
        Check(target.GetComponent<Health>().CurrentHealth == 5, "Killing Mushroom during windup cancels its shot.");
        Object.Destroy(target);
        yield return null;

        target = PlayerAt(new Vector2(4f, 0.8f));
        mushroom = Spawn("Mushroom", Vector2.zero);
        wall = new GameObject("SporeWall", typeof(BoxCollider2D));
        wall.layer = 7;
        wall.transform.position = new Vector3(2f, 1f);
        wall.GetComponent<BoxCollider2D>().size = new Vector2(0.1f, 2f);
        yield return new WaitForSeconds(1.8f);
        Check(target.GetComponent<Health>().CurrentHealth == 5, "Mushroom cannot shoot through a wall.");
        Object.Destroy(wall);
        Object.Destroy(mushroom.gameObject);
        Object.Destroy(target);
        yield return null;

        target = PlayerAt(new Vector2(3f, 0.8f));
        Enemy skeleton = Spawn("Skeleton", Vector2.zero);
        yield return new WaitForSeconds(0.2f);
        skeleton.Animator.Update(0f);
        Check(skeleton.Animator.GetCurrentAnimatorStateInfo(0).IsName("Enemy_Shield"), "Skeleton visibly raises its shield.");
        int hp = skeleton.Health.CurrentHealth;
        HitFrom(skeleton, (Vector2)skeleton.transform.position + Vector2.right * 3f);
        Check(skeleton.Health.CurrentHealth == hp, "Shield blocks an incoming front hit.");
        yield return new WaitForSeconds(0.85f);
        Check(!skeleton.IsGuarding, "An uninterrupted shield expires naturally.");
        hp = skeleton.Health.CurrentHealth;
        HitFrom(skeleton, (Vector2)skeleton.transform.position + Vector2.right * 3f);
        Check(skeleton.Health.CurrentHealth == hp - 1, "Skeleton exposes a punish window between shield uses.");
        Object.Destroy(skeleton.gameObject);
        yield return null;
        skeleton = Spawn("Skeleton", Vector2.zero);
        yield return new WaitForSeconds(0.2f);
        hp = skeleton.Health.CurrentHealth;
        HitFrom(skeleton, (Vector2)skeleton.transform.position + Vector2.left * 3f);
        Check(skeleton.Health.CurrentHealth == hp - 1, "A rear hit bypasses the shield.");
        Object.Destroy(skeleton.gameObject);
        Object.Destroy(target);
        yield return null;

        target = PlayerAt(new Vector2(4f, 0.8f));
        mushroom = Spawn("Mushroom", Vector2.zero);
        yield return new WaitForSeconds(0.2f);
        target.transform.position += Vector3.up * 2f;
        yield return new WaitForSeconds(1.5f);
        Check(target.GetComponent<Health>().CurrentHealth == 5, "Moving after Mushroom aims dodges its non-homing shot.");
        Object.Destroy(mushroom.gameObject);
        Object.Destroy(target);
        yield return null;

        target = PlayerAt(new Vector2(4f, 0.8f));
        GameObject bystander = new GameObject("FriendlyMonster", typeof(BoxCollider2D), typeof(Health));
        bystander.transform.position = new Vector3(1f, 0.8f);
        EnemyProjectile sporePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Prefabs/MushroomSpore.prefab")
            .GetComponent<EnemyProjectile>();
        wall = new GameObject("ThinSporeWall", typeof(BoxCollider2D));
        wall.layer = 7;
        wall.transform.position = new Vector3(2f, 0.8f);
        wall.GetComponent<BoxCollider2D>().size = new Vector2(0.05f, 2f);
        EnemyProjectile spore = Object.Instantiate(sporePrefab, new Vector3(0f, 0.8f), Quaternion.identity);
        SetSporeSpeed(spore, 500f);
        spore.Launch(Vector2.right, target.GetComponent<Health>(), 1);
        yield return new WaitForSeconds(0.1f);
        Check(spore == null && target.GetComponent<Health>().CurrentHealth == 5,
            "A launched high-speed spore is stopped by a thin wall before the player.");
        Check(bystander.GetComponent<Health>().CurrentHealth == 5, "Spores do not damage other monsters.");
        Object.Destroy(wall);
        yield return null;

        spore = Object.Instantiate(sporePrefab, new Vector3(0f, 0.8f), Quaternion.identity);
        SetSporeSpeed(spore, 500f);
        spore.Launch(Vector2.right, target.GetComponent<Health>(), 1);
        yield return new WaitForSeconds(0.1f);
        Check(spore == null && target.GetComponent<Health>().CurrentHealth == 4 && bystander.GetComponent<Health>().CurrentHealth == 5,
            "A spore passes friendly bodies and damages the player exactly once.");

        target.transform.position = new Vector3(20f, 0.8f);
        Physics2D.SyncTransforms();
        spore = Object.Instantiate(sporePrefab, new Vector3(0f, 0.8f), Quaternion.identity);
        SetSporeSpeed(spore, 500f);
        spore.Launch(Vector2.right, target.GetComponent<Health>(), 1);
        yield return new WaitForSeconds(0.1f);
        Check(spore == null && target.GetComponent<Health>().CurrentHealth == 4,
            "A missed spore expires at its maximum range. Remaining object=" + (spore != null) +
            ", target HP=" + target.GetComponent<Health>().CurrentHealth + ".");
        Object.Destroy(bystander);
        Object.Destroy(target);
        Object.Destroy(floor);
        yield return null;
    }

    private static void SetSporeSpeed(EnemyProjectile spore, float speed)
    {
        typeof(EnemyProjectile).GetField("speed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(spore, speed);
    }
}
