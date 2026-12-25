using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class LevelFinish : MonoBehaviour
{
    [SerializeField] private string nextScene;
    private bool transitioning;

    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponentInParent<Player>();
        if (transitioning || player == null || !player.enabled || player.Health.IsDead ||
            !player.TryGetComponent(out RestartOnDeath run)) return;
        if (string.IsNullOrEmpty(nextScene))
            run.TryCompleteLevel();
        else
            transitioning = LevelTransition.TryLoad(player, nextScene);
    }
}
