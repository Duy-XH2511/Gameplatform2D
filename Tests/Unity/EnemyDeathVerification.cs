using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class EnemyDeathVerification
{
    private const string Pending = "EnemyDeathVerification.Pending";
    private static double started;

    static EnemyDeathVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Pump;
            new GameObject("VerificationDriver").AddComponent<CombatVerificationDriver>().Run(Verify(), Finish);
        };
    }

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        File.WriteAllText("enemy-death-results.txt", "");
        SessionState.SetBool(Pending, true);
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    private static void Pump()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup - started > 30d) Finish(1, "FAIL: Enemy death verification timed out.");
    }

    private static void Finish(int code, string message)
    {
        EditorApplication.update -= Pump;
        SessionState.SetBool(Pending, false);
        File.AppendAllText("enemy-death-results.txt", message + "\n");
        EditorApplication.Exit(code);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText("enemy-death-results.txt", "PASS: " + message + "\n");
    }

    private static Enemy CreateEnemy(AnimatorController controller)
    {
        GameObject go = new GameObject("DeathTestEnemy", typeof(SpriteRenderer), typeof(BoxCollider2D));
        Enemy enemy = go.AddComponent<Enemy>();
        enemy.enabled = false;
        enemy.Rb.gravityScale = 0f;
        enemy.Animator.runtimeAnimatorController = controller;
        return enemy;
    }

    private static void Set(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Check(field != null, "Inspector exposes " + name + ".");
        field.SetValue(target, value);
    }

    private static void VerifyHitStun()
    {
        Enemy enemy = CreateEnemy(null);
        GameObject player = new GameObject("HitStunTarget", typeof(BoxCollider2D));
        player.transform.position = Vector3.right * 0.5f;
        player.GetComponent<BoxCollider2D>().size = Vector2.one * 0.5f;
        Physics2D.SyncTransforms();
        Health playerHealth = player.AddComponent<Health>();
        typeof(Enemy).GetProperty("Player").GetSetMethod(true).Invoke(enemy, new object[] { player.transform });
        Set(enemy, "playerHealth", playerHealth);
        Set(enemy, "attackWindup", 0f);
        enemy.StateMachine.Initialize(enemy.AttackState);
        enemy.Rb.linearVelocity = new Vector2(3f, -2f);

        enemy.TakeDamage(0);
        Check(enemy.StateMachine.CurrentState == enemy.AttackState && enemy.Rb.linearVelocity.x == 3f,
            "Zero damage leaves an attack uninterrupted.");
        enemy.TakeDamage(1);
        Check(enemy.Health.CurrentHealth == 4, "A hit reduces Enemy health.");
        Check(enemy.Rb.linearVelocity == new Vector2(0f, -2f), "A hit immediately stops horizontal movement and preserves falling.");
        EnemyState stunnedState = enemy.StateMachine.CurrentState;
        Check(stunnedState != enemy.AttackState, "A hit cancels the active attack.");

        MethodInfo fixedUpdate = typeof(Enemy).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        int stepsBeforeRefresh = Mathf.RoundToInt(0.14f / Time.fixedDeltaTime);
        for (int i = 0; i < stepsBeforeRefresh; i++)
            fixedUpdate.Invoke(enemy, null);
        enemy.TryAttackHit();
        Check(playerHealth.CurrentHealth == 5, "Hit stun interrupts the attack and blocks attack callbacks.");

        enemy.TakeDamage(1);
        for (int i = 0; i < stepsBeforeRefresh; i++)
            fixedUpdate.Invoke(enemy, null);
        Check(enemy.Health.CurrentHealth == 3 && enemy.StateMachine.CurrentState == stunnedState,
            "A second hit deals damage and refreshes hit stun.");

        int remainingSteps = Mathf.CeilToInt(0.1f / Time.fixedDeltaTime);
        for (int i = 0; i < remainingSteps && enemy.StateMachine.CurrentState == stunnedState; i++)
            fixedUpdate.Invoke(enemy, null);
        Check(enemy.StateMachine.CurrentState == enemy.ChaseState && playerHealth.CurrentHealth == 5,
            "Enemy resumes chasing without finishing its interrupted attack.");

        Object.Destroy(enemy.gameObject);
        Object.Destroy(player);
    }

    private static IEnumerator VerifyRanges()
    {
        Enemy enemy = CreateEnemy(null);
        GameObject player = new GameObject("RangeTarget", typeof(BoxCollider2D));
        player.GetComponent<BoxCollider2D>().size = Vector2.one * 0.5f;
        Health playerHealth = player.AddComponent<Health>();
        typeof(Enemy).GetProperty("Player").GetSetMethod(true).Invoke(enemy, new object[] { player.transform });
        Set(enemy, "playerHealth", playerHealth);
        Set(enemy, "detectionRange", 2f);
        Set(enemy, "attackDuration", 0f);

        player.transform.position = Vector3.right * 0.75f;
        Physics2D.SyncTransforms();
        Check(enemy.CanSeePlayer(), "The right-facing ray detects Player on the right.");
        enemy.StateMachine.Initialize(enemy.ChaseState);

        player.transform.position = Vector3.left * 0.75f;
        Physics2D.SyncTransforms();
        Check(!enemy.CanSeePlayer(), "The right-facing ray misses Player behind Enemy.");
        Check(enemy.IsPlayerInAttackRange(), "Attack range includes Player behind Enemy.");
        enemy.StateMachine.CurrentState.Update();
        Check(enemy.StateMachine.CurrentState == enemy.AttackState, "A chasing Enemy can start an attack when Player crosses behind it within range.");
        Check(enemy.FacingDirection == -1 && enemy.CanSeePlayer(), "Enemy turns toward Player when starting an attack.");

        player.transform.position = new Vector3(0.75f, 0.75f, 0f);
        Physics2D.SyncTransforms();
        enemy.StateMachine.CurrentState.Update();
        Check(playerHealth.CurrentHealth == playerHealth.MaxHealth - 1, "An attack can hit Player on the opposite side.");
        Check(enemy.StateMachine.CurrentState == enemy.ChaseState, "Enemy tracks Player after an attack while Player remains in attack range.");
        enemy.Rb.linearVelocity = Vector2.right;
        enemy.StateMachine.CurrentState.Update();
        Check(enemy.StateMachine.CurrentState == enemy.ChaseState && enemy.Rb.linearVelocity.x == 0f,
            "Enemy waits in attack range during cooldown when the ray misses Player.");

        player.transform.position = new Vector3(-0.75f, 2f, 0f);
        Physics2D.SyncTransforms();
        Check(!enemy.CanSeePlayer(), "The horizontal ray misses Player above it.");
        Check(!enemy.IsPlayerInAttackRange(), "Attack range still limits vertical separation.");
        enemy.StateMachine.CurrentState.Update();
        Check(enemy.StateMachine.CurrentState == enemy.PatrolState, "Enemy resumes patrol when Player is outside both ranges.");

        player.transform.position = Vector3.left * 3f;
        Physics2D.SyncTransforms();
        Check(!enemy.CanSeePlayer(), "The ray ends at the configured detection range.");

        Object.Destroy(enemy.gameObject);
        Object.Destroy(player);
        yield return null;
    }

    private static IEnumerator VerifyScaledEnemyCombat()
    {
        Enemy enemy = CreateEnemy(null);
        BoxCollider2D enemyCollider = enemy.GetComponent<BoxCollider2D>();
        enemyCollider.size = new Vector2(0.4f, 0.39f);
        enemy.transform.localScale = new Vector3(12.126624f, 11.580776f, 1f);
        enemy.transform.position = Vector3.up * (enemyCollider.size.y * enemy.transform.localScale.y / 2f);
        Transform groundCheck = new GameObject("GroundCheck").transform;
        groundCheck.SetParent(enemy.transform, false);
        groundCheck.localPosition = new Vector3(0.21f, -0.195f, 0f);
        Set(enemy, "groundCheck", groundCheck);
        Set(enemy, "groundCheckOffsetX", groundCheck.localPosition.x);
        Set(enemy, "groundLayer", (LayerMask)(1 << 6));
        GameObject ground = new GameObject("NarrowPlatform", typeof(BoxCollider2D));
        ground.layer = 6;
        ground.transform.position = Vector3.down * 0.5f;
        ground.GetComponent<BoxCollider2D>().size = new Vector2(4f, 1f);

        GameObject player = new GameObject("ScaledEnemyTarget", typeof(BoxCollider2D));
        BoxCollider2D playerCollider = player.GetComponent<BoxCollider2D>();
        playerCollider.size = new Vector2(1.54f, 2.7275176f);
        playerCollider.offset = new Vector2(0f, 0.026241064f);
        player.transform.localScale = new Vector3(1.0515779f, 0.9095556f, 1f);
        player.transform.position = new Vector3(3.3f, 1.22f, 0f);
        Health playerHealth = player.AddComponent<Health>();
        typeof(Enemy).GetProperty("Player").GetSetMethod(true).Invoke(enemy, new object[] { player.transform });
        Set(enemy, "playerHealth", playerHealth);
        Set(enemy, "attackRange", 1.8f);
        Set(enemy, "attackDuration", 0f);
        Set(enemy, "detectionRange", 7f);
        Physics2D.SyncTransforms();

        enemy.StateMachine.Initialize(enemy.PatrolState);
        int direction = enemy.FacingDirection;
        player.SetActive(false);
        bool directionStayed = true;
        for (int i = 0; i < 4; i++)
        {
            enemy.StateMachine.CurrentState.Update();
            directionStayed &= enemy.FacingDirection == direction;
        }
        Check(directionStayed, "Patrol holds its direction when neither way is safe.");
        Check(enemy.Rb.position.x == 0f, "A blocked patrol stays in place.");

        ground.transform.position += Vector3.left * 2f;
        Physics2D.SyncTransforms();
        enemy.StateMachine.CurrentState.Update();
        Check(enemy.FacingDirection == -direction, "Patrol turns when the ground is safe in the opposite direction.");
        ground.transform.position += Vector3.right * 2f;
        enemy.Flip(direction);

        player.SetActive(true);
        player.transform.position = new Vector3(5.8f, 1.22f, 0f);
        Physics2D.SyncTransforms();
        Check(enemy.CanSeePlayer(), "The scaled Enemy's forward ray reaches the Player body.");
        enemy.StateMachine.CurrentState.Update();
        Check(enemy.StateMachine.CurrentState == enemy.ChaseState, "A blocked patrol still detects Player in front.");
        enemy.StateMachine.CurrentState.Update();
        Check(enemy.StateMachine.CurrentState == enemy.ChaseState && enemy.Rb.linearVelocity.x == 0f,
            "A blocked Enemy keeps Player in sight without walking over the edge.");

        player.transform.position = new Vector3(3.3f, 1.22f, 0f);
        Set(enemy, "detectionRange", 2.2f);
        Physics2D.SyncTransforms();
        Check(enemy.CanSeePlayer(), "A short detection range still reaches beyond a scaled Enemy's body.");
        enemy.StateMachine.CurrentState.Update();
        Check(enemy.StateMachine.CurrentState == enemy.AttackState, "A large Enemy can attack Player standing next to its body on the same floor.");
        enemy.StateMachine.CurrentState.Update();
        Check(playerHealth.CurrentHealth == playerHealth.MaxHealth - 1, "The scaled Enemy's attack damages Player.");

        Object.Destroy(enemy.gameObject);
        Object.Destroy(player);
        Object.Destroy(ground);
        yield return null;
    }

    private static IEnumerator Verify()
    {
        IEnumerator scaledEnemyChecks = VerifyScaledEnemyCombat();
        while (scaledEnemyChecks.MoveNext())
            yield return scaledEnemyChecks.Current;

        IEnumerator rangeChecks = VerifyRanges();
        while (rangeChecks.MoveNext())
            yield return rangeChecks.Current;

        VerifyHitStun();
        IEnumerator flashChecks = VerifyDamageFlash();
        while (flashChecks.MoveNext())
            yield return flashChecks.Current;

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath("Assets/DeathTest.controller");
        AnimatorState idle = controller.layers[0].stateMachine.AddState("Idle");
        controller.layers[0].stateMachine.defaultState = idle;
        controller.layers[0].stateMachine.AddState("Enemy_Death");
        controller.layers[0].stateMachine.AddState("CustomDeath");

        Enemy enemy = CreateEnemy(controller);
        enemy.TakeDamage(1);
        enemy.TakeDamage(999);
        Check(enemy.Health.IsDead && !enemy.Rb.simulated && !enemy.GetComponent<Collider2D>().enabled,
            "Lethal damage stops movement and collision immediately.");
        Check(enemy.Animator.enabled, "Death keeps Animator enabled to play the finishing animation.");
        enemy.enabled = true;
        yield return null;
        enemy.Animator.Update(0f);
        Check(enemy.Animator.GetCurrentAnimatorStateInfo(0).IsName("Enemy_Death"), "Death overrides hit stun and plays its animation even before Start.");
        Check(enemy != null, "Enemy remains visible at the start of its death animation.");
        yield return new WaitForSeconds(1.2f);
        Check(enemy == null, "Enemy disappears after the default death duration.");

        enemy = CreateEnemy(controller);
        Set(enemy, "deathAnimationState", "CustomDeath");
        Set(enemy, "deathDuration", 0.3f);
        GameObject player = new GameObject("AttackTarget");
        Health playerHealth = player.AddComponent<Health>();
        typeof(Enemy).GetProperty("Player").GetSetMethod(true).Invoke(enemy, new object[] { player.transform });
        Set(enemy, "playerHealth", playerHealth);
        enemy.TakeDamage(999);
        enemy.Animator.Update(0f);
        Check(enemy.Animator.GetCurrentAnimatorStateInfo(0).IsName("CustomDeath"), "Inspector can select a custom death state.");
        enemy.TryAttackHit();
        Check(playerHealth.CurrentHealth == playerHealth.MaxHealth, "Dead enemy cannot deal damage through attack callbacks.");
        yield return new WaitForSeconds(0.1f);
        Check(enemy != null, "Enemy is not removed before the configured duration.");
        yield return new WaitForSeconds(0.3f);
        Check(enemy == null, "Enemy disappears after the custom duration.");
        Object.Destroy(player);

        enemy = CreateEnemy(controller);
        Set(enemy, "deathAnimationState", "MissingState");
        Set(enemy, "deathDuration", 0.05f);
        enemy.TakeDamage(999);
        yield return new WaitForSeconds(0.15f);
        Check(enemy == null, "Missing death state still allows cleanup.");

        enemy = CreateEnemy(null);
        Set(enemy, "deathDuration", 0f);
        enemy.TakeDamage(999);
        yield return null;
        yield return null;
        Check(enemy == null, "No controller and zero duration remove the enemy safely.");
    }

    private static IEnumerator VerifyDamageFlash()
    {
        float originalFrameTime = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 60f;
        Enemy enemy = CreateEnemy(null);
        enemy.enabled = true;
        Color original = new Color(0.8f, 0.9f, 0.7f, 0.65f);
        enemy.Sr.color = original;

        enemy.TakeDamage(0);
        Check(enemy.Sr.color == original, "Zero damage does not tint the Enemy sprite.");
        enemy.TakeDamage(1);
        Color flash = enemy.Sr.color;
        Check(flash.r > original.r && flash.g < original.g && flash.b < original.b &&
            Mathf.Approximately(flash.a, original.a), "Damage flashes the Enemy red without changing opacity.");

        yield return new WaitForSeconds(0.07f);
        enemy.TakeDamage(1);
        yield return new WaitForSeconds(0.08f);
        Check(enemy.Sr.color == flash, "A second hit refreshes the red flash.");
        yield return new WaitForSeconds(0.08f);
        Check(enemy.Sr.color == original, "The flash restores the Enemy's original tint.");

        enemy.TakeDamage(1);
        enemy.enabled = false;
        Check(enemy.Sr.color == original, "Disabling the Enemy clears the red flash.");
        enemy.enabled = true;
        enemy.TakeDamage(999);
        Check(enemy.Health.IsDead && enemy.Sr.color == flash, "A lethal hit also flashes.");
        yield return new WaitForSeconds(0.2f);
        Check(enemy != null && enemy.Sr.color == original, "The red flash clears during the death animation.");

        Time.captureDeltaTime = originalFrameTime;
        Object.Destroy(enemy.gameObject);
    }
}
