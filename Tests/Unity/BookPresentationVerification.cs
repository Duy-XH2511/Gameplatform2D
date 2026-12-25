using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class BookPresentationVerification
{
    private const string Pending = "BookPresentation.Pending";
    private static readonly string[] Books = { "Firebook", "StoneBook", "LightningBook" };
    private static readonly string[] Paths = {
        "Assets/Weapons/firebook/Prefabs/Firebook.prefab",
        "Assets/Weapons/StoneBook/Prefabs/StoneBook.prefab",
        "Assets/Weapons/LightningBook/Prefabs/LightningBook.prefab",
        "Assets/_Scenes/SampleScene_Scaled_Assets/Firebook.prefab",
        "Assets/_Scenes/SampleScene_Scaled_Assets/StoneBook.prefab",
        "Assets/_Scenes/SampleScene_Scaled_Assets/LightningBook.prefab"
    };
    private static double started;

    static BookPresentationVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            Time.captureDeltaTime = 1f / 60f;
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Pump;
            new GameObject("BookPresentationTests").AddComponent<CombatVerificationDriver>().Run(Verify(),
                (code, message) => { File.AppendAllText("combat-verification-results.txt", message + "\n"); EditorApplication.Exit(code); });
        };
    }

    public static void Run() => Start(true, false);
    public static void RunVisual() => Start(true, true);
    public static void PreviewBefore() => Start(false, true);

    public static void VerifyAuthoring()
    {
        File.WriteAllText("combat-verification-results.txt", "");
        try
        {
            VerifyLoot();
            MeleeWeaponAssetGenerator.CreateAssets();
            VerifyLoot();
            Check(true, "Creating sample swords preserves the book-only chest pools.");
            File.AppendAllText("combat-verification-results.txt", "PASS: all Unity combat integration checks.\n");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.AppendAllText("combat-verification-results.txt", "FAIL: " + error + "\n");
            EditorApplication.Exit(1);
        }
    }

    private static void Start(bool verify, bool preview)
    {
        File.WriteAllText("combat-verification-results.txt", "");
        SessionState.SetBool(Pending + ".Verify", verify);
        SessionState.SetBool(Pending + ".Preview", preview);
        try
        {
            foreach (string path in Paths)
            {
                var book = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Weapon>();
                var renderer = book.GetComponent<SpriteRenderer>();
                Report(book.name + " pickup: sprite=" + renderer.sprite.bounds.size + " scale=" + book.transform.localScale);
                for (int slot = 0; slot < 2; slot++)
                {
                    var skill = book.GetSkill(slot);
                    var art = skill.EffectPrefab.GetComponent<SpriteRenderer>();
                    Report(book.name + " skill " + slot + ": " + AssetDatabase.GetAssetPath(skill.EffectPrefab) +
                        " sprite=" + art.sprite.bounds.size + " scale=" + art.transform.localScale + " multiplier=" + skill.EffectPrefabScale);
                }
            }
            if (verify) VerifyLoot();
            EditorSceneManager.OpenScene("Assets/_Scenes/New map.unity");
            foreach (var enemy in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None)) Object.DestroyImmediate(enemy.gameObject);
            var target = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Enemy/Fantasy/Prefabs/Goblin.prefab"));
            target.name = "Presentation Target";
            target.transform.position = new Vector3(8f, 1.04f, 0f);
            target.GetComponent<Enemy>().enabled = false;
            target.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            target.GetComponent<Rigidbody2D>().gravityScale = 0f;
            var health = new SerializedObject(target.GetComponent<Health>());
            health.FindProperty("maxHealth").intValue = 100;
            health.ApplyModifiedPropertiesWithoutUndo();
            SessionState.SetBool(Pending, true);
            PlayerSettings.runInBackground = true;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }
        catch (Exception error)
        {
            File.AppendAllText("combat-verification-results.txt", "FAIL: " + error + "\n");
            EditorApplication.Exit(1);
        }
    }

    private static void VerifyLoot()
    {
        foreach (string path in AssetDatabase.FindAssets("t:WeaponLootTable", new[] { "Assets/Weapons", "Assets/_Scenes" })
            .Select(AssetDatabase.GUIDToAssetPath))
        {
            var table = AssetDatabase.LoadAssetAtPath<WeaponLootTable>(path);
            var entries = new SerializedObject(table).FindProperty("weapons");
            Check(entries.arraySize == 3 && Enumerable.Range(0, entries.arraySize)
                .Select(i => ((WeaponData)entries.GetArrayElementAtIndex(i).objectReferenceValue).WeaponPrefab.name)
                .OrderBy(name => name).SequenceEqual(Books.OrderBy(name => name)), path + " contains only the three requested books.");
            var rewards = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i <= 100; i++)
            {
                Check(table.TryRoll(i / 100f, i / 100f, out WeaponData reward) && Books.Contains(reward.WeaponPrefab.name),
                    "Roll cannot return a weapon outside the three-book pool.", false);
                rewards.Add(reward.WeaponPrefab.name);
            }
            Check(rewards.Count == 3, "Every requested book can be selected from " + table.name + ".");
        }
    }

    private static IEnumerator Verify()
    {
        yield return null;
        var player = Object.FindAnyObjectByType<Player>();
        var oldWeapon = player.EquippedWeapon;
        player.UnequipWeapon();
        if (oldWeapon != null) Object.Destroy(oldWeapon.gameObject);
        player.Rb.simulated = false;
        player.transform.position = new Vector3(3f, 1.6f, 0f);
        Camera.main.GetComponent<LevelCameraFollow>().enabled = false;
        Camera.main.transform.position = new Vector3(8.5f, 4.4f, -10f);
        bool verify = SessionState.GetBool(Pending + ".Verify", true);
        bool preview = SessionState.GetBool(Pending + ".Preview", false);
        for (int index = 0; index < Paths.Length; index++)
        {
            string label = Books[index % Books.Length] + (index >= Books.Length ? " (scaled scene)" : "");
            bool capture = preview && index < Books.Length;
            Weapon book = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Paths[index])).GetComponent<Weapon>();
            var renderer = book.GetComponent<SpriteRenderer>();
            book.transform.position = new Vector3(5.2f, 1.1f + renderer.bounds.extents.y, 0f);
            Vector3 groundScale = book.transform.lossyScale;
            if (verify)
            {
                Check(renderer.bounds.size.y >= 0.45f && renderer.bounds.size.y <= 0.8f,
                    label + " is readable on the ground without dwarfing the player.");
                foreach (var scale in new[] { new Vector3(-0.4755f, 0.426f, 1f), new Vector3(1.05f, 0.91f, 1f) })
                {
                    player.transform.localScale = scale;
                    Check(player.EquipWeapon(book), label + " can be equipped.");
                    player.UnequipWeapon();
                    Check(Vector3.Distance(book.transform.lossyScale, groundScale) < 0.001f,
                        label + " returns to its pickup size after dropping from a scaled or mirrored player.");
                }
            }
            player.transform.localScale = new Vector3(0.4755f, 0.426f, 1f);
            player.Flip(1f);
            if (capture) Capture(label + "-ground", verify);
            Check(player.EquipWeapon(book), label + " can be equipped for its spell preview.");
            for (int slot = 0; slot < 2; slot++)
            {
                Check(player.TryUseSkill(slot), label + " skill " + (slot + 1) + " starts.");
                var skill = book.GetSkill(slot);
                float ringAt = skill.Kind == WeaponSkillKind.Projectile ? 0.12f :
                    skill.Windup + (skill.Kind == WeaponSkillKind.Summon ? skill.ImpactDelay * 0.8f : 0.12f);
                int ringFrames = Mathf.CeilToInt(ringAt * 60f);
                for (int i = 0; i < ringFrames; i++) yield return null;
                if (capture) Capture(label + "-skill" + (slot + 1) + "-ring", verify);
                float attackAt = skill.Windup + skill.ImpactDelay + 0.2f;
                int impactFrames = Mathf.CeilToInt(Mathf.Max(0.1f, attackAt - ringAt) * 60f);
                for (int i = 0; i < impactFrames; i++) yield return null;
                if (capture) Capture(label + "-skill" + (slot + 1) + "-attack", verify);
                for (int i = 0; i < 150; i++) yield return null;
            }
            player.UnequipWeapon();
            Object.Destroy(book.gameObject);
            yield return null;
        }
    }

    private static void Capture(string name, bool after)
    {
        Camera camera = Camera.main;
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(canvas => canvas.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var texture = new RenderTexture(1280, 720, 24);
        camera.targetTexture = texture;
        foreach (var canvas in canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f; }
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture.active = texture;
        var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0f, 0f, 1280f, 720f), 0, 0);
        pixels.Apply();
        string output = Path.GetFullPath("../../output/books/" + (after ? "after" : "before"));
        Directory.CreateDirectory(output);
        File.WriteAllBytes(Path.Combine(output, name + ".png"), pixels.EncodeToPNG());
        foreach (var canvas in canvases) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        camera.targetTexture = null;
        RenderTexture.active = null;
        Object.Destroy(texture);
        Object.Destroy(pixels);
    }

    private static void Report(string value) => File.AppendAllText("combat-verification-results.txt", "INFO: " + value + "\n");
    private static void Check(bool condition, string message, bool report = true)
    {
        if (!condition) throw new Exception(message);
        if (report) File.AppendAllText("combat-verification-results.txt", "PASS: " + message + "\n");
    }
    private static void Pump()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup - started < 180d) return;
        File.AppendAllText("combat-verification-results.txt", "FAIL: Book verification timed out.\n");
        EditorApplication.Exit(1);
    }
}
