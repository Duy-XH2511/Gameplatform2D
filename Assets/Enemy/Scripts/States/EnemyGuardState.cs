using UnityEngine;

public sealed class EnemyGuardState : EnemyState
{
    private float elapsed;

    public EnemyGuardState(Enemy enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine) { }

    public override void Enter()
    {
        elapsed = 0f;
        enemy.StopMovement();
        enemy.PlayAnimation("Enemy_Shield", 0f);
    }

    public override void Update()
    {
        enemy.StopMovement();
        elapsed += Time.fixedDeltaTime;
        if (elapsed >= enemy.GuardDuration)
            stateMachine.ChangeState(enemy.CanSeePlayer() ? enemy.ChaseState : enemy.PatrolState);
    }
}
