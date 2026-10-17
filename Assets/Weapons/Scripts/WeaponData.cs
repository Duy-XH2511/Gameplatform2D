using UnityEngine;

public enum WeaponRarity
{
    Common,
    Rare,
    Epic,
    Legendary
}

[CreateAssetMenu(fileName = "NewWeaponData", menuName = "Game/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [SerializeField] private string weaponId;
    [SerializeField] private string displayName;
    [SerializeField] private Sprite icon;
    [SerializeField] private WeaponRarity rarity;
    [SerializeField] private Weapon weaponPrefab;

    public string WeaponId => weaponId;
    public string DisplayName => displayName;
    public Sprite Icon => icon;
    public WeaponRarity Rarity => rarity;
    public Weapon WeaponPrefab => weaponPrefab;
}