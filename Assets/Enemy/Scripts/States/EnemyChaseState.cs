using UnityEngine;

public class EnemyChaseState : EnemyState
{
    public EnemyChaseState(Enemy enemy, EnemyStateMachine stateMachine)
        : base(enemy, stateMachine)
    {
    }

    public override void Enter()
    {
        enemy.PlayAnimation("Enemy_Walk");
    }

    public override void Update()
    {
        if (enemy.TryStartGuard()) return;

        if (enemy.IsPlayerInAttackRange())
        {
            if (enemy.CanAttack)
                stateMachine.ChangeState(enemy.AttackState);
            else
                enemy.StopMovement();

            return;
        }

        if (!enemy.CanSeePlayer())
        {
            enemy.StopMovement();
            stateMachine.ChangeState(enemy.PatrolState);
            return;
        }

        enemy.MoveTowardsPlayer();
    }
}
