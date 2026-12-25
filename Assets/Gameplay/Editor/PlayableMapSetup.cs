using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class PlayableMapSetup
{
    private const string MapPath = "Assets/_Scenes/New map.unity";
    private const string MenuPath = "Assets/_Scenes/Menu.unity";
    private static readonly Color Ink = new Color(0.025f, 0.075f, 0.065f, 0.96f);
    private static readonly Color Gold = new Color(1f, 0.84f, 0.43f);

    [MenuItem("Tools/Level/Set Up Playable Forest Map")]
    public static void Configure()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene map = EditorSceneManager.OpenScene(MapPath, OpenSceneMode.Single);
        // A second run preserves all placement and balancing edits made after setup.
        if (!map.GetRootGameObjects().Any(root => root.GetComponent<Player>() != null))
            AddGameplay(map);
        EditorSceneManager.SaveScene(map);

        Scene menu = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
        var settings = new SerializedObject(Object.FindAnyObjectByType<MainMenu>());
        settings.FindProperty("gameplayScene").stringValue = "New map";
        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(menu);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuPath, true),
            new EditorBuildSettingsScene(MapPath, true)
        }.Concat(EditorBuildSettings.scenes.Where(scene => scene.path != MenuPath && scene.path != MapPath)).ToArray();
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(MapPath);
        Debug.Log("Playable forest map ready: Menu -> New map -> Victory / Game Over -> Replay / Menu.");
    }

    private static void AddGameplay(Scene map)
    {
        Scene source = EditorSceneManager.OpenScene("Assets/_Scenes/SampleScene.unity", OpenSceneMode.Additive);
        GameObject playerRoot = source.GetRootGameObjects().Single(root => root.GetComponent<Player>() != null);
        GameObject events = source.GetRootGameObjects().Single(root => root.GetComponent<EventSystem>() != null);
        SceneManager.MoveGameObjectToScene(playerRoot, map);
        SceneManager.MoveGameObjectToScene(events, map);
        EditorSceneManager.CloseScene(source, true);
        SceneManager.SetActiveScene(map);

        Player player = playerRoot.GetComponent<Player>();
        playerRoot.transform.localScale = new Vector3(0.4755f, 0.426f, 1f);
        playerRoot.transform.position = GameObject.Find("Player Start").transform.position;
        player.GetComponent<Rigidbody2D>().gravityScale = 2f;
        var playerSettings = new SerializedObject(player);
        playerSettings.FindProperty("moveSpeed").floatValue = 5f;
        playerSettings.FindProperty("moveAcceleration").floatValue = 0f;
        playerSettings.FindProperty("jumpForce").floatValue = 10f;
        playerSettings.FindProperty("dashSpeed").floatValue = 12f;
        playerSettings.FindProperty("startingWeaponPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Weapon>("Assets/Combat/Prefabs/WeaponPickup.prefab");
        playerSettings.ApplyModifiedPropertiesWithoutUndo();

        Camera camera = map.GetRootGameObjects().Select(root => root.GetComponent<Camera>()).First(view => view != null);
        camera.tag = "MainCamera";
        camera.orthographic = true;
        camera.orthographicSize = 5.4f;
        var follow = new SerializedObject(camera.gameObject.AddComponent<LevelCameraFollow>());
        follow.FindProperty("target").objectReferenceValue = player.transform;
        follow.ApplyModifiedPropertiesWithoutUndo();
        if (Object.FindAnyObjectByType<Light2D>() == null)
        {
            var light = new GameObject("Forest Global Light").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
        }

        var run = player.GetComponent<RestartOnDeath>();
        var runSettings = new SerializedObject(run);
        runSettings.FindProperty("playableArea").rectValue = new Rect(-5f, -12f, 132f, 44f);
        runSettings.FindProperty("gameOverCanvas").objectReferenceValue = ResultScreen(run, false);
        runSettings.FindProperty("victoryCanvas").objectReferenceValue = ResultScreen(run, true);
        runSettings.ApplyModifiedPropertiesWithoutUndo();
        AddHud(player.Health != null ? player.Health : player.GetComponent<Health>());

        GameObject finish = GameObject.Find("Finish Sign");
        var trigger = finish.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        Vector3 scale = finish.transform.lossyScale;
        trigger.size = new Vector2(1.6f / Mathf.Abs(scale.x), 3f / Mathf.Abs(scale.y));
        trigger.offset = new Vector2(0f, 0.5f / Mathf.Abs(scale.y));
        finish.AddComponent<LevelFinish>();

        foreach (var collider in Object.FindObjectsByType<TilemapCollider2D>(FindObjectsSortMode.None))
            collider.ProcessTilemapChanges();
        foreach (var collider in Object.FindObjectsByType<CompositeCollider2D>(FindObjectsSortMode.None))
            collider.GenerateGeometry();
        Physics2D.SyncTransforms();
        var encounters = new GameObject("Forest Encounters").transform;
        Spawn("Assets/Enemy/Fantasy/Prefabs/Goblin.prefab", 24.5f, encounters);
        Spawn("Assets/Enemy/Fantasy/Prefabs/Mushroom.prefab", 44.5f, encounters);
        Spawn("Assets/Enemy/Fantasy/Prefabs/FlyingEye.prefab", 60.5f, encounters, 2.5f);
        Spawn("Assets/Enemy/Fantasy/Prefabs/Skeleton.prefab", 88.5f, encounters);
        Spawn("Assets/Enemy/Fantasy/Prefabs/Mushroom.prefab", 96.5f, encounters);
        Spawn("Assets/Enemy/Fantasy/Prefabs/Goblin.prefab", 111.5f, encounters);
        var rewards = new GameObject("Forest Rewards").transform;
        foreach (float x in new[] { 6f, 35f, 76f, 105f })
            Spawn("Assets/Weapons/MyChests/MyWeaponChest.prefab", x, rewards, 0.4f);
        EditorSceneManager.MarkSceneDirty(map);
    }

    private static void Spawn(string path, float x, Transform parent, float height = 0f)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) throw new InvalidOperationException("Missing gameplay prefab: " + path);
        var ground = Physics2D.Raycast(new Vector2(x, 12f), Vector2.down, 30f, 1 << 6);
        if (ground.collider == null) throw new InvalidOperationException("No terrain beneath encounter at x=" + x);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.transform.position = new Vector3(x, ground.point.y + height + 0.04f, 0f);
    }

    private static GameObject ResultScreen(RestartOnDeath run, bool victory)
    {
        GameObject canvas = Canvas(victory ? "Victory Screen" : "Game Over Screen", 200);
        canvas.AddComponent<Image>().color = new Color(0.005f, 0.02f, 0.015f, 0.78f);
        RectTransform card = Panel("Card", canvas.transform, new Vector2(580f, 330f), Vector2.zero, Ink);
        var border = card.gameObject.AddComponent<Outline>();
        border.effectColor = victory ? Gold : new Color(0.7f, 0.28f, 0.2f);
        border.effectDistance = new Vector2(2f, -2f);
        Label("Title", card, victory ? "LEVEL COMPLETE" : "GAME OVER", new Vector2(520f, 60f),
            new Vector2(0f, 86f), 38f, victory ? Gold : new Color(1f, 0.58f, 0.43f));
        Label("Message", card, victory ? "You reached the forest gate." : "The forest awaits another attempt.",
            new Vector2(520f, 60f), new Vector2(0f, 15f), 23f, Color.white);
        UnityEventTools.AddPersistentListener(ActionButton(victory ? "VictoryPlayAgain" : "Playagain", card,
            "PLAY AGAIN", new Vector2(-133f, -92f)).onClick, run.PlayAgain);
        UnityEventTools.AddPersistentListener(ActionButton(victory ? "VictoryExitToMenu" : "Exit", card,
            "MAIN MENU", new Vector2(133f, -92f)).onClick, run.ExitToMenu);
        canvas.SetActive(false);
        return canvas;
    }

    private static void AddHud(Health health)
    {
        GameObject canvas = Canvas("Forest HUD", 10);
        RectTransform panel = Panel("Health Panel", canvas.transform, new Vector2(230f, 76f), Vector2.zero, Ink);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
        panel.anchoredPosition = new Vector2(24f, -24f);
        Label("Health Label", panel, "HEALTH", new Vector2(190f, 28f), new Vector2(0f, 18f), 17f, Gold);
        var background = Panel("Health Background", panel, new Vector2(190f, 15f), new Vector2(0f, -14f),
            new Color(0.11f, 0.19f, 0.15f));
        var fill = Panel("Health Fill", background, new Vector2(190f, 15f), Vector2.zero,
            new Color(0.35f, 0.85f, 0.59f)).GetComponent<Image>();
        var bar = new SerializedObject(panel.gameObject.AddComponent<HealthBarUI>());
        bar.FindProperty("health").objectReferenceValue = health;
        bar.FindProperty("fillImage").objectReferenceValue = fill;
        bar.ApplyModifiedPropertiesWithoutUndo();

        RectTransform objective = Panel("Objective", canvas.transform, new Vector2(340f, 48f), Vector2.zero, Ink);
        objective.anchorMin = objective.anchorMax = objective.pivot = Vector2.one;
        objective.anchoredPosition = new Vector2(-24f, -24f);
        Label("Objective Label", objective, "REACH THE FOREST GATE  >", new Vector2(320f, 40f), Vector2.zero, 19f, Gold);
        RectTransform hints = Panel("Controls", canvas.transform, new Vector2(660f, 64f), Vector2.zero, Ink);
        hints.anchorMin = hints.anchorMax = hints.pivot = Vector2.zero;
        hints.anchoredPosition = new Vector2(24f, 22f);
        Label("Controls Label", hints,
            "A / D  Move     Space  Jump     Shift  Dash\nE  Interact     Left / Right mouse  Attack",
            new Vector2(630f, 56f), Vector2.zero, 18f, Color.white);
    }

    private static GameObject Canvas(string name, int order)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        return root;
    }

    private static RectTransform Panel(string name, Transform parent, Vector2 size, Vector2 position, Color color)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private static void Label(string name, Transform parent, string value, Vector2 size, Vector2 position, float fontSize, Color color)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.text = value;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
    }

    private static Button ActionButton(string name, Transform parent, string text, Vector2 position)
    {
        var panel = Panel(name, parent, new Vector2(240f, 54f), position, new Color(0.16f, 0.35f, 0.26f));
        var button = panel.gameObject.AddComponent<Button>();
        button.targetGraphic = panel.GetComponent<Image>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.9f, 0.65f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.6f, 0.8f, 0.6f);
        button.colors = colors;
        Label("Label", panel, text, new Vector2(230f, 48f), Vector2.zero, 21f, Color.white);
        return button;
    }
}
