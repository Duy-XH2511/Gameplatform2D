using System;

public sealed class WeaponSkillCooldowns
{
    private readonly float[] remaining = new float[2];
    private float castingRemaining;

    public bool CanUse(int slot) => slot >= 0 && slot < 2 && castingRemaining <= 0f && remaining[slot] <= 0f;
    public float GetRemaining(int slot) => slot >= 0 && slot < 2 ? remaining[slot] : 0f;

    public bool TryStart(int slot, float cooldown, float castDuration)
    {
        if (!CanUse(slot)) return false;
        remaining[slot] = Math.Max(0f, cooldown);
        castingRemaining = Math.Max(0.01f, castDuration);
        return true;
    }

    public void CancelCast() => castingRemaining = 0f;

    public void Tick(float deltaTime)
    {
        float elapsed = Math.Max(0f, deltaTime);
        castingRemaining = Math.Max(0f, castingRemaining - elapsed);
        for (int slot = 0; slot < remaining.Length; slot++)
            remaining[slot] = Math.Max(0f, remaining[slot] - elapsed);
    }
}
