using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Health))]
public sealed class RestartOnDeath : MonoBehaviour
{
    [SerializeField, Min(0f)] private float restartDelay = 1.5f;
    private Health health;
    private float remaining;
    private bool waiting;

    private void Awake() => health = GetComponent<Health>();

    private void OnEnable()
    {
        health.Died += BeginRestart;
        if (health.IsDead) BeginRestart();
    }

    private void OnDisable() => health.Died -= BeginRestart;

    private void BeginRestart()
    {
        if (waiting) return;
        remaining = float.IsNaN(restartDelay) || float.IsInfinity(restartDelay) ? 0f : Mathf.Max(0f, restartDelay);
        waiting = true;
    }

    private void Update()
    {
        if (!waiting) return;
        remaining -= Time.unscaledDeltaTime;
        if (remaining > 0f) return;
        waiting = false;
        string path = gameObject.scene.path;
        if (string.IsNullOrEmpty(path) || !Application.CanStreamedLevelBeLoaded(path))
        {
            Debug.LogError("Cannot restart: save this scene and add it to the Build Settings scene list.", this);
            return;
        }
        SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
    }
}
