using System;
using UnityEngine;

public enum WeaponSkillKind { Projectile, Summon, Melee, Beam }
public enum SummonMotion { Falling, Stationary }

[Serializable]
public sealed class WeaponSkill
{
    [SerializeField] private string skillName = "Magic Bolt";
    [SerializeField] private WeaponSkillKind kind;
    [SerializeField, Min(0f)] private float cooldown = 0.5f;
    [SerializeField, Min(0.01f)] private float castDuration = 0.15f;
    [Tooltip("Lock the player's movement controls for the full cast duration.")]
    [SerializeField] private bool lockMovement;
    [Tooltip("Time from starting the cast until the projectile, summon or melee hit is released.")]
    [SerializeField, Min(0f)] private float windup;
    [SerializeField, Min(1)] private int damage = 1;
    [SerializeField] private string animationName = "Weapon_Cast";
    [SerializeField] private SpellProjectile projectilePrefab;
    [Header("Range and Effects")]
    [Tooltip("Target acquisition distance for summons, beam reach, or projectile travel distance. Beams using Use Effect Prefab Transform derive their reach from the prefab instead.")]
    [SerializeField, Min(0.1f)] private float range = 6f;
    [Tooltip("Use this skill's Range for projectile travel instead of Max Distance on the projectile prefab.")]
    [SerializeField] private bool useSkillRangeForProjectile;
    [SerializeField, Min(0.1f)] private float radius = 1f;
    [SerializeField, Min(0f)] private float forwardOffset = 1f;
    [Tooltip("Seconds a melee slash can hit enemies after windup. Each enemy is hit once per swing.")]
    [SerializeField, Min(0.01f)] private float activeDuration = 0.1f;
    [SerializeField] private Color effectColor = new Color(0.6f, 0.4f, 1f, 1f);
    [SerializeField] private Sprite effectSprite;
    [Tooltip("Animated visual for a summon, beam, or projectile cast. Takes priority over Effect Sprite.")]
    [SerializeField] private GameObject effectPrefab;
    [Tooltip("Keep the effect prefab's authored position, rotation and scale. Beam reach follows the prefab's sprite bounds.")]
    [SerializeField] private bool useEffectPrefabTransform;
    [Tooltip("Multiplies the effect prefab's width and height. Ignored when Use Effect Prefab Transform is enabled.")]
    [SerializeField] private Vector2 effectPrefabScale = Vector2.one;
    [Tooltip("Seconds the effect remains visible after impact. Set long enough to finish its animation.")]
    [SerializeField, Min(0.01f)] private float effectDuration = 0.25f;
    [Tooltip("World-space width and height when using Effect Sprite.")]
    [SerializeField] private Vector2 effectSize = new Vector2(0.8f, 2f);
    [SerializeField] private float effectRotation = -90f;
    [Header("Summon Placement")]
    [Tooltip("Falling moves the visual down from Drop Height. Stationary plays it at the chosen target without moving it.")]
    [SerializeField] private SummonMotion summonMotion;
    [Tooltip("Follow the enemy selected at cast time until the summon hits.")]
    [SerializeField] private bool followTargetUntilImpact;
    [Tooltip("Place only the summon artwork on the terrain below the target. Damage remains centered on the selected target.")]
    [SerializeField] private bool snapVisualToGround;
    [SerializeField] private LayerMask groundLayers = 1 << 6;
    [Tooltip("Show the procedural warning circle. This does not hide shapes baked into sprite frames.")]
    [SerializeField] private bool showWarning = true;
    [Tooltip("For stationary summons and beams: seconds after release until the animation hits.")]
    [SerializeField, Min(0f)] private float impactDelay;
    [SerializeField, Min(0f)] private float dropHeight = 4f;
    [SerializeField, Min(0.01f)] private float fallDuration = 0.15f;

    public string SkillName => skillName;
    public WeaponSkillKind Kind => kind;
    public float Cooldown => Mathf.Max(0f, cooldown);
    public float CastDuration => Mathf.Max(0.01f, castDuration, Windup + (kind == WeaponSkillKind.Melee ? ActiveDuration : 0f));
    public bool LockMovement => lockMovement;
    public float Windup => Mathf.Max(0f, windup);
    public int Damage => Mathf.Max(1, damage);
    public string AnimationName => animationName;
    public SpellProjectile ProjectilePrefab => projectilePrefab;
    public float Range => Mathf.Max(0.1f, range);
    public float? ProjectileRangeOverride => useSkillRangeForProjectile ? Range : null;
    public float Radius => Mathf.Max(0.1f, radius);
    public float ForwardOffset => Mathf.Max(0f, forwardOffset);
    public float ActiveDuration => Mathf.Max(0.01f, activeDuration);
    public Color EffectColor => effectColor;
    public Sprite EffectSprite => effectSprite;
    public GameObject EffectPrefab => effectPrefab;
    public bool UseEffectPrefabTransform => useEffectPrefabTransform;
    public Vector3 EffectPrefabScale => new Vector3(
        effectPrefabScale.x > 0f ? effectPrefabScale.x : 1f,
        effectPrefabScale.y > 0f ? effectPrefabScale.y : 1f, 1f);
    public float EffectDuration => Mathf.Max(0.01f, effectDuration);
    public Vector2 EffectSize => effectSize;
    public float EffectRotation => effectRotation;
    public SummonMotion Motion => summonMotion;
    public bool FollowTargetUntilImpact => followTargetUntilImpact;
    public bool SnapVisualToGround => snapVisualToGround;
    public LayerMask GroundLayers => groundLayers;
    public bool ShowWarning => showWarning;
    public float ImpactDelay => Kind == WeaponSkillKind.Summon && Motion == SummonMotion.Falling
        ? FallDuration
        : Mathf.Max(0f, impactDelay);
    public float DropHeight => Mathf.Max(0f, dropHeight);
    public float FallDuration => Mathf.Max(0.01f, fallDuration);

    public static WeaponSkill CreateSecondary() => new WeaponSkill
    {
        skillName = "Arcane Strike", kind = WeaponSkillKind.Summon,
        cooldown = 2f, castDuration = 0.65f, windup = 0.35f, damage = 2
    };
}
