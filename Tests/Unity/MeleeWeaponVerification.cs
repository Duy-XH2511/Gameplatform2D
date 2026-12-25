using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

public static class MeleeWeaponVerification
{
    public static void VerifyScene(Action<bool, string> check)
    {
        EditorSceneManager.OpenScene("Assets/_Scenes/SampleScene.unity");
        Player player = Object.FindAnyObjectByType<Player>();
        Rect area = new SerializedObject(player.GetComponent<RestartOnDeath>()).FindProperty("playableArea").rectValue;
        foreach (UnityEngine.Tilemaps.TilemapCollider2D collider in Object.FindObjectsByType<UnityEngine.Tilemaps.TilemapCollider2D>(FindObjectsSortMode.None))
            collider.ProcessTilemapChanges();
        Physics2D.SyncTransforms();
        foreach (string name in new[] { "FireSword", "FrostSword" })
        {
            GameObject sword = GameObject.Find(name + "_Demo");
            check(sword != null && PrefabUtility.IsPartOfPrefabInstance(sword) && sword.GetComponent<Weapon>().CanBePickedUp,
                name + " is saved in SampleScene as a usable linked pickup.");
            check(area.Contains(sword.transform.position) && sword.GetComponent<Collider2D>().enabled,
                name + " has an active pickup collider inside the playable area.");
            var pickup = sword.GetComponent<Collider2D>().bounds;
            float standingHeight = player.GetComponent<Collider2D>().bounds.size.y;
            var floor = Physics2D.Raycast(pickup.center, Vector2.down, pickup.extents.y + standingHeight,
                LayerMask.GetMask("Ground", "Wall"));
            check(floor.collider != null && floor.point.y < pickup.max.y,
                name + " can be picked up by a player standing on the terrain below it.");
        }
    }

    public static IEnumerator Verify(Action<bool, string> check)
    {
        Vector3 origin = new Vector3(350f, 200f, 0f);
        GameObject root = new GameObject("MeleePlayer", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(Animator));
        root.SetActive(false);
        root.transform.position = origin;
        root.GetComponent<Animator>().runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/TestPlayer.controller");
        Player player = root.AddComponent<Player>();
        Transform ground = new GameObject("GroundCheck").transform;
        ground.SetParent(root.transform, false);
        Set(player, "groundCheck", ground);
        root.SetActive(true);
        player.enabled = false;
        player.Rb.gravityScale = 0f;
        PlayerState movement = new PlayerState(player, player.StateMachine);
        player.StateMachine.Initialize(movement);
        Weapon template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Combat/Prefabs/WeaponPickup.prefab").GetComponent<Weapon>();
        Weapon sword = Object.Instantiate(template, origin, Quaternion.identity);
        foreach (int slot in new[] { 0, 1 })
        {
            WeaponSkill skill = sword.GetSkill(slot);
            Set(skill, "kind", WeaponSkillKind.Melee);
            Set(skill, "windup", 0.05f);
            Set(skill, "castDuration", 0.28f);
            Set(skill, "cooldown", 0.28f);
            Set(skill, "forwardOffset", 1f);
            Set(skill, "radius", 0.6f);
            Set(skill, "damage", 1);
        }
        check(player.EquipWeapon(sword), "Sword equips without projectile dependencies.");
        Enemy left = EnemyAt(origin + Vector3.left);
        left.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one * 0.2f;
        Enemy right = EnemyAt(origin + Vector3.right);
        Enemy entering = EnemyAt(origin + Vector3.right * 8f);
        Physics2D.SyncTransforms();
        check(player.TryUseSkill(0), "Melee attack starts.");
        check(player.StateMachine.CurrentState == movement, "Melee preserves the locomotion state for running and jumping.");
        typeof(Player).GetProperty("MoveInput").SetValue(player, Vector2.right);
        player.StateMachine.changeState(player.MoveState);
        player.MoveState.Update();
        check(Mathf.Approximately(player.Rb.linearVelocity.x, player.MoveSpeed) && sword.IsCasting,
            "Running keeps full movement speed while the sword swings.");
        player.StateMachine.changeState(player.JumpState);
        check(player.Rb.linearVelocity.y == player.JumpForce && sword.IsCasting, "Jumping does not cancel the sword swing.");
        typeof(Player).GetProperty("MoveInput").SetValue(player, Vector2.zero);
        player.StateMachine.changeState(movement);
        player.Rb.linearVelocity = Vector2.zero;
        check(left.Health.CurrentHealth == 5 && right.Health.CurrentHealth == 5, "Sword cannot deal damage during windup.");
        player.Flip(-1f);
        yield return Wait(0.08f);
        check(left.Health.CurrentHealth == 4 && right.Health.CurrentHealth == 5, "Turning before impact makes the sword hit the visible facing direction once.");
        root.transform.position = origin + Vector3.right * 4f;
        entering.transform.position = origin + Vector3.right * 3f;
        Physics2D.SyncTransforms();
        yield return Wait(0.04f);
        check(entering.Health.CurrentHealth == 4, "The active slash follows a running player and can hit an enemy entering its window.");
        yield return Wait(0.22f);
        check(left.Health.CurrentHealth == 4 && entering.Health.CurrentHealth == 4, "An active slash never damages the same enemy twice.");

        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        PlayerInput input = root.AddComponent<PlayerInput>();
        input.notificationBehavior = PlayerNotifications.InvokeUnityEvents;
        input.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Player/Input/Player.inputactions");
        input.defaultActionMap = "Player";
        PlayerInput.ActionEvent attack = new PlayerInput.ActionEvent(input.actions.FindAction("Player/Attack"));
        attack.AddListener(player.OnAttack);
        input.actionEvents = new[] { attack };
        input.SwitchCurrentControlScheme("Keyboard", keyboard, mouse);
        input.ActivateInput();
        input.SwitchCurrentActionMap("Player");
        check(player.TryUseSkill(0), "A second sword swing starts after recovery.");
        yield return Wait(0.20f);
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        InputSystem.Update();
        InvokeUpdate(player);
        yield return Wait(0.10f);
        InvokeUpdate(player);
        check(sword.IsCasting && sword.GetCooldownRemaining(0) > 0.15f, "A click near recovery is buffered into the next swing without another click.");
        player.StateMachine.changeState(player.DashState);
        check(!sword.IsCasting, "Dashing cancels the sword swing immediately.");
        int health = entering.Health.CurrentHealth;
        yield return Wait(0.15f);
        check(entering.Health.CurrentHealth == health, "Cancelled slash cannot leave delayed damage behind.");
        player.StateMachine.changeState(movement);
        yield return Wait(0.2f);
        check(player.TryUseSkill(1), "The sword supports an independent secondary attack.");
        player.UnequipWeapon();
        yield return Wait(0.15f);
        check(entering.Health.CurrentHealth == health, "Dropping a sword during windup cancels its damage.");

        player.EquipWeapon(sword);
        yield return Wait(0.3f);
        check(player.TryUseSkill(0), "A swing starts before checking buffer expiry.");
        InputSystem.QueueStateEvent(mouse, new MouseState());
        InputSystem.Update();
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        InputSystem.Update();
        InvokeUpdate(player);
        yield return Wait(0.32f);
        InvokeUpdate(player);
        check(!sword.IsCasting, "An early buffered click expires instead of causing a delayed unwanted swing.");
        player.UnequipWeapon();

        foreach (string name in new[] { "FireSword", "FrostSword" })
        {
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Weapons/Melee/Data/" + name + ".asset");
            check(data != null && data.Icon != null && data.WeaponPrefab != null && data.WeaponPrefab.HasUsableSkills,
                name + " has a sliced sprite, weapon data and two usable melee skills.");
            Weapon sample = Object.Instantiate(data.WeaponPrefab, origin, Quaternion.identity);
            check(player.EquipWeapon(sample) && player.TryUseSkill(0), name + " can be equipped and swung from its saved prefab.");
            Vector3 position = sample.transform.localPosition;
            Vector3 scale = sample.transform.localScale;
            Animator animator = sample.Animator;
            animator.Update(0f);
            animator.Update(0.10f);
            check(animator.GetCurrentAnimatorStateInfo(0).IsName("Sword_Slash") &&
                Mathf.Abs(Mathf.DeltaAngle(sample.transform.localEulerAngles.z, -70f)) > 15f,
                name + " visibly rotates its blade during a quick slash.");
            check(sample.transform.localPosition == position && sample.transform.localScale == scale,
                name + " animation keeps the hand position and held scale stable.");
            yield return Wait(0.35f);
            check(player.TryUseSkill(1), name + " can perform its heavy slash after the quick slash.");
            player.UnequipWeapon();
            Object.Destroy(sample.gameObject);
        }
        // Forest chests intentionally contain books only. Exercise swords in their own table.
        var swordTable = ScriptableObject.CreateInstance<WeaponLootTable>();
        var settings = new SerializedObject(swordTable);
        var weapons = settings.FindProperty("weapons");
        weapons.arraySize = 2;
        weapons.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Weapons/Melee/Data/FireSword.asset");
        weapons.GetArrayElementAtIndex(1).objectReferenceValue = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Weapons/Melee/Data/FrostSword.asset");
        settings.ApplyModifiedPropertiesWithoutUndo();
        check(swordTable.TryRoll(0f, 0f, out var fire) && fire.WeaponId == "fire-sword" &&
              swordTable.TryRoll(1f, 1f, out var frost) && frost.WeaponId == "frost-sword",
            "Both sword prefabs can drop when configured as chest rewards.");
        Object.Destroy(swordTable);
        InputSystem.RemoveDevice(mouse);
        InputSystem.RemoveDevice(keyboard);
        Object.Destroy(root);
        Object.Destroy(sword.gameObject);
        Object.Destroy(left.gameObject);
        Object.Destroy(right.gameObject);
        Object.Destroy(entering.gameObject);
        yield return null;
    }

    private static Enemy EnemyAt(Vector3 position)
    {
        GameObject root = new GameObject("MeleeEnemy", typeof(SpriteRenderer), typeof(BoxCollider2D));
        root.transform.position = position;
        root.GetComponent<BoxCollider2D>().size = Vector2.one * 0.3f;
        Enemy enemy = root.AddComponent<Enemy>();
        enemy.enabled = false;
        enemy.Rb.gravityScale = 0f;
        return enemy;
    }

    private static IEnumerator Wait(float seconds)
    {
        float deadline = Time.time + seconds;
        while (Time.time < deadline) yield return null;
    }

    private static void InvokeUpdate(Player player) => typeof(Player).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(player, null);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}
