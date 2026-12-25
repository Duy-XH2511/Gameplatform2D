using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class WeaponRollVerification
{
    private static double started;
    static WeaponRollVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("WeaponRoll.Pending", false)) return;
            SessionState.SetBool("WeaponRoll.Pending", false);
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Pump;
            new GameObject("RollTests").AddComponent<CombatVerificationDriver>().Run(Verify(), (code, message) =>
            {
                EditorApplication.update -= Pump;
                File.AppendAllText("combat-verification-results.txt", message + "\n");
                EditorApplication.Exit(code);
            });
        };
    }

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        File.WriteAllText("combat-verification-results.txt", "");
        SessionState.SetBool("WeaponRoll.Pending", true);
        PlayerSettings.runInBackground = true;
        Application.runInBackground = true;
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    static void Pump()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup - started < 30d) return;
        File.AppendAllText("combat-verification-results.txt", "FAIL: Weapon roll verification timed out.\n");
        EditorApplication.Exit(1);
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText("combat-verification-results.txt", "PASS: " + message + "\n");
    }

    static IEnumerator Verify()
    {
        Type viewType = typeof(WeaponChest).Assembly.GetType("WeaponRollView");
        Check(viewType != null, "Opening a chest has a weapon roll view.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Combat/Prefabs/WeaponPickup.prefab").GetComponent<Weapon>();
        var data = ScriptableObject.CreateInstance<WeaponData>();
        Set(data, "weaponPrefab", prefab);
        Set(data, "displayName", "Test reward");
        var table = ScriptableObject.CreateInstance<WeaponLootTable>();
        var otherPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Weapons/BookGreen/Prefabs/BookGreen.prefab").GetComponent<Weapon>();
        var otherData = ScriptableObject.CreateInstance<WeaponData>();
        Set(otherData, "weaponPrefab", otherPrefab);
        Set(data, "icon", prefab.GetComponent<SpriteRenderer>().sprite);
        Set(otherData, "icon", otherPrefab.GetComponent<SpriteRenderer>().sprite);
        Set(table, "weapons", new[] { data, otherData });
        var player = (Player)typeof(WeaponChestVerification).GetMethod("CreatePlayer", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { Vector3.zero });
        var go = new GameObject("RollChest");
        go.SetActive(false);
        var chest = go.AddComponent<WeaponChest>();
        Set(chest, "lootTable", table);
        Set(chest, "openingDuration", 0f);
        Set(chest, "rollDuration", 1f);
        go.SetActive(true);
        Physics2D.SyncTransforms();
        int before = Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None).Length;
        Check(chest.TryOpen(player), "Chest begins rolling with the existing loot table.");
        Check(chest.State == WeaponChestState.Opening && !chest.TryOpen(player), "Rolling blocks duplicate openings.");
        Component view = go.GetComponentInChildren(viewType);
        Check(view != null && go.GetComponentInChildren<RectMask2D>() != null, "Roll strip clips icons horizontally.");
        var strip = (RectTransform)view.transform.Find("Viewport/Strip");
        var selected = (RectTransform)strip.Find("SelectedReward");
        Sprite selectedIcon = selected.Find("Icon").GetComponent<Image>().sprite;
        string selectedPrefabName = selectedIcon == data.Icon ? prefab.name : otherPrefab.name;
        float initialX = strip.anchoredPosition.x;
        yield return null;
        yield return null;
        Check(strip.anchoredPosition.x < initialX, "Icons move from right to left.");
        Check(Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None).Length == before, "Reward is not spawned before the roll finishes.");
        go.SetActive(false);
        yield return new WaitForSecondsRealtime(0.1f);
        Check(chest.State == WeaponChestState.Opening && !view.gameObject.activeInHierarchy,
            "Disabling the chest hides and pauses its pending roll.");
        go.SetActive(true);
        // The reward must stay fixed even if the table changes during the animation.
        Set(table, "weapons", Array.Empty<WeaponData>());
        float deadline = Time.realtimeSinceStartup + 3f;
        while (chest.State == WeaponChestState.Opening && Time.realtimeSinceStartup < deadline) yield return null;
        Check(chest.State == WeaponChestState.Opened, "Roll completes after the configured duration.");
        Check(Mathf.Abs(strip.anchoredPosition.x + selected.anchoredPosition.x) < 0.01f, "Selected reward stops exactly at the center marker.");
        Check(Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None).Length == before + 1 && !player.HasWeapon,
            "Roll grants exactly the originally chosen pickup without auto-equipping.");
        var spawned = Object.FindAnyObjectByType<Weapon>();
        Check(spawned.name == selectedPrefabName + "(Clone)", "Spawned weapon matches the selected icon, even after loot changes.");
        Check(selected.GetComponent<Outline>() != null, "Winning card is highlighted directly on the strip.");
        yield return new WaitForSecondsRealtime(1.4f);
        Check(view == null, "Winning highlight closes automatically without a result panel.");
        Object.Destroy(go);
        Object.Destroy(player.gameObject);
        Object.Destroy(data);
        Object.Destroy(otherData);
        Object.Destroy(table);
    }

    static void Set(object target, string name, object value) => target.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}
