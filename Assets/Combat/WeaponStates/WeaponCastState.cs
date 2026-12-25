using UnityEngine;

public sealed class WeaponCastState : WeaponState
{
    private float duration;
    private float endsAt;
    public float RemainingTime { get; private set; }

    public WeaponCastState(Weapon weapon, WeaponStateMachine stateMachine) : base(weapon, stateMachine) { }

    public void SetDuration(float castDuration)
    {
        duration = Mathf.Max(0f, castDuration);
    }

    public override void Enter()
    {
        RemainingTime = duration;
        endsAt = Time.time + duration;
        weapon.PlayAnimation(weapon.CastAnimationName);
    }

    public override void Update()
    {
        weapon.UpdateSkill();
        RemainingTime = Mathf.Max(0f, endsAt - Time.time);
        if (RemainingTime <= 0f)
            stateMachine.ChangeState(weapon.IdleState);
    }

    public override void Exit() => weapon.ClearSkill();
}
