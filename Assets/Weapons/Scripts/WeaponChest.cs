using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum WeaponChestState { Closed, Opening, Opened }

[RequireComponent(typeof(BoxCollider2D), typeof(SpriteRenderer))]
public sealed class WeaponChest : MonoBehaviour
{
    [SerializeField] private WeaponLootTable lootTable;
    [SerializeField] private Transform rewardSpawnPoint;
    [SerializeField, Min(0f)] private float openingDuration = 0.45f;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openedSprite;

    private BoxCollider2D interactionCollider;
    private SpriteRenderer spriteRenderer;
    private Weapon pendingPrefab;
    private float openingRemaining;

    public WeaponChestState State { get; private set; }
    public bool CanOpen => isActiveAndEnabled && State == WeaponChestState.Closed && interactionCollider.enabled;

    private void Awake()
    {
        interactionCollider = GetComponent<BoxCollider2D>();
        interactionCollider.isTrigger = true;
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (closedSprite != null) spriteRenderer.sprite = closedSprite;
    }

    private void Update()
    {
        if (State != WeaponChestState.Opening) return;
        openingRemaining -= Time.deltaTime;
        if (openingRemaining <= 0f) CompleteOpening();
    }

    private void OnEnable()
    {
        if (State == WeaponChestState.Closed) return;
        float progress = State == WeaponChestState.Opened ? 1f :
            Mathf.Clamp01(1f - openingRemaining / Mathf.Max(0.0001f, openingDuration));
        PlayAnimation("Chest_Open", progress);
        if (State == WeaponChestState.Opened && openedSprite != null) spriteRenderer.sprite = openedSprite;
    }

    public bool TryOpen(Player player)
    {
        if (!CanOpen || player == null || player.Health.IsDead) return false;
        Collider2D playerCollider = player.GetComponent<Collider2D>();
        if (playerCollider == null || !interactionCollider.Distance(playerCollider).isOverlapped) return false;
        if (lootTable == null || !lootTable.TryRoll(out WeaponData reward))
        {
            Debug.LogWarning("Chest cannot open: assign a loot table with eligible weapons and positive rarity weights.", this);
            return false;
        }

        pendingPrefab = reward.WeaponPrefab;
        State = WeaponChestState.Opening;
        openingRemaining = float.IsNaN(openingDuration) || float.IsInfinity(openingDuration) ? 0f : Mathf.Max(0f, openingDuration);
        PlayAnimation("Chest_Open", 0f);
        return openingRemaining <= 0f ? CompleteOpening() : true;
    }

    private bool CompleteOpening()
    {
        Weapon spawned = null;
        try
        {
            if (!WeaponLootTable.IsUsableWeapon(pendingPrefab))
                throw new InvalidOperationException("The selected weapon, pickup collider or spell is no longer usable.");
            Vector3 position = rewardSpawnPoint != null ? rewardSpawnPoint.position : transform.position + Vector3.up * 0.5f;
            spawned = Instantiate(pendingPrefab, position, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(spawned.gameObject, gameObject.scene);
            if (!spawned.CanBePickedUp)
                throw new InvalidOperationException("The selected weapon is not an active pickup.");
            State = WeaponChestState.Opened;
            pendingPrefab = null;
            if (openedSprite != null) spriteRenderer.sprite = openedSprite;
            return true;
        }
        catch (Exception error)
        {
            if (spawned != null) Destroy(spawned.gameObject);
            pendingPrefab = null;
            State = WeaponChestState.Closed;
            PlayAnimation("Chest_Closed", 0f);
            if (closedSprite != null) spriteRenderer.sprite = closedSprite;
            Debug.LogError("Chest reward failed: " + error.Message, this);
            return false;
        }
    }

    private void PlayAnimation(string state, float progress)
    {
        if (TryGetComponent(out Animator animator) && animator.isActiveAndEnabled &&
            animator.runtimeAnimatorController != null && animator.HasState(0, Animator.StringToHash(state)))
            animator.Play(state, 0, progress);
    }
}
