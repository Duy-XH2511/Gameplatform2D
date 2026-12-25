using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class LevelFlowVerification
{
    private const string Pending = "LevelFlowVerification.Pending";
    private static double started;

    static LevelFlowVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            started = EditorApplication.timeSinceStartup;
            Time.captureDeltaTime = 1f / 60f;
            EditorApplication.update += Pump;
            var driver = new GameObject("LevelFlowTests").AddComponent<CombatVerificationDriver>();
            Object.DontDestroyOnLoad(driver.gameObject);
            driver.Run(SessionState.GetBool(Pending + ".Visual", false) ? Preview() : Verify(), (code, message) =>
            {
                Time.timeScale = 1f;
                File.AppendAllText("combat-verification-results.txt", message + "\n");
                EditorApplication.Exit(code);
            });
        };
    }

    public static void Run()
    {
        SessionState.SetBool(Pending + ".Visual", false);
        Start();
    }

    public static void RunVisual()
    {
        SessionState.SetBool(Pending + ".Visual", true);
        Start();
    }

    private static void Start()
    {
        File.WriteAllText("combat-verification-results.txt", "");
        try
        {
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).ToArray();
            Check(scenes.Length >= 2 && scenes[0].path == "Assets/_Scenes/Menu.unity",
                "A built game starts at Menu.");
            Check(scenes.Any(scene => scene.path == "Assets/_Scenes/New map.unity"),
                "The playable new map is included in builds.");
            EditorSceneManager.OpenScene("Assets/_Scenes/Menu.unity");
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

    private static void Pump()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup - started < 120d) return;
        File.AppendAllText("combat-verification-results.txt", "FAIL: Level flow verification timed out.\n");
        EditorApplication.Exit(1);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText("combat-verification-results.txt", "PASS: " + message + "\n");
    }

    private static Button Button(string name) => Object.FindObjectsByType<Button>(
        FindObjectsInactive.Include, FindObjectsSortMode.None).First(button => button.name == name);

    private static IEnumerator Preview()
    {
        for (int i = 0; i < 30; i++) yield return null;
        Capture("menu");
        Object.FindAnyObjectByType<MainMenu>().PlayGame();
        for (int i = 0; i < 90; i++) yield return null;
        Capture("forest-start");
        var player = Object.FindAnyObjectByType<Player>();
        player.transform.position = GameObject.Find("Finish Sign").GetComponent<Collider2D>().bounds.center;
        Camera.main.transform.position = new Vector3(110.4f, 5.95f, -10f);
        Physics2D.SyncTransforms();
        for (int i = 0; i < 4; i++) yield return null;
        Check(Button("VictoryPlayAgain").gameObject.activeInHierarchy, "The victory preview captures a completed run.");
        Capture("victory");
        int handle = SceneManager.GetActiveScene().handle;
        Button("VictoryPlayAgain").onClick.Invoke();
        while (SceneManager.GetActiveScene().handle == handle) yield return null;
        for (int i = 0; i < 30; i++) yield return null;
        player = Object.FindAnyObjectByType<Player>();
        var chest = Object.FindAnyObjectByType<WeaponChest>();
        player.transform.position = chest.transform.position;
        Physics2D.SyncTransforms();
        chest.TryOpen(player);
        player.Health.TakeDamage(999);
        yield return null;
        Check(Button("Playagain").gameObject.activeInHierarchy && !Button("VictoryPlayAgain").gameObject.activeInHierarchy,
            "The death preview captures Game Over in the fresh run.");
        Capture("game-over");
    }

    private static void Capture(string name)
    {
        Camera camera = Camera.main;
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(canvas => canvas.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var texture = new RenderTexture(1280, 720, 24);
        camera.targetTexture = texture;
        foreach (var canvas in canvases)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
        }
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture.active = texture;
        var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0f, 0f, 1280f, 720f), 0, 0);
        pixels.Apply();
        string output = Path.GetFullPath("../../output/level-flow");
        Directory.CreateDirectory(output);
        File.WriteAllBytes(Path.Combine(output, name + ".png"), pixels.EncodeToPNG());
        foreach (var canvas in canvases) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        camera.targetTexture = null;
        RenderTexture.active = null;
        Object.Destroy(texture);
        Object.Destroy(pixels);
        Check(true, "Rendered preview: " + name);
    }

    private static IEnumerator Verify()
    {
        yield return null;
        Object.FindAnyObjectByType<MainMenu>().PlayGame();
        yield return null;
        Check(SceneManager.GetActiveScene().name == "New map", "Menu Play opens the new map.");
        var player = Object.FindAnyObjectByType<Player>();
        Check(player != null && !player.Health.IsDead, "The new map spawns a living player.");
        Check(Object.FindObjectsByType<Player>(FindObjectsSortMode.None).Length == 1,
            "The map contains exactly one player.");
        Check(Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None).Length >= 4 &&
            Object.FindObjectsByType<WeaponChest>(FindObjectsSortMode.None).Length >= 2,
            "The route contains enemy encounters and weapon rewards.");
        Check(player.HasWeapon, "The player starts with a usable weapon.");
        Check(Camera.main != null && Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1,
            "Gameplay has a main camera and exactly one audio listener.");
        Check(UnityEngine.EventSystems.EventSystem.current != null, "Result buttons have an active EventSystem.");
        for (int i = 0; i < 90; i++) yield return new WaitForFixedUpdate();
        Check(!player.Health.IsDead && player.IsGrounded(), "The spawn settles safely onto real map terrain.");
        float cameraX = Camera.main.transform.position.x;
        player.transform.position += Vector3.right * 12f;
        Physics2D.SyncTransforms();
        for (int i = 0; i < 30; i++) yield return null;
        Check(Camera.main.transform.position.x > cameraX + 0.3f, "The camera follows the player along the map.");

        // Exercise the real input bindings and physics across every gap. Enemy combat is
        // verified separately; freeze enemies here so this checks terrain traversal.
        var enemies = Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None);
        foreach (var foe in enemies) { foe.enabled = false; foe.Rb.simulated = false; }
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        for (int frame = 0; frame < 1800 && player.transform.position.x < 115f && !player.Health.IsDead; frame++)
        {
            Bounds body = player.GetComponent<Collider2D>().bounds;
            bool grounded = player.IsGrounded();
            bool groundAhead = Physics2D.Raycast(new Vector2(body.center.x + 1f, body.min.y + 0.25f),
                Vector2.down, 0.7f, 1 << 6).collider != null;
            bool wallAhead = Physics2D.BoxCast(body.center, body.size * 0.9f, 0f, Vector2.right, 0.8f, 1 << 6).collider != null;
            bool jump = grounded && (!groundAhead || wallAhead) ||
                !grounded && player.Rb.linearVelocity.y < 0f && player.JumpCount < player.MaxJumpCount;
            InputSystem.QueueStateEvent(keyboard, jump ? new KeyboardState(Key.D, Key.Space) : new KeyboardState(Key.D));
            if (frame % 120 == 0)
                File.AppendAllText("combat-verification-results.txt", "TRACE: route " + player.transform.position +
                    " grounded=" + grounded + " wall=" + wallAhead + " jump=" + player.JumpCount + " state=" + player.StateMachine.CurrentState.GetType().Name + "\n");
            yield return null;
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return null;
        Check(!player.Health.IsDead && player.transform.position.x >= 115f,
            "Movement and jumping traverse the route to the gate approach (position=" + player.transform.position + ", HP=" + player.Health.CurrentHealth + ").");
        foreach (var foe in enemies) { foe.Rb.simulated = true; foe.enabled = true; }

        var finish = GameObject.Find("Finish Sign");
        Check(finish != null && finish.GetComponent<Collider2D>() != null && finish.GetComponent<Collider2D>().isTrigger,
            "The finish sign has a completion trigger.");
        var victory = Button("VictoryPlayAgain").transform.parent.parent.gameObject;
        Check(!victory.activeSelf, "Victory starts hidden.");
        // Only an actual player may finish; enemy and projectile colliders must be ignored.
        var enemy = Object.FindAnyObjectByType<Enemy>();
        enemy.transform.position = finish.transform.position;
        Physics2D.SyncTransforms();
        yield return new WaitForFixedUpdate();
        yield return null;
        Check(!victory.activeSelf && Time.timeScale == 1f, "An enemy touching the goal does not win the level.");

        var bossFlow = BossFlowVerification.VerifyFromMap(player);
        while (bossFlow.MoveNext()) yield return bossFlow.Current;
        player = Object.FindAnyObjectByType<Player>();
        int handle;

        // The old hard-coded map boundary ended at x=79. The new route extends past x=117.
        player.transform.position = new Vector3(90f, 4f, 0f);
        player.Rb.linearVelocity = Vector2.zero;
        yield return null;
        yield return null;
        Check(!player.Health.IsDead, "The new map remains playable beyond the old scene boundary.");
        var chest = Object.FindAnyObjectByType<WeaponChest>();
        player.transform.position = chest.transform.position;
        Physics2D.SyncTransforms();
        Check(chest.TryOpen(player), "A chest can start its reward roll during gameplay.");
        yield return null;
        player.transform.position = new Vector3(20f, -30f, 0f);
        yield return null;
        yield return null;
        Check(player.Health.IsDead && Button("Playagain").gameObject.activeInHierarchy && Time.timeScale == 0f,
            "Falling out of the new map shows Game Over.");
        var roll = Object.FindAnyObjectByType<WeaponRollView>();
        Check(roll != null && Button("Playagain").GetComponentInParent<Canvas>().sortingOrder > roll.GetComponent<Canvas>().sortingOrder,
            "Game Over covers a reward roll that was still running when the player died.");
        victory = Button("VictoryPlayAgain").transform.parent.parent.gameObject;
        player.transform.position = GameObject.Find("Finish Sign").GetComponent<Collider2D>().bounds.center;
        Physics2D.SyncTransforms();
        GameObject.Find("Finish Sign").SendMessage("OnTriggerEnter2D", player.GetComponent<Collider2D>());
        Check(!victory.activeSelf, "A dead player cannot win.");
        handle = SceneManager.GetActiveScene().handle;
        Button("Playagain").onClick.Invoke();
        while (SceneManager.GetActiveScene().handle == handle) yield return null;
        yield return null;
        player = Object.FindAnyObjectByType<Player>();
        Check(!player.Health.IsDead && player.HasWeapon && Time.timeScale == 1f,
            "Game Over Play Again resets health, starter weapon and time.");

        player.transform.position = GameObject.Find("Finish Sign").GetComponent<Collider2D>().bounds.center;
        Physics2D.SyncTransforms();
        while (SceneManager.GetActiveScene().name != "BossArena") yield return null;
        yield return null;
        Object.FindAnyObjectByType<Enemy>().TakeDamage(99999);
        while (Time.timeScale != 0f) yield return null;
        Button("VictoryExitToMenu").onClick.Invoke();
        while (SceneManager.GetActiveScene().name != "Menu") yield return null;
        yield return null;
        Check(Time.timeScale == 1f && Object.FindAnyObjectByType<MainMenu>() != null,
            "Victory returns to a working Menu with resumed time.");
        Object.FindAnyObjectByType<MainMenu>().PlayGame();
        yield return null;
        yield return null;
        player = Object.FindAnyObjectByType<Player>();
        player.Health.TakeDamage(999);
        Button("Exit").onClick.Invoke();
        while (SceneManager.GetActiveScene().name != "Menu") yield return null;
        yield return null;
        Check(Time.timeScale == 1f, "Game Over also returns to Menu with resumed time.");
    }
}
