using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

public static class FantasyMonsterAssetGenerator
{
    private const string Source = "Assets/Enemy/Monsters_Creatures_Fantasy/Monsters_Creatures_Fantasy";
    private const string Folder = "Assets/Enemy/Fantasy";

    [MenuItem("Tools/Enemy/Create Fantasy Monster Prefabs")]
    public static void CreateAssets()
    {
        foreach (string child in new[] { "Art", "Animations", "Prefabs" })
            Directory.CreateDirectory(Folder + "/" + child);
        AssetDatabase.Refresh();
        EnemyProjectile spore = CreateSpore();
        CreateMonster("Goblin", "Goblin", "Run", false, 4, 3.6f, 0.55f, 0.5f, 12f, 0.5f, 1.2f, null, false);
        CreateMonster("FlyingEye", "Flying eye", "Flight", true, 3, 2.8f, 0.45f, 0.45f, 12f, 0.5f, 1.5f, null, false);
        CreateMonster("Mushroom", "Mushroom", "Run", false, 5, 1.5f, 6f, 3f, 10f, 0.6f, 2.2f, spore, false);
        CreateMonster("Skeleton", "Skeleton", "Walk", false, 6, 1.8f, 0.7f, 0.6f, 10f, 0.5f, 1.7f, null, true);
        AssetDatabase.SaveAssets();
        Debug.Log("Created four fantasy monster prefabs in " + Folder + "/Prefabs. No scene was changed.");
    }

    private static void CreateMonster(string name, string sourceName, string walkSheet, bool flying,
        int health, float speed, float reach, float verticalReach, float attackFps, float windup,
        float cooldown, EnemyProjectile projectile, bool guard)
    {
        string prefabPath = Folder + "/Prefabs/" + name + ".prefab";
        // Regeneration must preserve any balancing or prefab edits made in the Inspector.
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return;
        string animationFolder = Folder + "/Animations/" + name;
        Directory.CreateDirectory(animationFolder);
        AssetDatabase.Refresh();
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(animationFolder + "/" + name + ".controller");
        AnimationClip idle = AddAnimation(controller, animationFolder, name, sourceName,
            flying ? "Flight" : "Idle", "Enemy_Idle", 8f, true, flying);
        AddAnimation(controller, animationFolder, name, sourceName, walkSheet, "Enemy_Walk", 10f, true, flying);
        AnimationClip attack = AddAnimation(controller, animationFolder, name, sourceName, "Attack", "Enemy_Attack", attackFps, false, flying);
        AddAnimation(controller, animationFolder, name, sourceName, "Take Hit", "Enemy_Hit", 20f, false, flying);
        AnimationClip death = AddAnimation(controller, animationFolder, name, sourceName, "Death", "Enemy_Death", 8f, false, flying);
        if (guard) AddAnimation(controller, animationFolder, name, sourceName, "Shield", "Enemy_Shield", 8f, false, false);

        GameObject root = new GameObject(name, typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(Rigidbody2D), typeof(Animator));
        try
        {
            root.tag = "Enemy";
            root.layer = LayerMask.NameToLayer("Enemy");
            SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
            renderer.sprite = (Sprite)AnimationUtility.GetObjectReferenceCurve(idle,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"))[0].value;
            renderer.sortingOrder = 25;
            SetMaterial(renderer);
            root.GetComponent<Animator>().runtimeAnimatorController = controller;
            BoxCollider2D collider = root.GetComponent<BoxCollider2D>();
            float bodyHeight = name == "Skeleton" ? 2f : 1.5f;
            collider.size = flying ? new Vector2(1.05f, 0.9f) : new Vector2(0.8f, bodyHeight);
            collider.offset = flying ? Vector2.zero : new Vector2(0f, bodyHeight / 2f);
            Rigidbody2D body = root.GetComponent<Rigidbody2D>();
            body.gravityScale = flying ? 0f : 2f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            Health hp = root.AddComponent<Health>();
            SerializedObject hpSettings = new SerializedObject(hp);
            hpSettings.FindProperty("maxHealth").intValue = health;
            hpSettings.ApplyModifiedPropertiesWithoutUndo();
            Enemy enemy = root.AddComponent<Enemy>();
            SerializedObject settings = new SerializedObject(enemy);
            settings.FindProperty("moveSpeed").floatValue = speed;
            settings.FindProperty("isFlying").boolValue = flying;
            settings.FindProperty("radialDetection").boolValue = true;
            settings.FindProperty("detectionRange").floatValue = 8f;
            settings.FindProperty("spriteRenderer").objectReferenceValue = renderer;
            settings.FindProperty("groundLayer").intValue = (1 << 6) | (1 << 7);
            settings.FindProperty("attackRange").floatValue = reach;
            settings.FindProperty("attackVerticalTolerance").floatValue = verticalReach;
            settings.FindProperty("attackWindup").floatValue = windup;
            settings.FindProperty("attackDuration").floatValue = attack.length;
            settings.FindProperty("attackCooldown").floatValue = cooldown;
            settings.FindProperty("attackDamage").intValue = 1;
            settings.FindProperty("projectilePrefab").objectReferenceValue = projectile;
            settings.FindProperty("canGuard").boolValue = guard;
            settings.FindProperty("deathDuration").floatValue = death.length;
            if (!flying)
            {
                settings.FindProperty("groundCheck").objectReferenceValue = AddCheck(root, "GroundCheck", new Vector2(0.52f, 0.05f));
                settings.FindProperty("wallCheck").objectReferenceValue = AddCheck(root, "WallCheck", new Vector2(0.4f, 0.5f));
                settings.FindProperty("groundCheckRadius").floatValue = 0.15f;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            EnemyHealthBar bar = root.AddComponent<EnemyHealthBar>();
            SerializedObject barSettings = new SerializedObject(bar);
            barSettings.FindProperty("worldOffset").vector2Value = new Vector2(0f, flying ? 1f : bodyHeight + 0.5f);
            barSettings.FindProperty("worldSize").vector2Value = new Vector2(1.2f, 0.12f);
            barSettings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Transform AddCheck(GameObject root, string name, Vector2 position)
    {
        Transform check = new GameObject(name).transform;
        check.SetParent(root.transform, false);
        check.localPosition = position;
        return check;
    }

    private static AnimationClip AddAnimation(AnimatorController controller, string folder, string monster,
        string sourceName, string sheet, string stateName, float fps, bool loop, bool flying)
    {
        string artFolder = Folder + "/Art/" + monster;
        Directory.CreateDirectory(artFolder);
        string art = artFolder + "/" + sheet + ".png";
        if (!File.Exists(art)) File.Copy(Source + "/" + sourceName + "/" + sheet + ".png", art);
        AssetDatabase.ImportAsset(art, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(art);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 24f;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(art);
        int count = texture.width / 150;
        // Full cells preserve the authored feet position across attacks, hit reactions and death.
#pragma warning disable CS0618
        importer.spritesheet = Enumerable.Range(0, count).Select(index => new SpriteMetaData
        {
            name = sheet.Replace(" ", "") + "_" + index,
            rect = new Rect(index * 150, 0, 150, 150),
            alignment = (int)SpriteAlignment.Custom,
            pivot = new Vector2(0.5f, flying ? 0.5f : 1f / 3f)
        }).ToArray();
#pragma warning restore CS0618
        importer.SaveAndReimport();
        Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(art).OfType<Sprite>()
            .OrderBy(sprite => int.Parse(sprite.name.Substring(sprite.name.LastIndexOf('_') + 1))).ToArray();
        if (sprites.Length != count) throw new InvalidOperationException("Cannot slice monster sheet: " + art);
        AnimationClip clip = new AnimationClip { name = stateName, frameRate = fps };
        ObjectReferenceKeyframe[] frames = new ObjectReferenceKeyframe[count + 1];
        for (int i = 0; i <= count; i++)
            frames[i] = new ObjectReferenceKeyframe { time = i / fps, value = sprites[Math.Min(i, count - 1)] };
        AnimationUtility.SetObjectReferenceCurve(clip,
            EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), frames);
        AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
        clipSettings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
        AssetDatabase.CreateAsset(clip, folder + "/" + stateName + ".anim");
        AnimatorState state = controller.layers[0].stateMachine.AddState(stateName);
        state.motion = clip;
        if (stateName == "Enemy_Idle") controller.layers[0].stateMachine.defaultState = state;
        return clip;
    }

    private static EnemyProjectile CreateSpore()
    {
        string path = Folder + "/Prefabs/MushroomSpore.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing.GetComponent<EnemyProjectile>();
        Texture2D texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f));
                texture.SetPixel(x, y, distance > 7f ? Color.clear : distance > 5f
                    ? new Color(0.2f, 0.35f, 0.08f) : new Color(0.65f, 0.9f, 0.25f));
            }
        texture.Apply();
        string art = Folder + "/Art/MushroomSpore.png";
        File.WriteAllBytes(art, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(art, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(art);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 48f;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        GameObject root = new GameObject("MushroomSpore");
        try
        {
            EnemyProjectile projectile = root.AddComponent<EnemyProjectile>();
            root.layer = LayerMask.NameToLayer("Ignore Raycast");
            root.GetComponent<CircleCollider2D>().radius = 0.13f;
            SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(art);
            renderer.sortingOrder = 26;
            SetMaterial(renderer);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { Object.DestroyImmediate(root); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<EnemyProjectile>();
    }

    private static void SetMaterial(SpriteRenderer renderer)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
        if (material != null) renderer.sharedMaterial = material;
    }
}
