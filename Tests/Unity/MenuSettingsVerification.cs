using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class MenuSettingsVerification
{
    private const string Pending = "MenuSettingsVerification.Pending";
    private const string Exiting = "MenuSettingsVerification.Exiting";
    private static double started;

    static MenuSettingsVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Exiting, false))
            {
                SessionState.SetBool(Exiting, false);
                Check(true, "Exit button stops Play Mode in the editor.");
                File.AppendAllText("combat-verification-results.txt", "PASS: all Unity combat integration checks.\n");
                EditorApplication.Exit(0);
            }
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Pump;
            var driver = new GameObject("MenuSettingsTests").AddComponent<CombatVerificationDriver>();
            Object.DontDestroyOnLoad(driver.gameObject);
            driver.Run(Verify(), (code, message) =>
            {
                if (code == 0) return; // Exit is verified after Play Mode actually stops.
                File.AppendAllText("combat-verification-results.txt", message + "\n");
                EditorApplication.Exit(code);
            });
        };
    }

    public static void Run()
    {
        File.WriteAllText("combat-verification-results.txt", "");
        PlayerPrefs.DeleteKey("Settings.MasterVolume");
        PlayerPrefs.DeleteKey("Settings.Fullscreen");
        EditorSceneManager.OpenScene("Assets/_Scenes/Menu.unity");
        SessionState.SetBool(Pending, true);
        PlayerSettings.runInBackground = true;
        EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
    }

    private static void Pump()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup - started < 60d) return;
        File.AppendAllText("combat-verification-results.txt", "FAIL: Menu verification timed out.\n");
        EditorApplication.Exit(1);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText("combat-verification-results.txt", "PASS: " + message + "\n");
    }

    private static Button MenuButton(string name)
    {
        foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (button.name.Trim() == name) return button;
        throw new Exception("Missing menu button: " + name);
    }

    private static IEnumerator Verify()
    {
        // Batch mode has no focused Game View, so accept the simulated keyboard.
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        yield return null;
        var canvas = Object.FindAnyObjectByType<MainMenu>().transform;
        var panel = canvas.Find("SettingsPanel");
        Check(panel != null && !panel.gameObject.activeSelf, "Settings starts hidden in the real Menu scene.");
        Check(Mathf.Approximately(AudioListener.volume, 1f), "First launch uses full volume.");
        MenuButton("SettingsButton").onClick.Invoke();
        Check(panel.gameObject.activeInHierarchy && !canvas.Find("Menubuttons").gameObject.activeSelf,
            "Settings button opens settings and hides main menu buttons.");
        var slider = panel.GetComponentInChildren<Slider>();
        var toggle = panel.GetComponentInChildren<Toggle>();
        Check(EventSystem.current.currentSelectedGameObject == slider.gameObject,
            "Opening Settings focuses the volume control for keyboard navigation.");
        slider.value = 0.35f;
        Check(Mathf.Approximately(AudioListener.volume, 0.35f), "Volume slider changes game audio immediately.");
        toggle.isOn = !toggle.isOn;
        bool fullscreen = toggle.isOn;
        MenuButton("BackButton").onClick.Invoke();
        Check(!panel.gameObject.activeSelf && canvas.Find("Menubuttons").gameObject.activeSelf,
            "Back returns to main menu.");
        Check(Mathf.Approximately(PlayerPrefs.GetFloat("Settings.MasterVolume", -1f), 0.35f)
            && PlayerPrefs.GetInt("Settings.Fullscreen", -1) == (fullscreen ? 1 : 0),
            "Back saves volume and fullscreen choices.");
        MenuButton("SettingsButton").onClick.Invoke();
        var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        yield return null;
        yield return null;
        Check(!panel.gameObject.activeSelf && EventSystem.current.currentSelectedGameObject == MenuButton("SettingsButton").gameObject,
            "Escape closes settings and restores menu focus.");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        MenuButton("PlayButton").onClick.Invoke();
        yield return null;
        Check(SceneManager.GetActiveScene().name == "New map" && Mathf.Approximately(AudioListener.volume, 0.35f),
            "Play still loads gameplay and retains the chosen volume.");
        SceneManager.LoadScene("Menu");
        yield return null;
        MenuButton("SettingsButton").onClick.Invoke();
        panel = Object.FindAnyObjectByType<MainMenu>().transform.Find("SettingsPanel");
        Check(Mathf.Approximately(panel.GetComponentInChildren<Slider>().value, 0.35f)
            && panel.GetComponentInChildren<Toggle>().isOn == fullscreen,
            "Reopening Menu restores saved settings in the controls.");
        MenuButton("BackButton").onClick.Invoke();
        SessionState.SetBool(Exiting, true);
        MenuButton("ExitButton").onClick.Invoke();
    }
}
