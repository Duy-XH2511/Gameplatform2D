using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Health))]
public sealed class BossVictory : MonoBehaviour
{
    [SerializeField, Min(0f)] private float deathAnimationDuration = 2.2f;
    private Health health;

    private void Awake() => health = GetComponent<Health>();
    private void OnEnable() => health.Died += CompleteAfterDeath;
    private void OnDisable() => health.Died -= CompleteAfterDeath;
    private void CompleteAfterDeath() => StartCoroutine(Complete());

    private IEnumerator Complete()
    {
        yield return new WaitForSeconds(deathAnimationDuration);
        var player = FindAnyObjectByType<Player>();
        if (player != null && player.TryGetComponent(out RestartOnDeath run))
            run.TryCompleteLevel();
    }
}
