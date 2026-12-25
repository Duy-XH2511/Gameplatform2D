using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public static class WeaponChestVerification
{
    private const string ReloadScene = "Assets/RestartChestVerification.unity";

    public static void VerifySampleScene(Action<bool, string> check)
    {
        EditorSceneManager.OpenScene("Assets/_Scenes/SampleScene.unity", OpenSceneMode.Single);
        Player player = Object.FindAnyObjectByType<Player>();
        check(player != null && player.GetComponent<RestartOnDeath>() != null, "SampleScene Player has the death/retry component.");
        Rect area = new SerializedObject(player.GetComponent<RestartOnDeath>()).FindProperty("playableArea").rectValue;
        check(area.Contains(player.transform.position), "The player starts inside the playable area.");
        var chests = Object.FindObjectsByType<WeaponChest>(FindObjectsSortMode.None);
        check(chests.Length > 0, "SampleScene contains weapon chests.");
        var defaults = AssetDatabase.LoadAssetAtPath<WeaponLootTable>("Assets/Weapons/Chest/DefaultWeaponLootTable.asset");
        var books = new HashSet<string>();
        for (int i = 0; i < 3; i++)
            if (defaults.TryRoll(0.5f, (i + 0.5f) / 3f, out var reward))
                books.Add(reward.WeaponId);
        check(books.SetEquals(new[] { "fire-book", "stone-book", "lightning-book" }),
            "The default forest chest can roll all three spell books.");
        foreach (TilemapCollider2D collider in Object.FindObjectsByType<TilemapCollider2D>(FindObjectsSortMode.None))
            collider.ProcessTilemapChanges();
        Physics2D.SyncTransforms();
        foreach (var chest in chests)
        {
            check(PrefabUtility.IsPartOfPrefabInstance(chest), chest.name + " is a linked prefab instance.");
            var table = (WeaponLootTable)Get(chest, "lootTable");
            var spawn = (Transform)Get(chest, "rewardSpawnPoint");
            check(table != null && table.TryRoll(0f, 0f, out _), chest.name + " can roll a usable reward.");
            check(spawn != null && area.Contains(chest.transform.position) && area.Contains(spawn.position),
                chest.name + " and its reward are inside the playable area.");
            RaycastHit2D floor = Physics2D.Raycast(spawn.position, Vector2.down, 2f, LayerMask.GetMask("Ground", "Wall"));
            check(floor.collider != null, chest.name + " spawns its reward over nearby terrain.");
        }
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    public static void PrepareReloadScene()
    {
        Type chestType = typeof(WeaponData).Assembly.GetType("WeaponChest");
        Type restartType = typeof(Player).Assembly.GetType("RestartOnDeath");
        if (chestType == null || restartType == null) return;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Weapon prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Combat/Prefabs/WeaponPickup.prefab").GetComponent<Weapon>();
        WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/RestartWeapon.asset");
        if (data == null)
        {
            data = Data("restart-weapon", WeaponRarity.Common, prefab);
            AssetDatabase.CreateAsset(data, "Assets/RestartWeapon.asset");
        }
        Type tableType = typeof(WeaponData).Assembly.GetType("WeaponLootTable");
        ScriptableObject table = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/RestartLoot.asset");
        if (table == null)
        {
            table = ScriptableObject.CreateInstance(tableType);
            AssetDatabase.CreateAsset(table, "Assets/RestartLoot.asset");
        }
        Set(table, "weapons", new[] { data });
        EditorUtility.SetDirty(table);
        Player player = CreatePlayer(Vector3.zero);
        Component restart = player.gameObject.AddComponent(restartType);
        GameObject gameOverCanvas = new GameObject("GameOverCanvas");
        gameOverCanvas.SetActive(false);
        Set(restart, "gameOverCanvas", gameOverCanvas);
        CreateChest(chestType, table, Vector3.zero, 0f);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene, ReloadScene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ReloadScene, true) };
    }

    public static void VerifyLoot(Action<bool, string> check)
    {
        Type tableType = typeof(WeaponData).Assembly.GetType("WeaponLootTable");
        check(tableType != null, "WeaponLootTable exists: weighted chest rewards are implemented.");
        ScriptableObject table = ScriptableObject.CreateInstance(tableType);
        Weapon prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Combat/Prefabs/WeaponPickup.prefab").GetComponent<Weapon>();
        WeaponData common = Data("common", WeaponRarity.Common, prefab);
        WeaponData[] rare = new WeaponData[5];
        for (int i = 0; i < rare.Length; i++) rare[i] = Data("rare-" + i, WeaponRarity.Rare, prefab);
        WeaponData epic = Data("epic", WeaponRarity.Epic, prefab);
        WeaponData legendary = Data("legendary", WeaponRarity.Legendary, prefab);
        Set(table, "weapons", new[] { common, rare[0], rare[1], rare[2], rare[3], rare[4], epic, legendary });
        check(Math.Abs(Probability(table, WeaponRarity.Rare) - 0.25d) < 0.000001d, "Rare retains 25 percent regardless of weapon count.");
        check(Roll(table, 0f, 0f) == common && Roll(table, 1f, 1f) == legendary, "Random endpoints select first and last eligible groups.");
        check(Roll(table, 0.6f, 0f) == rare[0] && Roll(table, 0.85f, 0f) == epic && Roll(table, 0.97f, 0f) == legendary,
            "Rarity interval boundaries select the next group.");
        for (int i = 0; i < 5; i++)
            check(Roll(table, 0.7f, (i + 0.5f) / 5f) == rare[i], "Each Rare weapon has an equal one-fifth share: " + i);
        Set(table, "weapons", new[] { common, rare[0], rare[0], rare[1], epic, legendary });
        check(Roll(table, 0.7f, 0.6f) == rare[1], "Duplicate weapon references cannot increase their drop chance.");
        Set(table, "legendaryWeight", 0f);
        check(Math.Abs(Probability(table, WeaponRarity.Rare) - 25d / 97d) < 0.000001d && Roll(table, 1f, 0f) == epic,
            "Zero weight excludes the rarity and renormalizes remaining groups.");
        Set(table, "legendaryWeight", 3f);
        Set(table, "weapons", new[] { common, rare[0] });
        check(Math.Abs(Probability(table, WeaponRarity.Rare) - 25d / 85d) < 0.000001d, "Empty rarity groups are excluded before normalization.");
        WeaponData missingPrefab = Data("missing", WeaponRarity.Common, null);
        Weapon invalidPrefab = Object.Instantiate(prefab);
        Set(invalidPrefab, "spellPrefab", null);
        WeaponData missingSpell = Data("missing-spell", WeaponRarity.Common, invalidPrefab);
        Set(table, "weapons", new[] { missingPrefab, missingSpell, null, rare[0] });
        check(Probability(table, WeaponRarity.Rare) == 1d && Roll(table, 0f, 0f) == rare[0], "Missing prefab, spell and data cannot consume reward probability.");
        Weapon disabledSpellWeapon = Object.Instantiate(prefab, Vector3.one * 1000f, Quaternion.identity);
        SpellProjectile disabledSpell = Object.Instantiate(prefab.SpellPrefab, Vector3.one * 1000f, Quaternion.identity);
        Set(disabledSpellWeapon, "spellPrefab", disabledSpell);
        WeaponData disabledSpellData = Data("disabled-spell", WeaponRarity.Common, disabledSpellWeapon);
        Set(table, "weapons", new[] { disabledSpellData, rare[0] });
        disabledSpell.enabled = false;
        check(Probability(table, WeaponRarity.Rare) == 1d && Roll(table, 0f, 0f) == rare[0],
            "Disabled spell components are excluded and valid reward probabilities are renormalized.");
        disabledSpell.enabled = true; disabledSpell.gameObject.SetActive(false);
        check(Probability(table, WeaponRarity.Rare) == 1d && Roll(table, 0f, 0f) == rare[0],
            "Inactive spell objects cannot enter the reward pool.");
        var disabledWarnings = (List<string>)tableType.GetMethod("GetWarnings").Invoke(table, null);
        check(disabledWarnings.Exists(message => message.Contains("disabled-spell") && message.Contains("spell")),
            "Inspector diagnostics identify a reward with an unusable spell.");
        disabledSpell.enabled = true; disabledSpell.gameObject.SetActive(true);
        disabledSpellWeapon.GetComponent<Collider2D>().enabled = false;
        check(Probability(table, WeaponRarity.Rare) == 1d && Roll(table, 0f, 0f) == rare[0],
            "Weapons with disabled pickup colliders are excluded instead of dropping unreachable rewards.");
        disabledSpellWeapon.GetComponent<Collider2D>().enabled = true;
        disabledSpell.enabled = false;
        Set(table, "rareWeight", float.NaN);
        check(Roll(table, 0f, 0f) == null, "NaN weights fail safely when no valid group remains.");
        Set(table, "rareWeight", float.PositiveInfinity);
        check(Roll(table, 0f, 0f) == null, "Infinite weights are rejected.");
        Set(table, "rareWeight", -1f);
        check(Roll(table, 0f, 0f) == null, "Negative weights are rejected.");
        Set(table, "weapons", new[] { common, rare[0] });
        Set(table, "commonWeight", float.MaxValue);
        Set(table, "rareWeight", float.MaxValue);
        check(Probability(table, WeaponRarity.Rare) == 0.5d && Roll(table, 0.75f, 0f) == rare[0], "Large finite weights cannot overflow the probability total.");
        check(Roll(table, float.NaN, 0f) == null && Roll(table, -0.1f, 0f) == null && Roll(table, 0f, 1.1f) == null,
            "Malformed random samples cannot produce a reward.");
        Set(rare[0], "weaponId", "common");
        var warnings = (System.Collections.Generic.List<string>)tableType.GetMethod("GetWarnings").Invoke(table, null);
        check(warnings.Exists(message => message.Contains("ID")), "Inspector diagnostics identify duplicate weapon IDs.");
        Object.Destroy(invalidPrefab.gameObject);
        foreach (WeaponData data in rare) Object.Destroy(data);
        Object.Destroy(common); Object.Destroy(epic); Object.Destroy(legendary);
        Object.Destroy(missingPrefab); Object.Destroy(missingSpell); Object.Destroy(table);
        Object.Destroy(disabledSpellWeapon.gameObject); Object.Destroy(disabledSpell.gameObject); Object.Destroy(disabledSpellData);
    }

    public static IEnumerator VerifyChest(Action<bool, string> check)
    {
        Type chestType = typeof(WeaponData).Assembly.GetType("WeaponChest");
        check(chestType != null, "WeaponChest exists: the interactable chest is implemented.");
        Type restartType = typeof(Player).Assembly.GetType("RestartOnDeath");
        check(restartType != null, "RestartOnDeath exists: retrying a level restores chests.");
        ScriptableObject table = ScriptableObject.CreateInstance(typeof(WeaponData).Assembly.GetType("WeaponLootTable"));
        Weapon prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Combat/Prefabs/WeaponPickup.prefab").GetComponent<Weapon>();
        WeaponData data = Data("chest-reward", WeaponRarity.Common, prefab);
        Set(table, "weapons", new[] { data });
        Player player = CreatePlayer(new Vector3(200f, 200f, 0f));
        Component chest = CreateChest(chestType, table, player.transform.position, 0f);
        Component fartherChest = CreateChest(chestType, table, player.transform.position + Vector3.right * 0.4f, 0f);
        Physics2D.SyncTransforms();
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        InputAction pick = new InputAction("ChestInteraction", InputActionType.Button, "<Keyboard>/f");
        pick.performed += player.OnPickWeapon;
        pick.Enable();
        var before = new HashSet<Weapon>(Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None));
        Press(keyboard);
        check(State(chest) == "Opened" && State(fartherChest) == "Closed", "One input opens only the nearest closed chest.");
        check(!player.HasWeapon, "Opening with the pickup input never auto-equips its reward.");
        Weapon reward = null;
        int newWeapons = 0;
        foreach (Weapon weapon in Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None))
            if (!before.Contains(weapon)) { reward = weapon; newWeapons++; }
        check(newWeapons == 1 && reward != null && reward.Owner == null, "A chest spawns exactly one unowned weapon.");
        InputSystem.Update();
        check(State(fartherChest) == "Closed", "Holding the interaction key does not open another chest.");
        fartherChest.gameObject.SetActive(false);
        Physics2D.SyncTransforms();
        Press(keyboard);
        check(player.EquippedWeapon == reward, "A second press picks up the chest reward through the existing equip flow.");
        chest.gameObject.SetActive(false); chest.gameObject.SetActive(true);
        check(!Open(chest, player) && State(chest) == "Opened", "Re-enabling an opened chest cannot reroll or duplicate its reward.");

        Component delayed = CreateChest(chestType, table, player.transform.position, 0.03f);
        Physics2D.SyncTransforms();
        check(Open(delayed, player) && !Open(delayed, player), "Opening state immediately blocks repeated open attempts.");
        int countBeforeDelay = Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None).Length;
        delayed.gameObject.SetActive(false);
        float until = Time.realtimeSinceStartup + 0.06f;
        while (Time.realtimeSinceStartup < until) yield return null;
        check(State(delayed) == "Opening", "Disabling an opening chest preserves its pending reward.");
        Set(table, "weapons", Array.Empty<WeaponData>());
        delayed.gameObject.SetActive(true);
        until = Time.realtimeSinceStartup + 1f;
        while (State(delayed) != "Opened" && Time.realtimeSinceStartup < until) yield return null;
        check(State(delayed) == "Opened" && Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None).Length == countBeforeDelay + 1,
            "Re-enabling completes the originally selected reward once, even if the loot table changed.");

        Component empty = CreateChest(chestType, table, player.transform.position, 0f);
        Physics2D.SyncTransforms();
        check(!Open(empty, player) && State(empty) == "Closed", "An empty table leaves the chest closed.");
        Weapon changingTemplate = Object.Instantiate(prefab, Vector3.one * 1000f, Quaternion.identity);
        SpellProjectile changingSpell = Object.Instantiate(prefab.SpellPrefab, Vector3.one * 1000f, Quaternion.identity);
        Set(changingTemplate, "spellPrefab", changingSpell);
        WeaponData changingData = Data("changing-weapon", WeaponRarity.Common, changingTemplate);
        Set(table, "weapons", new[] { changingData });
        Component failingChest = CreateChest(chestType, table, player.transform.position, 0.03f);
        Physics2D.SyncTransforms();
        check(Open(failingChest, player), "A valid reward is selected before its configuration changes.");
        changingSpell.enabled = false;
        int countBeforeFailure = Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None).Length;
        until = Time.realtimeSinceStartup + 1f;
        while (State(failingChest) == "Opening" && Time.realtimeSinceStartup < until) yield return null;
        yield return null;
        check(State(failingChest) == "Closed" && Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None).Length == countBeforeFailure,
            "A reward invalidated while opening leaves the chest closed without a surviving pickup.");
        Object.Destroy(changingTemplate.gameObject); Object.Destroy(changingSpell.gameObject); Object.Destroy(changingData);
        Set(table, "weapons", new[] { data });
        player.Health.TakeDamage(999);
        check(!Open(empty, player) && State(empty) == "Closed", "A dead player cannot open a chest.");
        pick.Dispose(); InputSystem.RemoveDevice(keyboard);

        Object.DontDestroyOnLoad(Object.FindAnyObjectByType<CombatVerificationDriver>().gameObject);
        AsyncOperation load = SceneManager.LoadSceneAsync(ReloadScene);
        while (!load.isDone) yield return null;
        Player retryPlayer = Object.FindAnyObjectByType<Player>();
        Component retryChest = (Component)Object.FindAnyObjectByType(chestType);
        check(retryPlayer != null && State(retryChest) == "Closed", "A fresh level starts with a closed chest.");
        Physics2D.SyncTransforms();
        check(Open(retryChest, retryPlayer), "A chest can open in the saved retry level.");
        Weapon oldReward = Object.FindAnyObjectByType<Weapon>();
        check(retryPlayer.TryPickWeapon(), "A reward can be equipped before death and retry.");
        Component pending = CreateChest(chestType, (ScriptableObject)Get(retryChest, "lootTable"), Vector3.zero, 10f);
        Physics2D.SyncTransforms();
        check(Open(pending, retryPlayer), "A second chest can be opening at the moment of death.");
        int oldHandle = retryPlayer.gameObject.scene.handle;
        retryPlayer.Health.TakeDamage(999);
        yield return new WaitForSecondsRealtime(0.1f);
        check(SceneManager.GetActiveScene().handle == oldHandle && retryPlayer.Health.IsDead,
            "Death waits for Playagain before resetting chests and rewards.");
        retryPlayer.GetComponent<RestartOnDeath>().PlayAgain();
        until = Time.realtimeSinceStartup + 5f;
        while (SceneManager.GetActiveScene().handle == oldHandle && Time.realtimeSinceStartup < until) yield return null;
        yield return null;
        Component newChest = (Component)Object.FindAnyObjectByType(chestType);
        Player newPlayer = Object.FindAnyObjectByType<Player>();
        check(SceneManager.GetActiveScene().handle != oldHandle && newPlayer != null && !newPlayer.Health.IsDead,
            "Playagain restarts the current scene with a living player.");
        check(retryChest == null && pending == null && oldReward == null && Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None).Length == 0,
            "Retry removes opened chests, pending openings and equipped rewards from the old run.");
        check(newChest != null && State(newChest) == "Closed", "Retry recreates the chest closed rather than persisting its opened state.");
        Physics2D.SyncTransforms();
        check(Open(newChest, newPlayer) && Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None).Length == 1,
            "The restored chest can roll and spawn a new reward.");
        Object.Destroy(data); Object.Destroy(table);
        VerifyAssets(check);
    }

    private static void VerifyAssets(Action<bool, string> check)
    {
        Type generator = typeof(WeaponChestVerification).Assembly.GetType("WeaponChestAssetGenerator");
        check(generator != null, "Chest asset generator exists for a usable prefab and starter loot table.");
        generator.GetMethod("CreateAssets").Invoke(null, null);
        const string folder = "Assets/Weapons/Chest/";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "WeaponChest.prefab");
        check(prefab != null && prefab.GetComponent<BoxCollider2D>().isTrigger && prefab.GetComponent<SpriteRenderer>().sprite != null,
            "Generated chest prefab has visible art and an interaction trigger.");
        Animator animator = prefab.GetComponent<Animator>();
        check(animator != null && animator.runtimeAnimatorController != null,
            "Generated chest prefab provides its opening animation controller.");
        ScriptableObject table = AssetDatabase.LoadAssetAtPath<ScriptableObject>(folder + "DefaultWeaponLootTable.asset");
        check(table != null && Roll(table, 0f, 0f) != null, "Starter table can produce an equipped-ready weapon.");
        Set(table, "rareWeight", 42f); EditorUtility.SetDirty(table);
        WeaponData book = AssetDatabase.LoadAssetAtPath<WeaponData>(folder + "Data/BookGreen.asset");
        check(book != null, "Existing book weapon receives editable WeaponData.");
        Set(book, "rarity", WeaponRarity.Legendary); EditorUtility.SetDirty(book);
        AssetDatabase.SaveAssets();
        generator.GetMethod("CreateAssets").Invoke(null, null);
        check((float)Get(table, "rareWeight") == 42f && book.Rarity == WeaponRarity.Legendary,
            "Recreating assets preserves user-edited weights and weapon rarity.");
        Set(table, "rareWeight", 25f); Set(book, "rarity", WeaponRarity.Rare);
        EditorUtility.SetDirty(table); EditorUtility.SetDirty(book); AssetDatabase.SaveAssets();
        GameObject instance = Object.Instantiate(prefab, new Vector3(500f, 500f, 0f), Quaternion.identity);
        Component chest = instance.GetComponent(typeof(WeaponData).Assembly.GetType("WeaponChest"));
        Player player = CreatePlayer(instance.transform.position);
        Set(chest, "openingDuration", 0f);
        Set(chest, "rollDuration", 0f);
        Physics2D.SyncTransforms();
        check(Open(chest, player), "The generated chest prefab can open through its configured table.");
        Animator instanceAnimator = instance.GetComponent<Animator>();
        instanceAnimator.Update(0f); instanceAnimator.Update(0.5f);
        instance.SetActive(false); instance.SetActive(true);
        instanceAnimator.Update(0f);
        check(instance.GetComponent<SpriteRenderer>().sprite == (Sprite)Get(chest, "openedSprite"),
            "Re-enabling a generated opened chest keeps its opened appearance.");
        Object.Destroy(instance); Object.Destroy(player.gameObject);
    }

    private static Player CreatePlayer(Vector3 position)
    {
        GameObject go = new GameObject("ChestPlayer", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(Animator));
        go.SetActive(false);
        go.transform.position = position;
        go.GetComponent<Rigidbody2D>().gravityScale = 0f;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/TestPlayer.controller");
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath("Assets/TestPlayer.controller");
            controller.layers[0].stateMachine.AddState("Player_Idle");
            controller.layers[0].stateMachine.AddState("Player_Walk");
            controller.layers[0].stateMachine.AddState("Player_Jump");
            controller.layers[0].stateMachine.AddState("Player_Dash");
        }
        go.GetComponent<Animator>().runtimeAnimatorController = controller;
        Player player = go.AddComponent<Player>();
        Transform ground = new GameObject("GroundCheck").transform;
        ground.SetParent(go.transform, false);
        Set(player, "groundCheck", ground);
        player.enabled = false;
        go.SetActive(true);
        if (Application.isPlaying) player.StateMachine.Initialize(new PlayerState(player, player.StateMachine));
        return player;
    }

    private static Component CreateChest(Type type, ScriptableObject table, Vector3 position, float duration)
    {
        GameObject go = new GameObject("TestChest");
        go.SetActive(false); go.transform.position = position;
        Component chest = go.AddComponent(type);
        go.GetComponent<BoxCollider2D>().size = Vector2.one * 2f;
        Set(chest, "lootTable", table); Set(chest, "openingDuration", duration);
        Set(chest, "rollDuration", 0f);
        Transform spawn = new GameObject("RewardSpawn").transform;
        spawn.SetParent(go.transform, false);
        Set(chest, "rewardSpawnPoint", spawn);
        go.SetActive(true);
        return chest;
    }

    private static void Press(Keyboard keyboard)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F)); InputSystem.Update();
    }

    private static string State(Component chest) => chest.GetType().GetProperty("State").GetValue(chest).ToString();
    private static bool Open(Component chest, Player player) => (bool)chest.GetType().GetMethod("TryOpen").Invoke(chest, new object[] { player });
    private static object Get(object target, string field) => target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);

    private static double Probability(ScriptableObject table, WeaponRarity rarity) =>
        (double)table.GetType().GetMethod("GetProbability").Invoke(table, new object[] { rarity });

    private static WeaponData Roll(ScriptableObject table, float rarity, float weapon)
    {
        object[] args = { rarity, weapon, null };
        MethodInfo roll = table.GetType().GetMethod("TryRoll", new[] { typeof(float), typeof(float), typeof(WeaponData).MakeByRefType() });
        bool success = (bool)roll.Invoke(table, args);
        if (!success && args[2] != null) throw new Exception("Failed roll must clear its reward.");
        return success ? (WeaponData)args[2] : null;
    }

    private static WeaponData Data(string id, WeaponRarity rarity, Weapon prefab)
    {
        WeaponData data = ScriptableObject.CreateInstance<WeaponData>();
        data.name = id;
        Set(data, "weaponId", id); Set(data, "rarity", rarity); Set(data, "weaponPrefab", prefab);
        return data;
    }

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
}
