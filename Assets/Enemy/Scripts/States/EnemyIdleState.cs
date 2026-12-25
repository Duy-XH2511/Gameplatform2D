using UnityEngine;

public class EnemyIdleState : EnemyState
{
    public EnemyIdleState(Enemy enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {

    }

    public override void Enter()
    {
        base.Enter();

        Debug.Log("ENEMY ENTER IDLE");

        enemy.StopMovement();
        if (enemy.IsHitStunned && enemy.Animator.runtimeAnimatorController != null &&
            enemy.Animator.HasState(0, Animator.StringToHash("Enemy_Hit")))
        {
            enemy.PlayAnimation("Enemy_Hit", 0f);
        }
        else if (enemy.Animator.runtimeAnimatorController != null &&
            enemy.Animator.HasState(0, Animator.StringToHash("Enemy_Idle")))
        {
            enemy.PlayAnimation("Enemy_Idle", 0f);
        }
    }

    public override void Update()
    {
        base.Update();
    }

    public override void Exit()
    {
        base.Exit();
    }
}
