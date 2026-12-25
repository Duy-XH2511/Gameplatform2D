using UnityEngine;

public class PlayerCombatState : PlayerState
{
    private Weapon castingWeapon;
    private float? gravityScaleBeforeCast;
    public bool LocksMovement => castingWeapon != null && castingWeapon.LocksMovement;

    public PlayerCombatState(Player player, PlayerStateMachine stateMachine) : base(player, stateMachine) { }

    public override void Enter()
    {
        castingWeapon = player.EquippedWeapon;
        if (LocksMovement)
        {
            HoldPosition();
            player.ConsumeJumpInput();
            player.ConsumeDashInput();
            if (player.IsGrounded())
                player.Animator.CrossFade("Player_Idle", 0.1f);
        }
    }

    public override void Update()
    {
        if (!player.HasWeapon || player.EquippedWeapon != castingWeapon || !castingWeapon.IsCasting)
        {
            ReturnToMovement();
            return;
        }

        if (LocksMovement) return;

        float xInput = player.MoveInput.x;
        player.Flip(xInput);
        player.SetInstantHorizontalMovement(xInput);
    }

    public override void Exit()
    {
        RestoreGravity();
        if (castingWeapon != null) castingWeapon.CancelCast();
        castingWeapon = null;
    }

    internal void HoldPosition()
    {
        if (!gravityScaleBeforeCast.HasValue && !player.IsGrounded())
        {
            gravityScaleBeforeCast = player.Rb.gravityScale;
            player.Rb.gravityScale = 0f;
        }

        if (gravityScaleBeforeCast.HasValue)
            player.Rb.linearVelocity = Vector2.zero;
        else
            player.Rb.linearVelocityX = 0f;
    }

    internal void RestoreGravity()
    {
        if (!gravityScaleBeforeCast.HasValue) return;

        player.Rb.gravityScale = gravityScaleBeforeCast.Value;
        gravityScaleBeforeCast = null;
    }

    public void ReturnToMovement()
    {
        if (player.IsGrounded())
        {
            player.ResetJumpCount();
            stateMachine.changeState(Mathf.Abs(player.MoveInput.x) > 0.01f ? player.MoveState : player.IdleState);
        }
        else
        {
            // FallState preserves upward velocity without granting another jump.
            stateMachine.changeState(player.FallState);
        }
    }
}
