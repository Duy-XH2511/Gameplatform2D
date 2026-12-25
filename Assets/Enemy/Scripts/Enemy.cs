using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator), typeof(Collider2D))]
[RequireComponent(typeof(Health))]
public class Enemy : MonoBehaviour
{
    private const float DamageFlashDuration = 0.12f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private bool isFlying;
    [Tooltip("Optional world-space limits for the enemy root. Equal values disable the limits.")]
    [SerializeField] private Vector2 movementBounds;

    [Header("Detection")]
    [Tooltip("How far the detection ray extends beyond the body collider in the facing direction.")]
    [SerializeField, Min(0f)] private float detectionRange = 5f;
    [Tooltip("Detect in every direction and become alert when damaged. Disabled for the original ground enemy.")]
    [SerializeField] private bool radialDetection;

    [Header("Collision Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Transform wallCheck;
    [FormerlySerializedAs("groundCheckDistance")]
    [SerializeField] private float groundCheckRadius = 0.15f;
    [SerializeField] private float wallCheckDistance = 0.3f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private bool spriteFacesLeft;

    [Header("Attack")]
    [Tooltip("Horizontal reach beyond either side of the body collider.")]
    [SerializeField, Min(0f)] private float attackRange = 1f;
    [Tooltip("Maximum vertical gap between the Enemy and Player colliders.")]
    [SerializeField, Min(0f)] private float attackVerticalTolerance = 1f;
    [SerializeField, Min(0f)] private float attackWindup = 0.25f;
    [SerializeField, Min(0f)] private float attackDuration = 0.6f;
    [SerializeField, Min(0f)] private float attackCooldown = 1f;
    [SerializeField, Min(1)] private int attackDamage = 1;
    [Tooltip("Optional directional melee box. Zero size retains the normal enemy's body-based reach.")]
    [SerializeField] private Vector2 attackBoxSize;
    [SerializeField] private Vector2 attackBoxOffset;
    [SerializeField, Min(0f)] private float hitStunDuration = 0.2f;

    [Header("Ranged Attack (optional)")]
    [SerializeField] private EnemyProjectile projectilePrefab;

    [Header("Shield (optional)")]
    [SerializeField] private bool canGuard;
    [SerializeField, Min(0.1f)] private float guardDuration = 0.8f;
    [SerializeField, Min(0.1f)] private float guardCooldown = 2.2f;

    [Header("Death")]
    [Tooltip("Name of the death state in the Animator's base layer.")]
    [SerializeField] private string deathAnimationState = "Enemy_Death";
    [Tooltip("Seconds before the enemy disappears. Set this to the death animation's duration.")]
    [SerializeField, Min(0f)] private float deathDuration = 1f;

    private float nextAttackTime;
    private float hitStunRemaining;
    private float damageFlashUntil;
    private Color spriteColorBeforeFlash;
    private Health playerHealth;
    private float alertedUntil;
    private float nextGuardTime;
    private Vector2 attackAim;
    private readonly List<RaycastHit2D> detectionHits = new();

    public Rigidbody2D Rb { get; private set; }
    public Animator Animator { get; private set; }
    public Health Health { get; private set; }

    public Transform Player { get; private set; }

    public float MoveSpeed => moveSpeed;
    public float DetectionRange => detectionRange;
    public float AttackWindup => attackWindup;
    public float AttackDuration => attackDuration;
    public bool CanAttack => Time.time >= nextAttackTime;
    public bool IsHitStunned => hitStunRemaining > 0f;
    public bool IsGuarding => !Health.IsDead && !IsHitStunned && StateMachine.CurrentState == GuardState;
    public float GuardDuration => guardDuration;

    public Bounds AttackBounds => GetAttackBounds();
    public int AttackFacingDirection
    {
        get
        {
            if (Application.isPlaying) return FacingDirection;
            var renderer = spriteRenderer != null ? spriteRenderer : GetComponentInChildren<SpriteRenderer>();
            return renderer != null && renderer.flipX != spriteFacesLeft ? -1 : 1;
        }
    }



    // Cho các hiệu ứng đánh trúng hoặc âm thanh sử dụng về sau.
    public event System.Action<Transform> AttackHit;

    public int FacingDirection { get; private set; } = 1;
    public SpriteRenderer Sr { get; private set; }
    private Collider2D bodyCollider;
    private float groundCheckOffsetX;
    private float wallCheckOffsetX;


    // State Machine
    public EnemyStateMachine StateMachine { get; private set; }

    public EnemyIdleState IdleState { get; private set; }
    public EnemyPatrolState PatrolState { get; private set; }
    public EnemyChaseState ChaseState { get; private set; }
    public EnemyAttackState AttackState { get; private set; }
    public EnemyGuardState GuardState { get; private set; }

    private void Awake()
    {
        Rb = GetComponent<Rigidbody2D>();
        Animator = GetComponent<Animator>();
        Health = GetComponent<Health>();
        Health.Died += HandleDeath;
        bodyCollider = GetComponent<Collider2D>();
        if (isFlying) Rb.gravityScale = 0f;
        Sr = spriteRenderer != null ? spriteRenderer : GetComponentInChildren<SpriteRenderer>();
        if (Sr != null) Sr.flipX = spriteFacesLeft;

        if (groundCheck != null)
            groundCheckOffsetX = Mathf.Abs(groundCheck.localPosition.x - bodyCollider.offset.x);

        if (wallCheck != null)
            wallCheckOffsetX = Mathf.Abs(wallCheck.localPosition.x - bodyCollider.offset.x);

        StateMachine = new EnemyStateMachine();

        IdleState = new EnemyIdleState(this, StateMachine);
        PatrolState = new EnemyPatrolState(this, StateMachine);
        ChaseState = new EnemyChaseState(this, StateMachine);
        AttackState = new EnemyAttackState(this, StateMachine);
        GuardState = new EnemyGuardState(this, StateMachine);
    }

    private void Start()
    {
        if (Health.IsDead)
            return;

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
        {
            Player = playerObject.transform;
            playerHealth = playerObject.GetComponent<Health>();
        }

        StateMachine.Initialize(hitStunRemaining > 0f ? IdleState : PatrolState);
    }

    private void Update()
    {
        if (damageFlashUntil > 0f && Time.time >= damageFlashUntil)
            ClearDamageFlash();
    }

    private void FixedUpdate()
    {
        if (Health.IsDead)
            return;

        if (hitStunRemaining > 0f)
        {
            StopMovement();
            hitStunRemaining -= Time.fixedDeltaTime;
            if (hitStunRemaining <= 0f)
                StateMachine.ChangeState(CanSeePlayer() ? ChaseState : PatrolState);
            return;
        }

        StateMachine.CurrentState?.Update();
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0 || Health.IsDead)
            return;

        Health.TakeDamage(amount);
        FlashDamage();
        if (Health.IsDead)
            return;

        if (radialDetection) alertedUntil = Time.time + 3f;
        hitStunRemaining = hitStunDuration;
        StopMovement();
        if (hitStunRemaining > 0f && StateMachine.CurrentState != null && StateMachine.CurrentState != IdleState)
            StateMachine.ChangeState(IdleState);
    }

    public void TakeDamage(int amount, Vector2 sourcePosition)
    {
        if (IsGuarding && (sourcePosition.x - GetBodyBounds().center.x) * FacingDirection > 0.05f)
            return;
        TakeDamage(amount);
    }

    private void FlashDamage()
    {
        if (!isActiveAndEnabled || Sr == null)
            return;

        if (damageFlashUntil == 0f)
            spriteColorBeforeFlash = Sr.color;

        Color damageTint = new Color(1f, 0.1f, 0.1f, spriteColorBeforeFlash.a);
        Sr.color = Color.Lerp(spriteColorBeforeFlash, damageTint, 0.8f);
        damageFlashUntil = Time.time + DamageFlashDuration;
    }

    private void ClearDamageFlash()
    {
        if (damageFlashUntil == 0f)
            return;

        damageFlashUntil = 0f;
        if (Sr != null)
            Sr.color = spriteColorBeforeFlash;
    }

    private void OnDisable()
    {
        ClearDamageFlash();
    }

    private void HandleDeath()
    {
        Rb.linearVelocity = Vector2.zero;
        Rb.simulated = false;
        bodyCollider.enabled = false;

        if (Animator.runtimeAnimatorController != null &&
            !string.IsNullOrEmpty(deathAnimationState) &&
            Animator.HasState(0, Animator.StringToHash(deathAnimationState)))
        {
            Animator.Play(deathAnimationState, 0, 0f);
        }

        Destroy(gameObject, Mathf.Max(0f, deathDuration));
    }

    private void OnDestroy()
    {
        if (Health != null)
            Health.Died -= HandleDeath;
    }

    public bool CanSeePlayer()
    {
        if (detectionRange <= 0f || Player == null || (playerHealth != null && playerHealth.IsDead))
            return false;

        Bounds bodyBounds = GetBodyBounds();
        if (radialDetection)
        {
            Vector2 target = GetPlayerPosition();
            float reach = detectionRange + bodyBounds.extents.x;
            return ((target - (Vector2)bodyBounds.center).sqrMagnitude <= reach * reach || Time.time < alertedUntil) &&
                Physics2D.Linecast(bodyBounds.center, target, groundLayer).collider == null;
        }
        Vector2 direction = Vector2.right * FacingDirection;
        var filter = new ContactFilter2D { useTriggers = false };
        int hitCount = Physics2D.Raycast(bodyBounds.center, direction, filter, detectionHits, bodyBounds.extents.x + detectionRange);
        for (int i = 0; i < hitCount; i++)
        {
            if (detectionHits[i].collider.transform.IsChildOf(Player))
                return true;
        }

        return false;
    }

    private Bounds GetBodyBounds()
    {
        Collider2D collider = bodyCollider != null ? bodyCollider : GetComponent<Collider2D>();
        return collider != null && collider.isActiveAndEnabled
            ? collider.bounds
            : new Bounds(transform.position, Vector3.zero);
    }

    public void Flip(float direction)
    {
        int newFacingDirection = FacingDirection;

        if (direction > 0)
            newFacingDirection = 1;
        else if (direction < 0)
            newFacingDirection = -1;

        if (newFacingDirection == FacingDirection)
            return;

        FacingDirection = newFacingDirection;
        Sr.flipX = (FacingDirection == -1) != spriteFacesLeft;
        UpdateCheckPositions();
    }

    public bool CanMoveInDirection(int direction)
    {
        float nextX = Rb.position.x + direction * moveSpeed * Time.fixedDeltaTime;
        if (movementBounds.x < movementBounds.y && (nextX < movementBounds.x || nextX > movementBounds.y))
            return false;

        if (isFlying)
        {
            Bounds bounds = GetBodyBounds();
            return !Physics2D.Raycast(bounds.center, Vector2.right * direction,
                bounds.extents.x + wallCheckDistance, groundLayer);
        }
        if (groundCheck == null || !Physics2D.OverlapCircle(
                GetCheckPosition(groundCheck, groundCheckOffsetX, direction), groundCheckRadius, groundLayer))
            return false;

        if (wallCheck == null)
            return true;

        return !Physics2D.Raycast(GetCheckPosition(wallCheck, wallCheckOffsetX, direction),
            Vector2.right * direction, wallCheckDistance, groundLayer);
    }

    private Vector3 GetCheckPosition(Transform check, float offsetX, int direction)
    {
        Vector3 position = check.localPosition;
        position.x = bodyCollider.offset.x + offsetX * direction;
        return check.parent != null ? check.parent.TransformPoint(position) : position;
    }

    private void UpdateCheckPositions()
    {
        if (groundCheck != null)
            groundCheck.position = GetCheckPosition(groundCheck, groundCheckOffsetX, FacingDirection);

        if (wallCheck != null)
            wallCheck.position = GetCheckPosition(wallCheck, wallCheckOffsetX, FacingDirection);
    }
    private void OnDrawGizmosSelected()
    {
        Color originalColor = Gizmos.color;
        Bounds bodyBounds = GetBodyBounds();
        Gizmos.color = Color.cyan;
        if (detectionRange > 0f)
            Gizmos.DrawLine(bodyBounds.center, bodyBounds.center + Vector3.right * FacingDirection * (bodyBounds.extents.x + detectionRange));

        Gizmos.color = Color.red;
        Bounds attackBounds = GetAttackBounds();
        Gizmos.DrawWireCube(attackBounds.center, attackBounds.size);
        Gizmos.color = originalColor;

        if (groundCheck != null)
        {
            Gizmos.DrawWireSphere(groundCheck.position,groundCheckRadius);
        }

        if (wallCheck != null)
        {
            Gizmos.DrawLine(
                wallCheck.position,
                wallCheck.position + Vector3.right * FacingDirection * wallCheckDistance
            );
        }
    }
    public void StopMovement()
    {
        Rb.linearVelocity = isFlying ? Vector2.zero : new Vector2(0f, Rb.linearVelocity.y);
    }

    public void MoveTowardsPlayer()
    {
        Vector2 offset = GetPlayerPosition() - (Vector2)GetBodyBounds().center;
        Flip(offset.x);
        if (isFlying)
            Rb.linearVelocity = offset.normalized * moveSpeed;
        else if (CanMoveInDirection(FacingDirection))
            Rb.linearVelocity = new Vector2(FacingDirection * moveSpeed, Rb.linearVelocity.y);
        else
            StopMovement();
    }

    private Vector2 GetPlayerPosition() => Player != null && Player.TryGetComponent(out Collider2D collider)
        ? (Vector2)collider.bounds.center : Player != null ? (Vector2)Player.position : Rb.position;

    public bool TryStartGuard()
    {
        if (!canGuard || Health.IsDead || IsHitStunned || Time.time < nextGuardTime || !CanSeePlayer())
            return false;
        Flip(Player.position.x - transform.position.x);
        nextGuardTime = Time.time + guardDuration + guardCooldown;
        StateMachine.ChangeState(GuardState);
        return true;
    }

    public void PlayAnimation(string stateName, float transitionDuration = 0.1f)
    {
        if (Animator.runtimeAnimatorController != null)
            Animator.CrossFade(stateName, transitionDuration);
    }

    private Bounds GetAttackBounds()
    {
        if (attackBoxSize.x > 0f && attackBoxSize.y > 0f)
        {
            Vector3 centre = transform.TransformPoint(new Vector3(attackBoxOffset.x * AttackFacingDirection, attackBoxOffset.y, 0f));
            Vector3 scale = transform.lossyScale;
            return new Bounds(centre, new Vector3(attackBoxSize.x * Mathf.Abs(scale.x), attackBoxSize.y * Mathf.Abs(scale.y), 0f));
        }
        Bounds bounds = GetBodyBounds();
        bounds.Expand(new Vector3(2f * attackRange, 2f * attackVerticalTolerance, 0f));
        return bounds;
    }

    public bool IsPlayerInAttackRange()
    {
        if (Player == null || (playerHealth != null && playerHealth.IsDead))
            return false;

        Bounds attackBounds = GetAttackBounds();
        Bounds playerBounds = Player.TryGetComponent(out Collider2D playerCollider) && playerCollider.enabled
            ? playerCollider.bounds
            : new Bounds(Player.position, Vector3.zero);
        Vector3 offset = playerBounds.center - attackBounds.center;
        return Mathf.Abs(offset.x) <= attackBounds.extents.x + playerBounds.extents.x &&
               Mathf.Abs(offset.y) <= attackBounds.extents.y + playerBounds.extents.y &&
               (projectilePrefab == null || Physics2D.Linecast(GetBodyBounds().center, playerBounds.center, groundLayer).collider == null);
    }

    public void StartAttackCooldown()
    {
        nextAttackTime = Time.time + attackCooldown;
        attackAim = GetPlayerPosition();
    }

    public void TryAttackHit()
    {
        if (Health.IsDead || hitStunRemaining > 0f || !IsPlayerInAttackRange() || playerHealth == null)
            return;

        if (projectilePrefab != null)
        {
            Vector2 origin = GetBodyBounds().center;
            EnemyProjectile projectile = Instantiate(projectilePrefab, origin, Quaternion.identity);
            projectile.Launch(attackAim - origin, playerHealth, attackDamage);
        }
        else
            playerHealth.TakeDamage(Mathf.Max(1, attackDamage));
        AttackHit?.Invoke(Player);
    }
}
