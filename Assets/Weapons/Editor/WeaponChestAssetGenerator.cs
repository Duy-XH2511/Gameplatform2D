using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WeaponChestAssetGenerator
{
    private const string Folder = "Assets/Weapons/Chest";

    [MenuItem("Tools/Weapons/Create Chest Assets")]
    public static void CreateAssets()
    {
        CombatAssetGenerator.CreateAssets();
        Directory.CreateDirectory(Folder + "/Data");
        AssetDatabase.Refresh();
        var data = new List<WeaponData>();
        AddWeapon(data, "Firebook", "fire-book", WeaponRarity.Common, "Assets/Weapons/firebook/Prefabs/Firebook.prefab");
        AddWeapon(data, "StoneBook", "stone-book", WeaponRarity.Common, "Assets/Weapons/StoneBook/Prefabs/StoneBook.prefab");
        AddWeapon(data, "LightningBook", "lightning-book", WeaponRarity.Common, "Assets/Weapons/LightningBook/Prefabs/LightningBook.prefab");

        string tablePath = Folder + "/DefaultWeaponLootTable.asset";
        WeaponLootTable table = AssetDatabase.LoadAssetAtPath<WeaponLootTable>(tablePath);
        if (table == null)
        {
            table = ScriptableObject.CreateInstance<WeaponLootTable>();
            var settings = new SerializedObject(table);
            SerializedProperty entries = settings.FindProperty("weapons");
            entries.arraySize = data.Count;
            for (int i = 0; i < data.Count; i++) entries.GetArrayElementAtIndex(i).objectReferenceValue = data[i];
            settings.FindProperty("commonWeight").floatValue = 100f;
            foreach (string weight in new[] { "rareWeight", "epicWeight", "legendaryWeight" })
                settings.FindProperty(weight).floatValue = 0f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(table, tablePath);
        }

        Sprite closed = CreateSprite(false);
        Sprite opened = CreateSprite(true);
        AnimatorController controller = CreateController(closed, opened);
        string prefabPath = Folder + "/WeaponChest.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
        {
            GameObject go = new GameObject("WeaponChest");
            go.SetActive(false);
            WeaponChest chest = go.AddComponent<WeaponChest>();
            SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = closed;
            renderer.sortingOrder = 5;
            BoxCollider2D trigger = go.GetComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(2.2f, 1.8f);
            go.AddComponent<Animator>().runtimeAnimatorController = controller;
            Transform spawn = new GameObject("RewardSpawn").transform;
            spawn.SetParent(go.transform, false);
            spawn.localPosition = new Vector3(-0.65f, 0.35f, 0f);
            var settings = new SerializedObject(chest);
            settings.FindProperty("lootTable").objectReferenceValue = table;
            settings.FindProperty("rewardSpawnPoint").objectReferenceValue = spawn;
            settings.FindProperty("closedSprite").objectReferenceValue = closed;
            settings.FindProperty("openedSprite").objectReferenceValue = opened;
            settings.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Chest assets ready: " + Folder);
    }

    [MenuItem("Tools/Weapons/Add Chest Near Player")]
    public static void AddChestNearPlayer()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Add a chest in Edit Mode so it is saved with the scene.");
            return;
        }
        Player player = Object.FindAnyObjectByType<Player>();
        if (player == null) { Debug.LogWarning("The open scene needs a Player first."); return; }
        CreateAssets();
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/WeaponChest.prefab"), player.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(go, "Add weapon chest");
        go.transform.position = player.transform.position + new Vector3(2f, -0.15f, 0f);
        if (player.GetComponent<RestartOnDeath>() == null) Undo.AddComponent<RestartOnDeath>(player.gameObject);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Selection.activeGameObject = go;
    }

    private static void AddWeapon(List<WeaponData> entries, string name, string id, WeaponRarity rarity, string prefabPath)
    {
        string path = Folder + "/Data/" + name + ".asset";
        WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
        if (data == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null || prefab.GetComponent<Weapon>() == null)
            {
                Debug.LogWarning("Cannot create sample weapon data: " + prefabPath);
                return;
            }
            data = ScriptableObject.CreateInstance<WeaponData>();
            var settings = new SerializedObject(data);
            settings.FindProperty("weaponId").stringValue = id;
            settings.FindProperty("displayName").stringValue = name;
            settings.FindProperty("rarity").enumValueIndex = (int)rarity;
            settings.FindProperty("weaponPrefab").objectReferenceValue = prefab.GetComponent<Weapon>();
            settings.FindProperty("icon").objectReferenceValue = prefab.GetComponent<SpriteRenderer>()?.sprite;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(data, path);
        }
        entries.Add(data);
    }

    private static AnimatorController CreateController(Sprite closed, Sprite opened)
    {
        AnimationClip idle = CreateClip("Chest_Closed", new[] { new ObjectReferenceKeyframe { time = 0f, value = closed } });
        AnimationClip open = CreateClip("Chest_Open", new[] {
            new ObjectReferenceKeyframe { time = 0f, value = closed },
            new ObjectReferenceKeyframe { time = 0.2f, value = opened },
            new ObjectReferenceKeyframe { time = 0.45f, value = opened } });
        string path = Folder + "/Chest.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller != null) return controller;
        controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine states = controller.layers[0].stateMachine;
        AnimatorState closedState = states.AddState("Chest_Closed");
        closedState.motion = idle;
        states.AddState("Chest_Open").motion = open;
        states.defaultState = closedState;
        return controller;
    }

    private static AnimationClip CreateClip(string name, ObjectReferenceKeyframe[] frames)
    {
        string path = Folder + "/" + name + ".anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip != null) return clip;
        clip = new AnimationClip { name = name, frameRate = 20f };
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), frames);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static Sprite CreateSprite(bool open)
    {
        string path = Folder + (open ? "/ChestOpen.png" : "/ChestClosed.png");
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;
        if (!File.Exists(path))
        {
            var texture = new Texture2D(32, 24, TextureFormat.RGBA32, false);
            var pixels = new Color32[32 * 24];
            Color32 outline = new Color32(48, 28, 28, 255);
            Color32 wood = new Color32(145, 75, 36, 255);
            Color32 gold = new Color32(245, 186, 61, 255);
            for (int y = 2; y <= 21; y++)
            for (int x = 2; x <= 29; x++)
            {
                bool body = y <= 13;
                bool lid = open ? y >= 17 : y >= 14 && y <= 19;
                if (!body && !lid) continue;
                bool edge = x == 2 || x == 29 || y == 2 || y == 13 || y == (open ? 17 : 14) || y == (open ? 21 : 19);
                Color32 color = edge ? outline : wood;
                if (!edge && (x == 7 || x == 8 || x == 23 || x == 24 || y == 4)) color = gold;
                if (x >= 14 && x <= 17 && y >= 10 && y <= 14) color = gold;
                pixels[y * 32 + x] = color;
            }
            texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spritePixelsPerUnit = 32f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
