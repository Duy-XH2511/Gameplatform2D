using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Uses the authored scene and prefab so missing outline wiring is caught.
public static class PlayerAnimationVerification
{
    public static void Run()
    {
        File.WriteAllText("player-animation-results.txt", "");
        try
        {
            Verify((condition, message) =>
            {
                if (!condition) throw new Exception(message);
                File.AppendAllText("player-animation-results.txt", "PASS: " + message + "\n");
            });
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.AppendAllText("player-animation-results.txt", "FAIL: " + error.Message + "\n");
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    public static void Verify(Action<bool, string> check)
    {
        EditorSceneManager.OpenScene("Assets/_Scenes/SampleScene.unity");
        VerifyPlayer(Object.FindFirstObjectByType<Player>().gameObject, "Scene Player", check);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Player/BlueWizard Animations/BlueWizard/2BlueWizardIdle/Player.prefab");
        GameObject instance = Object.Instantiate(prefab);
        try { VerifyPlayer(instance, "Prefab Player", check); }
        finally { Object.DestroyImmediate(instance); }
    }

    private static void VerifyPlayer(GameObject root, string label, Action<bool, string> check)
    {
        SpriteRenderer body = root.GetComponent<SpriteRenderer>();
        SpriteRenderer outline = root.transform.Find("PlayerOutline").GetComponent<SpriteRenderer>();
        foreach (string state in new[] { "Idle", "Walk", "Jump", "Dash" })
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                "Assets/Player/Animations/Player_" + state + ".anim");
            foreach (float time in new[] { 0f, 0.24f, 0.52f })
            {
                clip.SampleAnimation(root, time);
                body.flipX = time > 0f;
                body.flipY = time > 0.3f;
                root.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
                check(body.sprite != null && outline.sprite == body.sprite &&
                      outline.flipX == body.flipX && outline.flipY == body.flipY,
                    label + " outline matches " + state + " frame and flip at " + time + "s.");
            }
        }
    }
}
