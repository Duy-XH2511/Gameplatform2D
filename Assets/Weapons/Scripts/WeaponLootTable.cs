using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "WeaponLootTable", menuName = "Game/Weapon Loot Table")]
public sealed class WeaponLootTable : ScriptableObject
{
    [SerializeField] private WeaponData[] weapons = Array.Empty<WeaponData>();
    [Header("Rarity Weights (relative, do not need to total 100)")]
    [SerializeField, Min(0f)] private float commonWeight = 60f;
    [SerializeField, Min(0f)] private float rareWeight = 25f;
    [SerializeField, Min(0f)] private float epicWeight = 12f;
    [SerializeField, Min(0f)] private float legendaryWeight = 3f;

    public bool TryRoll(out WeaponData reward) =>
        TryRoll(UnityEngine.Random.value, UnityEngine.Random.value, out reward);

    public bool TryRoll(float rarityRoll, float weaponRoll, out WeaponData reward)
    {
        reward = null;
        if (!IsSample(rarityRoll) || !IsSample(weaponRoll))
            return false;

        List<WeaponData>[] groups = CollectGroups();
        double[] weights = EligibleWeights(groups);
        double total = 0d;
        foreach (double weight in weights) total += weight;
        if (total <= 0d)
            return false;

        double position = rarityRoll * total;
        int selected = -1;
        for (int i = 0; i < weights.Length; i++)
        {
            if (weights[i] <= 0d) continue;
            selected = i;
            if (position < weights[i]) break;
            position -= weights[i];
        }

        // Random.value includes 1, which belongs to the last eligible item.
        List<WeaponData> group = groups[selected];
        reward = group[Mathf.Min((int)(weaponRoll * group.Count), group.Count - 1)];
        return true;
    }

    public double GetProbability(WeaponRarity rarity)
    {
        int index = (int)rarity;
        if (index < 0 || index >= 4) return 0d;
        double[] weights = EligibleWeights(CollectGroups());
        double total = 0d;
        foreach (double weight in weights) total += weight;
        return total > 0d ? weights[index] / total : 0d;
    }

    public List<string> GetWarnings()
    {
        var warnings = new List<string>();
        var seen = new HashSet<WeaponData>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (weapons != null)
        foreach (WeaponData data in weapons)
        {
            if (data == null) { warnings.Add("Empty WeaponData entry is excluded."); continue; }
            if (!seen.Add(data)) { warnings.Add(data.name + ": duplicate reference is counted only once."); continue; }
            if (string.IsNullOrWhiteSpace(data.WeaponId)) warnings.Add(data.name + ": weapon ID is empty.");
            else if (!ids.Add(data.WeaponId)) warnings.Add(data.name + ": duplicate weapon ID " + data.WeaponId + ".");
            if (!IsValid(data)) warnings.Add(data.name + ": missing/disabled weapon, pickup collider or spell, or invalid rarity; excluded.");
        }

        List<WeaponData>[] groups = CollectGroups();
        float[] weights = Weights();
        bool hasReward = false;
        for (int i = 0; i < weights.Length; i++)
        {
            if (!IsWeight(weights[i])) warnings.Add((WeaponRarity)i + ": weight must be finite and nonnegative; excluded.");
            else if (weights[i] > 0f && groups[i].Count == 0) warnings.Add((WeaponRarity)i + ": no valid weapons; excluded and other probabilities renormalized.");
            else if (weights[i] > 0f) hasReward = true;
        }
        if (!hasReward) warnings.Add("No eligible rewards. Chests using this table cannot open.");
        return warnings;
    }

    private List<WeaponData>[] CollectGroups()
    {
        var groups = new[] { new List<WeaponData>(), new List<WeaponData>(), new List<WeaponData>(), new List<WeaponData>() };
        var seen = new HashSet<WeaponData>();
        if (weapons != null)
            foreach (WeaponData data in weapons)
                if (IsValid(data) && seen.Add(data)) groups[(int)data.Rarity].Add(data);
        return groups;
    }

    private double[] EligibleWeights(List<WeaponData>[] groups)
    {
        float[] configured = Weights();
        var weights = new double[configured.Length];
        for (int i = 0; i < weights.Length; i++)
            if (groups[i].Count > 0 && IsWeight(configured[i])) weights[i] = configured[i];
        return weights;
    }

    private float[] Weights() => new[] { commonWeight, rareWeight, epicWeight, legendaryWeight };
    private static bool IsWeight(float value) => value >= 0f && !float.IsInfinity(value) && !float.IsNaN(value);
    private static bool IsSample(float value) => value >= 0f && value <= 1f;
    private static bool IsValid(WeaponData data) => data != null && (int)data.Rarity >= 0 && (int)data.Rarity < 4 && IsUsableWeapon(data.WeaponPrefab);

    internal static bool IsUsableWeapon(Weapon weapon)
    {
        if (weapon == null || !weapon.enabled || !weapon.gameObject.activeSelf) return false;
        Collider2D pickup = weapon.GetComponent<Collider2D>();
        SpellProjectile spell = weapon.SpellPrefab;
        return pickup != null && pickup.enabled && spell != null && spell.enabled && spell.gameObject.activeSelf;
    }
}
