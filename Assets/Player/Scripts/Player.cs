using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Health))]
public class Player : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField, Min(0f), Tooltip("Horizontal acceleration in units/s². Zero keeps instant movement.")]
    private float moveAcceleration;
    [SerializeField, Min(0f), Tooltip("Horizontal braking in units/s². Zero uses Move Acceleration.")]
    private float moveDeceleration;

    [Header("Jump")]
    [SerializeField] private float jumpForce = 10f;
    [SerializeField] private int maxJumpCount = 2;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Dash")]
    [SerializeField] private float dashSpeed = 15f;
    [SerializeField] private float dashDuration = 0.2f;
    [SerializeField] private float dashCooldown = 0.5f;

    [Header("Combat")]
    [SerializeField] private Weapon startingWeaponPrefab;
    [SerializeField] private Transform weaponHolder;
    [SerializeField] private Vector2 heldWeaponOffset = new Vector2(1.1f, 0.1f);
    [SerializeField] private Vector2 spellSpawnOffset = new Vector2(0.65f, 0.1f);

    private Weapon equippedWeapon;
    private bool restoredFromPreviousLevel;
    private readonly List<Collider2D> pickupOverlaps = new List<Collider2D>();
    private int pendingSkill = -1;
    private float pendingSkillExpiresAt;
    public bool HasWeapon => equippedWeapon != null && equippedWeapon.isActiveAndEnabled && equippedWeapon.Owner == this;
    public Weapon EquippedWeapon => HasWeapon ? equippedWeapon : null;
    public float SpellCooldownRemaining => HasWeapon ? equippedWeapon.GetCooldownRemaining(0) : 0f;
    public bool CanCastSpell => CanUseSkill(0);
    public bool IsCasting => HasWeapon && equippedWeapon.IsCasting;


    public Rigidbody2D Rb { get; private set; }
    public Animator Animator { get; private set; }
    public Health Health { get; private set; }

    // Input
    public Vector2 MoveInput { get; private set; }
    public bool JumpPressed { get; private set; }
    public int JumpCount { get; set; }
    public float NormalGravityScale { get; private set; }
    public bool DashPressed { get; private set; }
    private float dashCooldownTimer;

    // State Machine
    public PlayerStateMachine StateMachine { get; private set; }

    public PlayerIdleState IdleState { get; private set; }
    public PlayerMoveState MoveState { get; private set; }
    public PlayerJumpState JumpState { get; private set; }
    public PlayerDashState DashState { get; private set; }
    public PlayerFallState FallState { get; private set; }
    public PlayerCombatState CombatState { get; private set; }


    public float MoveSpeed => moveSpeed;
    public float JumpForce => jumpForce;
    public int MaxJumpCount => maxJumpCount;
    public float DashSpeed => dashSpeed;
    public float DashDuration => dashDuration;
    public bool CanDash => dashCooldownTimer <= 0f;

    private void Awake()
    {
        Rb = GetComponent<Rigidbody2D>();
        Animator = GetComponent<Animator>();
        Health = GetComponent<Health>();

        NormalGravityScale = Rb.gravityScale;
        StateMachine = new PlayerStateMachine();

        IdleState = new PlayerIdleState(this, StateMachine);
        MoveState = new PlayerMoveState(this, StateMachine);
        JumpState = new PlayerJumpState(this, StateMachine);
        DashState = new PlayerDashState(this, StateMachine);
        FallState = new PlayerFallState(this, StateMachine);
        CombatState = new PlayerCombatState(this, StateMachine);
        Health.Died += HandleDeath;
    }

    private void Start()
    {
        StateMachine.Initialize(IdleState);
        if (!restoredFromPreviousLevel && startingWeaponPrefab != null)
            EquipWeapon(Instantiate(startingWeaponPrefab));
    }

    private void Update()
    {
        if (Health.IsDead)
        {
            pendingSkill = -1;
            Rb.linearVelocity = new Vector2(0f, Rb.linearVelocity.y);
            return;
        }

        if (dashCooldownTimer > 0f)
        {
            dashCooldownTimer -= Time.deltaTime;
        }

        if (pendingSkill >= 0)
        {
            if (Time.time > pendingSkillExpiresAt)
                pendingSkill = -1;
            else
                TryUseSkill(pendingSkill);
        }
        StateMachine.CurrentState?.Update();
    }

    private void FixedUpdate()
    {
        var currentState = StateMachine.CurrentState;
        if (CombatState.LocksMovement)
        {
            CombatState.HoldPosition();
            return;
        }

        if (moveAcceleration <= 0f || currentState == null || currentState == DashState || Health.IsDead)
            return;

        Vector2 velocity = Rb.linearVelocity;
        float targetSpeed = MoveInput.x * moveSpeed;
        float braking = moveDeceleration > 0f ? moveDeceleration : moveAcceleration;
        float rate = targetSpeed == 0f || Mathf.Abs(velocity.x) > moveSpeed ? braking : moveAcceleration;
        velocity.x = Mathf.MoveTowards(velocity.x, targetSpeed, rate * Time.fixedDeltaTime);
        Rb.linearVelocity = velocity;
    }

    internal void SetInstantHorizontalMovement(float input)
    {
        if (moveAcceleration <= 0f)
            Rb.linearVelocity = new Vector2(input * moveSpeed, Rb.linearVelocity.y);
    }

    public void OnAttack(InputAction.CallbackContext context)
    {
        QueueSkill(context, 0);
    }

    public void OnSecondaryAttack(InputAction.CallbackContext context) => QueueSkill(context, 1);

    private void QueueSkill(InputAction.CallbackContext context, int slot)
    {
        if (context.performed && pendingSkill < 0 && HasWeapon && !Health.IsDead &&
            StateMachine.CurrentState != DashState &&
            (CanUseSkill(slot) || equippedWeapon.GetSkill(slot)?.Kind == WeaponSkillKind.Melee))
        {
            pendingSkill = slot;
            pendingSkillExpiresAt = Time.time + 0.15f;
        }
    }

    public bool CanUseSkill(int slot) => HasWeapon && !Health.IsDead && StateMachine.CurrentState != DashState &&
        StateMachine.CurrentState != CombatState && equippedWeapon.CanUseSkill(slot);

    public void OnPickWeapon(InputAction.CallbackContext context)
    {
        if (context.performed)
            TryInteract();
    }

    public bool TryInteract()
    {
        if (Health.IsDead) return false;
        Rb.Overlap(new ContactFilter2D { useTriggers = true }, pickupOverlaps);
        WeaponChest nearestChest = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (Collider2D overlap in pickupOverlaps)
        {
            WeaponChest chest = overlap.GetComponentInParent<WeaponChest>();
            if (chest == null || !chest.CanOpen) continue;
            float distance = (chest.transform.position - transform.position).sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestChest = chest;
                nearestDistance = distance;
            }
        }
        return nearestChest != null ? nearestChest.TryOpen(this) : TryPickWeapon();
    }

    public bool TryPickWeapon()
    {
        if (Health.IsDead)
            return false;

        Rb.Overlap(new ContactFilter2D { useTriggers = true }, pickupOverlaps);
        Weapon nearestWeapon = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (Collider2D overlap in pickupOverlaps)
        {
            Weapon weapon = overlap.GetComponentInParent<Weapon>();
            if (weapon == null || !weapon.CanBePickedUp)
                continue;

            float distance = (weapon.transform.position - transform.position).sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestWeapon = weapon;
                nearestDistance = distance;
            }
        }

        return nearestWeapon != null && EquipWeapon(nearestWeapon);
    }

    public bool TryEnterCombat() => TryUseSkill(0);

    public bool TryUseSkill(int slot)
    {
        if (!CanUseSkill(slot) || StateMachine.CurrentState == null)
            return false;

        Flip(MoveInput.x);
        Vector3 offset = new Vector3(spellSpawnOffset.x * FacingDirection, spellSpawnOffset.y, 0f);
        if (!equippedWeapon.TryUseSkill(slot, offset)) return false;
        pendingSkill = -1;
        // Melee animates the held weapon while locomotion keeps running, jumping and turning.
        if (equippedWeapon.GetSkill(slot).Kind != WeaponSkillKind.Melee)
            StateMachine.changeState(CombatState);
        return true;
    }

    public bool EquipWeapon(Weapon weapon)
    {
        if (weapon == null || Health.IsDead || !weapon.EquipTo(this, weaponHolder != null ? weaponHolder : transform, heldWeaponOffset))
            return false;

        if (equippedWeapon != null && equippedWeapon != weapon)
        {
            equippedWeapon.Drop();
            if (StateMachine.CurrentState == CombatState) CombatState.ReturnToMovement();
        }
        equippedWeapon = weapon;
        pendingSkill = -1;
        return true;
    }

    public void RestoreProgress(int currentHealth, int maximumHealth, Weapon weapon)
    {
        Health.Restore(currentHealth, maximumHealth);
        restoredFromPreviousLevel = true;
        if (weapon != null && !EquipWeapon(weapon))
            throw new System.InvalidOperationException("Could not restore the carried weapon.");
    }

    public void UnequipWeapon()
    {
        if (equippedWeapon != null)
            equippedWeapon.Drop();
        if (StateMachine.CurrentState == CombatState) CombatState.ReturnToMovement();
        equippedWeapon = null;
        pendingSkill = -1;
    }

    public bool TryCastSpell() => TryUseSkill(0);

    private void OnDisable()
    {
        pendingSkill = -1;
        EquippedWeapon?.CancelCast();
        CombatState?.RestoreGravity();
    }

    private void HandleDeath()
    {
        pendingSkill = -1;
        JumpPressed = false;
        DashPressed = false;
        EquippedWeapon?.CancelCast();
        // Exiting DashState restores gravity even when death interrupts the dash.
        StateMachine.changeState(new PlayerState(this, StateMachine));
        Rb.gravityScale = NormalGravityScale;
        Rb.linearVelocity = Vector2.zero;
        Animator.enabled = false;
    }

    private void OnDestroy()
    {
        if (Health != null)
            Health.Died -= HandleDeath;
    }

    // Nhận A/D từ Player Input
    public void OnMove(InputAction.CallbackContext context)
    {
        MoveInput = context.ReadValue<Vector2>();
    }

    // Nhận Space từ Player Input
    public void OnJump(InputAction.CallbackContext context)
    {
        if (context.performed && !CombatState.LocksMovement)
            JumpPressed = true;
    }

    public void ConsumeJumpInput()
    {
        JumpPressed = false;
    }
    public bool IsGrounded()
    {
        bool grounded = Physics2D.OverlapCircle(groundCheck.position,groundCheckRadius,groundLayer);

        return grounded;
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null)
            return;

        Gizmos.DrawWireSphere(groundCheck.position,groundCheckRadius);
    }
    public int FacingDirection { get; private set; } = 1;

    public void Flip(float xInput)
    {
        if (xInput > 0 && FacingDirection == -1)
        {
            FacingDirection = 1;
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x),transform.localScale.y,transform.localScale.z);
        }
        else if (xInput < 0 && FacingDirection == 1)
        {
            FacingDirection = -1;
            transform.localScale = new Vector3(-Mathf.Abs(transform.localScale.x),transform.localScale.y,transform.localScale.z);
        }
    }
    public void ResetJumpCount()
    {
        JumpCount = 0;
    }
    public void OnDash(InputAction.CallbackContext context)
    {
        if (context.performed && CanDash && !CombatState.LocksMovement)
        {
            DashPressed = true;
        }
    }
    public void ConsumeDashInput()
    {
        DashPressed = false;
    }
    public void StartDashCooldown()
    {
        dashCooldownTimer = dashCooldown;
    }
}
