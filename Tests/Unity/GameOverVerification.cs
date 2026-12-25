using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class GameOverVerification
{
    private const string Pending = "GameOverVerification.Pending";
    private static double started;

    static GameOverVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Pump;
            var driver = new GameObject("GameOverTests").AddComponent<CombatVerificationDriver>();
            Object.DontDestroyOnLoad(driver.gameObject);
            driver.Run(Verify(), (code, message) =>
            {
                Time.timeScale = 1f;
                EditorApplication.update -= Pump;
                File.AppendAllText("combat-verification-results.txt", message + "\n");
                EditorApplication.Exit(code);
            });
        };
    }

    public static void Run()
    {
        File.WriteAllText("combat-verification-results.txt", "");
        EditorSceneManager.OpenScene("Assets/_Scenes/SampleScene.unity");
        SessionState.SetBool(Pending, true);
        PlayerSettings.runInBackground = true;
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    private static void Pump()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup - started < 45d) return;
        File.AppendAllText("combat-verification-results.txt", "FAIL: Game Over verification timed out.\n");
        EditorApplication.Exit(1);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText("combat-verification-results.txt", "PASS: " + message + "\n");
    }

    private static IEnumerator Verify()
    {
        yield return null;
        Player player = Object.FindAnyObjectByType<Player>();
        GameObject canvas = GameObject.Find("OverScenes")?.transform.parent.gameObject;
        if (canvas == null)
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == "Canvas") canvas = root;
        Check(canvas != null && !canvas.activeSelf, "Game Over Canvas is hidden when a run starts.");
        Button playAgain = canvas.transform.Find("Playagain").GetComponent<Button>();
        int oldHandle = player.gameObject.scene.handle;
        player.Health.TakeDamage(999);
        Check(canvas.activeInHierarchy && canvas.transform.Find("OverScenes").gameObject.activeInHierarchy,
            "Lethal damage shows the existing OverScenes and its buttons.");
        Check(Time.timeScale == 0f, "Game Over pauses gameplay.");
        yield return new WaitForSecondsRealtime(2f);
        Check(canvas.activeInHierarchy && SceneManager.GetActiveScene().handle == oldHandle,
            "Waiting without pressing a button keeps Game Over visible without restarting.");
        playAgain.onClick.Invoke();
        double until = Time.realtimeSinceStartupAsDouble + 10d;
        while (SceneManager.GetActiveScene().handle == oldHandle && Time.realtimeSinceStartupAsDouble < until) yield return null;
        yield return null;
        player = Object.FindAnyObjectByType<Player>();
        Check(player != null && !player.Health.IsDead && Time.timeScale == 1f && player.gameObject.scene.handle != oldHandle,
            "Playagain starts a fresh scene with full health and resumed time.");
        canvas = SceneCanvas();
        Check(!canvas.activeSelf, "Playagain hides Game Over for the fresh run.");
        Rect playableArea = new SerializedObject(player.GetComponent<RestartOnDeath>()).FindProperty("playableArea").rectValue;
        player.transform.position = new Vector3(player.transform.position.x, playableArea.yMin - 2f, 0f);
        yield return null;
        Check(player.Health.IsDead && canvas.activeInHierarchy, "Falling below the map ends the run even with full health.");
        canvas.transform.Find("Playagain").GetComponent<Button>().onClick.Invoke();
        oldHandle = player.gameObject.scene.handle;
        until = Time.realtimeSinceStartupAsDouble + 10d;
        while (SceneManager.GetActiveScene().handle == oldHandle && Time.realtimeSinceStartupAsDouble < until) yield return null;
        yield return null;
        player = Object.FindAnyObjectByType<Player>();
        playableArea = new SerializedObject(player.GetComponent<RestartOnDeath>()).FindProperty("playableArea").rectValue;
        player.transform.position = new Vector3(playableArea.xMin - 2f, playableArea.center.y, 0f);
        yield return null;
        canvas = SceneCanvas();
        Check(player.Health.IsDead && canvas.activeInHierarchy, "Leaving the side of the map also shows Game Over.");
        canvas.transform.Find("Exit").GetComponent<Button>().onClick.Invoke();
        until = Time.realtimeSinceStartupAsDouble + 10d;
        while (SceneManager.GetActiveScene().name != "Menu" && Time.realtimeSinceStartupAsDouble < until) yield return null;
        yield return null;
        Check(SceneManager.GetActiveScene().name == "Menu" && Time.timeScale == 1f, "Exit opens Menu with resumed time.");
        Object.FindAnyObjectByType<MainMenu>().PlayGame();
        until = Time.realtimeSinceStartupAsDouble + 10d;
        while (SceneManager.GetActiveScene().name != "New map" && Time.realtimeSinceStartupAsDouble < until) yield return null;
        yield return null;
        Check(Object.FindAnyObjectByType<Player>() != null && !Object.FindAnyObjectByType<Player>().Health.IsDead && Time.timeScale == 1f,
            "Menu Play starts a playable fresh run after exiting Game Over.");
    }

    private static GameObject SceneCanvas()
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == "Canvas") return root;
        throw new Exception("Game Over Canvas is missing.");
    }
}
