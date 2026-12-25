using UnityEngine;

public class EnemyPatrolState : EnemyState
{
    public EnemyPatrolState(Enemy enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {

    }

    public override void Enter()
    {
        base.Enter();

        Debug.Log("ENEMY ENTER PATROL");

        enemy.PlayAnimation("Enemy_Walk");
    }

    public override void Update()
    {
        base.Update();

        if (enemy.CanSeePlayer())
        {
            enemy.StopMovement();
            stateMachine.ChangeState(enemy.ChaseState);
            return;
        }

        int direction = enemy.FacingDirection;
        if (!enemy.CanMoveInDirection(direction))
        {
            enemy.StopMovement();
            if (enemy.CanMoveInDirection(-direction))
                enemy.Flip(-direction);

            return;
        }

        enemy.Rb.linearVelocity = new Vector2(direction * enemy.MoveSpeed, enemy.Rb.linearVelocity.y);
    }

    public override void Exit()
    {
        base.Exit();
    }
}
