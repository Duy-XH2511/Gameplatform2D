using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public static class MeleeWeaponAssetGenerator
{
    private const string Folder = "Assets/Weapons/Melee";
    private const string Sheet = Folder + "/Art/WeaponSheet.png";

    [MenuItem("Tools/Weapons/Create Sample Swords")]
    public static void CreateAssets()
    {
        foreach (string child in new[] { "Prefabs", "Data", "Animations" })
            Directory.CreateDirectory(Folder + "/" + child);
        AssetDatabase.Refresh();
        ImportSprites();
        CreateSword("FireSword", "Hoa Kiem", "FireBlade", new Color(1f, 0.42f, 0.1f),
            0.28f, 0.06f, 0.11f, 0.7f, 0.55f, 0.44f, 3f, WeaponRarity.Rare);
        CreateSword("FrostSword", "Bang Kiem", "FrostBlade", new Color(0.35f, 0.85f, 1f),
            0.24f, 0.045f, 0.09f, 0.65f, 0.5f, 0.38f, 2.5f, WeaponRarity.Rare);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Weapons/Add Sample Swords Near Player")]
    public static void AddNearPlayer()
    {
        if (Application.isPlaying) return;
        Player player = Object.FindAnyObjectByType<Player>();
        if (player == null) { Debug.LogWarning("Open a scene with a Player first."); return; }
        CreateAssets();
        foreach (TilemapCollider2D collider in Object.FindObjectsByType<TilemapCollider2D>(FindObjectsSortMode.None))
            collider.ProcessTilemapChanges();
        Physics2D.SyncTransforms();
        string[] names = { "FireSword", "FrostSword" };
        for (int i = 0; i < names.Length; i++)
        {
            string demoName = names[i] + "_Demo";
            if (GameObject.Find(demoName) != null) continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Prefabs/" + names[i] + ".prefab");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(instance, "Add sample sword");
            instance.name = demoName;
            Vector3 position = player.transform.position + new Vector3(1.3f + i * 1.5f, -0.1f, 0f);
            RaycastHit2D floor = Physics2D.Raycast(position + Vector3.up * 2f, Vector2.down, 6f, LayerMask.GetMask("Ground", "Wall"));
            if (floor.collider != null) position.y = floor.point.y + 0.25f;
            instance.transform.position = position;
        }
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
    }

    // Batch entry point used to prepare assets in an isolated copy of the open project.
    public static void BuildDemo()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/_Scenes/SampleScene.unity");
            AddNearPlayer();
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            File.WriteAllText("melee-assets-ready.txt", "Sample swords created.");
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }

    private static void ImportSprites()
    {
        AssetDatabase.ImportAsset(Sheet, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(Sheet);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 16f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
#pragma warning disable CS0618
        importer.spritesheet = new[]
        {
            new SpriteMetaData { name = "FireBlade", rect = new Rect(0f, 128f, 32f, 32f), alignment = (int)SpriteAlignment.Custom, pivot = new Vector2(0.82f, 0.18f) },
            new SpriteMetaData { name = "FrostBlade", rect = new Rect(32f, 128f, 32f, 32f), alignment = (int)SpriteAlignment.Custom, pivot = new Vector2(0.82f, 0.18f) }
        };
#pragma warning restore CS0618
        importer.SaveAndReimport();
    }

    private static WeaponData CreateSword(string name, string displayName, string spriteName, Color color,
        float duration, float windup, float active, float offset, float radius, float heavyDuration, float heavyCooldown, WeaponRarity rarity)
    {
        Sprite sprite = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(Sheet))
            if (asset is Sprite candidate && candidate.name == spriteName) sprite = candidate;
        if (sprite == null) throw new InvalidOperationException("Cannot find sword sprite: " + spriteName);
        string path = Folder + "/Prefabs/" + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            GameObject root = new GameObject(name);
            try
            {
                Weapon weapon = root.AddComponent<Weapon>();
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = 12;
                Material material = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
                if (material != null) renderer.sharedMaterial = material;
                BoxCollider2D pickup = root.GetComponent<BoxCollider2D>();
                pickup.isTrigger = true;
                pickup.size = sprite.bounds.size;
                pickup.offset = sprite.bounds.center;
                root.GetComponent<Animator>().runtimeAnimatorController = CreateController(name, duration, windup, active, heavyDuration);
                SerializedObject settings = new SerializedObject(weapon);
                settings.FindProperty("idleAnimationName").stringValue = "Sword_Idle";
                settings.FindProperty("castAnimationName").stringValue = "Sword_Slash";
                settings.FindProperty("heldLocalScale").vector3Value = Vector3.one;
                ConfigureSkill(settings.FindProperty("primarySkill"), "Quick Slash", "Sword_Slash", duration, duration, windup, active, 2, offset, radius, color);
                bool fireSword = name == "FireSword";
                ConfigureSkill(settings.FindProperty("secondarySkill"), "Heavy Slash", "Sword_Heavy", heavyCooldown, heavyDuration, 0.12f, 0.15f,
                    fireSword ? 4 : 3, offset + (fireSword ? 0.15f : 0.1f), radius + (fireSword ? 0.2f : 0.15f), color);
                settings.ApplyModifiedPropertiesWithoutUndo();
                root.transform.localScale = Vector3.one * 0.55f;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        string dataPath = Folder + "/Data/" + name + ".asset";
        WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<WeaponData>();
            SerializedObject settings = new SerializedObject(data);
            settings.FindProperty("weaponId").stringValue = name == "FireSword" ? "fire-sword" : "frost-sword";
            settings.FindProperty("displayName").stringValue = displayName;
            settings.FindProperty("rarity").enumValueIndex = (int)rarity;
            settings.FindProperty("icon").objectReferenceValue = sprite;
            settings.FindProperty("weaponPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Weapon>();
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(data, dataPath);
        }
        return data;
    }

    private static void ConfigureSkill(SerializedProperty settings, string name, string animation, float cooldown,
        float duration, float windup, float active, int damage, float offset, float radius, Color color)
    {
        settings.FindPropertyRelative("skillName").stringValue = name;
        settings.FindPropertyRelative("kind").enumValueIndex = (int)WeaponSkillKind.Melee;
        settings.FindPropertyRelative("animationName").stringValue = animation;
        settings.FindPropertyRelative("cooldown").floatValue = cooldown;
        settings.FindPropertyRelative("castDuration").floatValue = duration;
        settings.FindPropertyRelative("windup").floatValue = windup;
        settings.FindPropertyRelative("activeDuration").floatValue = active;
        settings.FindPropertyRelative("damage").intValue = damage;
        settings.FindPropertyRelative("forwardOffset").floatValue = offset;
        settings.FindPropertyRelative("radius").floatValue = radius;
        settings.FindPropertyRelative("effectColor").colorValue = color;
    }

    private static AnimatorController CreateController(string name, float duration, float windup, float active, float heavyDuration)
    {
        string folder = Folder + "/Animations/" + name;
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/" + name + ".controller");
        AddClip(controller, folder, "Sword_Idle", AnimationCurve.Constant(0f, 1f, -70f), true);
        AddClip(controller, folder, "Sword_Slash", Swing(duration, windup, active), false);
        AddClip(controller, folder, "Sword_Heavy", Swing(heavyDuration, 0.12f, 0.15f), false);
        return controller;
    }

    private static AnimationCurve Swing(float duration, float windup, float active) => new AnimationCurve(
        new Keyframe(0f, -70f), new Keyframe(windup * 0.4f, 0f), new Keyframe(windup, -90f),
        new Keyframe(windup + active, -200f), new Keyframe(duration, -70f));

    private static void AddClip(AnimatorController controller, string folder, string name, AnimationCurve curve, bool loop)
    {
        AnimationClip clip = new AnimationClip { name = name, frameRate = 60f };
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "localEulerAnglesRaw.z"), curve);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, folder + "/" + name + ".anim");
        AnimatorState state = controller.layers[0].stateMachine.AddState(name);
        state.motion = clip;
        if (loop) controller.layers[0].stateMachine.defaultState = state;
    }
}
