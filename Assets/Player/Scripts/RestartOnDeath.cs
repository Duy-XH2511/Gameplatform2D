using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Health))]
public sealed class RestartOnDeath : MonoBehaviour
{
    [SerializeField] private GameObject gameOverCanvas;
    [SerializeField] private GameObject victoryCanvas;
    [Tooltip("World-space area in which the player can remain alive. Leave room above the terrain for jumps.")]
    [SerializeField] private Rect playableArea = new Rect(-10f, -11f, 89f, 35f);
    private Health health;
    private bool gameOver;
    private bool loading;

    private void Awake()
    {
        health = GetComponent<Health>();
        if (gameOverCanvas != null) gameOverCanvas.SetActive(false);
        if (victoryCanvas != null) victoryCanvas.SetActive(false);
    }

    private void OnEnable()
    {
        health.Died += ShowGameOver;
        if (health.IsDead) ShowGameOver();
    }

    private void OnDisable() => health.Died -= ShowGameOver;

    private void ShowGameOver()
    {
        if (gameOver) return;
        EndRun(gameOverCanvas);
    }

    public bool TryCompleteLevel()
    {
        if (gameOver || health.IsDead || victoryCanvas == null) return false;
        EndRun(victoryCanvas);
        return true;
    }

    private void EndRun(GameObject resultCanvas)
    {
        gameOver = true;
        if (TryGetComponent(out Player player))
        {
            player.EquippedWeapon?.CancelCast();
            player.Rb.linearVelocity = Vector2.zero;
            player.enabled = false;
        }
        if (TryGetComponent(out PlayerInput input)) input.DeactivateInput();
        if (resultCanvas != null)
        {
            resultCanvas.SetActive(true);
            var button = resultCanvas.GetComponentInChildren<UnityEngine.UI.Button>();
            if (button != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        if (!gameOver && !playableArea.Contains((Vector2)transform.position))
            health.TakeDamage(health.CurrentHealth);
    }

    public void PlayAgain() => LoadScene(gameObject.scene.path);

    public void ExitToMenu() => LoadScene("Menu");

    private void LoadScene(string path)
    {
        if (!gameOver || loading) return;
        if (string.IsNullOrEmpty(path) || !Application.CanStreamedLevelBeLoaded(path))
        {
            Debug.LogError("Cannot load scene: save it and add it to the Build Settings scene list. Scene: " + path, this);
            return;
        }
        loading = true;
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
    }

    private void OnDestroy()
    {
        if (gameOver) Time.timeScale = 1f;
    }
}
