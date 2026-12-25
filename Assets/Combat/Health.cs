using System;
using UnityEngine;

public sealed class Health : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxHealth = 5;

    private HealthPool pool;

    public int MaxHealth => pool != null ? pool.MaxHealth : maxHealth;
    public int CurrentHealth => pool != null ? pool.CurrentHealth : maxHealth;
    public bool IsDead => pool != null && pool.IsDead;

    public event Action<int, int> Changed;
    public event Action Died;

    private void Awake()
    {
        InitializePool(Mathf.Max(1, maxHealth), Mathf.Max(1, maxHealth));
    }

    private void InitializePool(int maximum, int current)
    {
        pool = new HealthPool(maximum);
        pool.TakeDamage(maximum - current);
        pool.Changed += (current, maximum) => Changed?.Invoke(current, maximum);
        pool.Died += () => Died?.Invoke();
    }

    public void Restore(int current, int maximum)
    {
        if (maximum < 1 || current < 1 || current > maximum)
            throw new ArgumentOutOfRangeException(nameof(current), "Only living, valid health can be transferred.");
        maxHealth = maximum;
        InitializePool(maximum, current);
        Changed?.Invoke(pool.CurrentHealth, pool.MaxHealth);
    }

    private void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
    }

    public void TakeDamage(int amount)
    {
        pool.TakeDamage(amount);
    }
}
