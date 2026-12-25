using UnityEngine;

[RequireComponent(typeof(BoxCollider2D), typeof(SpriteRenderer))]
[RequireComponent(typeof(Animator))]
public sealed class Weapon : MonoBehaviour
{
    [SerializeField] private SpellProjectile spellPrefab;
    [SerializeField] private Vector3 heldLocalScale = Vector3.one;
    [SerializeField] private Vector2 meleeHeldOffset = new Vector2(0.75f, 0.1f);

    [Header("Skills (Left / Right Mouse)")]
    [SerializeField] private WeaponSkill primarySkill = new WeaponSkill();
    [SerializeField] private WeaponSkill secondarySkill = WeaponSkill.CreateSecondary();

    [Header("Weapon Animations")]
    [SerializeField] private string idleAnimationName = "Weapon_Idle";
    [SerializeField] private string castAnimationName = "Weapon_Cast";
    private Collider2D pickupCollider;
    private Vector3 pickupScale;
    private Player owner;
    private float pickupAllowedAt;
    private readonly WeaponSkillCooldowns skillCooldowns = new WeaponSkillCooldowns();
    private WeaponSkill activeSkill;
    private int activeSlot;
    private float releaseAt;
    private int castFacing;
    private Vector3 projectileOffset;
    private bool skillReleased;
    private SkillAreaEffect pendingEffect;
    private GameObject projectileCastVisual;
    private MeleeSlash activeSlash;

    public SpellProjectile SpellPrefab => GetProjectile(0);
    public Player Owner => owner;
    public bool CanBePickedUp => isActiveAndEnabled && owner == null && HasUsableSkills && Time.time >= pickupAllowedAt;
    public bool HasUsableSkills => IsSkillConfigured(0) && IsSkillConfigured(1);
    public bool IsCasting => StateMachine != null && StateMachine.CurrentState == CastState;
    public bool IsMeleeCasting => IsCasting && activeSkill != null && activeSkill.Kind == WeaponSkillKind.Melee;
    internal bool LocksMovement => IsCasting && activeSkill != null && activeSkill.LockMovement;
    public Animator Animator { get; private set; }
    public WeaponStateMachine StateMachine { get; private set; }
    public WeaponIdleState IdleState { get; private set; }
    public WeaponCastState CastState { get; private set; }
    public string IdleAnimationName => idleAnimationName;
    public string CastAnimationName => activeSkill != null && !string.IsNullOrEmpty(activeSkill.AnimationName) ? activeSkill.AnimationName : castAnimationName;

    public WeaponSkill GetSkill(int slot) => slot == 0 ? primarySkill : slot == 1 ? secondarySkill : null;
    public float GetCooldownRemaining(int slot) => skillCooldowns.GetRemaining(slot);

    private SpellProjectile GetProjectile(int slot) => GetSkill(slot)?.ProjectilePrefab != null ? GetSkill(slot).ProjectilePrefab : slot == 0 ? spellPrefab : null;

    public bool IsSkillConfigured(int slot)
    {
        WeaponSkill skill = GetSkill(slot);
        if (skill == null) return false;
        if (skill.Kind == WeaponSkillKind.Summon || skill.Kind == WeaponSkillKind.Melee) return true;
        if (skill.Kind == WeaponSkillKind.Beam) return skill.EffectPrefab != null;
        SpellProjectile projectile = GetProjectile(slot);
        return skill.Kind == WeaponSkillKind.Projectile && projectile != null && projectile.enabled && projectile.gameObject.activeSelf;
    }

    public bool CanUseSkill(int slot) => isActiveAndEnabled && owner != null && !owner.Health.IsDead &&
        owner.EquippedWeapon == this && !IsCasting && skillCooldowns.CanUse(slot) && IsSkillConfigured(slot);

    public bool TryUseSkill(int slot, Vector3 spawnOffset)
    {
        if (!CanUseSkill(slot)) return false;
        WeaponSkill skill = GetSkill(slot);
        Enemy target = skill.Kind == WeaponSkillKind.Summon ? FindNearestEnemy(skill.Range) : null;
        if (skill.Kind == WeaponSkillKind.Summon && target == null)
            return false;
        if (!skillCooldowns.TryStart(slot, skill.Cooldown, skill.CastDuration)) return false;

        activeSkill = skill;
        activeSlot = slot;
        castFacing = owner.FacingDirection;
        projectileOffset = spawnOffset;
        releaseAt = Time.time + skill.Windup;
        skillReleased = false;
        if (skill.Kind == WeaponSkillKind.Summon)
            pendingEffect = SkillAreaEffect.Create(target.transform.position, skill,
                GetComponent<SpriteRenderer>().sharedMaterial, target);
        else if (skill.Kind == WeaponSkillKind.Projectile && skill.EffectPrefab != null)
        {
            projectileCastVisual = Instantiate(skill.EffectPrefab, owner.transform.position + projectileOffset,
                Quaternion.identity);
            Vector3 scale = skill.EffectPrefabScale;
            scale.x *= castFacing;
            projectileCastVisual.transform.localScale = Vector3.Scale(projectileCastVisual.transform.localScale, scale);
        }
        BeginCast(skill.CastDuration);
        UpdateSkill();
        return true;
    }

    private Enemy FindNearestEnemy(float range)
    {
        Enemy nearest = null;
        float distance = range * range;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(owner.transform.position, range))
        {
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.Health.IsDead) continue;
            float candidate = ((Vector2)(enemy.transform.position - owner.transform.position)).sqrMagnitude;
            if (candidate > distance) continue;
            nearest = enemy;
            distance = candidate;
        }
        return nearest;
    }

    public void UpdateSkill()
    {
        if (activeSkill == null || skillReleased) return;
        if (projectileCastVisual != null)
            projectileCastVisual.transform.position = owner.transform.position + projectileOffset;
        if (Time.time < releaseAt) return;
        skillReleased = true;
        if (activeSkill.Kind == WeaponSkillKind.Projectile)
        {
            SpellProjectile spell = Instantiate(GetProjectile(activeSlot), owner.transform.position + projectileOffset, Quaternion.identity);
            spell.Launch(owner, castFacing, activeSkill.Damage, activeSkill.ProjectileRangeOverride);
            if (projectileCastVisual != null)
            {
                Destroy(projectileCastVisual, activeSkill.EffectDuration);
                projectileCastVisual = null;
            }
        }
        else if (activeSkill.Kind == WeaponSkillKind.Melee)
        {
            activeSlash = MeleeSlash.Create(this, activeSkill, GetComponent<SpriteRenderer>());
        }
        else if (activeSkill.Kind == WeaponSkillKind.Beam)
        {
            SkillAreaEffect.Create(owner.transform.position + projectileOffset, activeSkill,
                GetComponent<SpriteRenderer>().sharedMaterial, facing: castFacing,
                muzzleOffset: projectileOffset.x * castFacing).Release();
        }
        else
        {
            pendingEffect.Release();
            pendingEffect = null;
        }
    }

    public void ClearSkill()
    {
        if (activeSlash != null)
        {
            activeSlash.gameObject.SetActive(false);
            Destroy(activeSlash.gameObject);
        }
        activeSlash = null;
        if (pendingEffect != null) Destroy(pendingEffect.gameObject);
        pendingEffect = null;
        if (projectileCastVisual != null) Destroy(projectileCastVisual);
        projectileCastVisual = null;
        activeSkill = null;
        skillCooldowns.CancelCast();
    }

    private void Awake()
    {
        pickupScale = transform.lossyScale;
        pickupCollider = GetComponent<Collider2D>();
        pickupCollider.isTrigger = true;
        Animator = GetComponent<Animator>();
        StateMachine = new WeaponStateMachine();
        IdleState = new WeaponIdleState(this, StateMachine);
        CastState = new WeaponCastState(this, StateMachine);
        StateMachine.Initialize(IdleState);
    }

    private void Update()
    {
        skillCooldowns.Tick(Time.deltaTime);
        if (owner == null || owner.Health.IsDead)
            CancelCast();
        StateMachine.CurrentState?.Update();
    }

    private void OnDisable()
    {
        CancelCast();
    }

    public bool BeginCast(float duration)
    {
        if (!isActiveAndEnabled || owner == null || owner.Health.IsDead || owner.EquippedWeapon != this)
            return false;

        CastState.SetDuration(duration);
        StateMachine.ChangeState(CastState);
        return true;
    }

    public void CancelCast()
    {
        if (StateMachine != null && StateMachine.CurrentState != IdleState)
            StateMachine.ChangeState(IdleState);
    }

    public void PlayAnimation(string stateName)
    {
        if (Animator == null || !Animator.isActiveAndEnabled || Animator.runtimeAnimatorController == null || string.IsNullOrEmpty(stateName))
            return;

        int stateHash = UnityEngine.Animator.StringToHash(stateName);
        if (Animator.HasState(0, stateHash))
            Animator.CrossFadeInFixedTime(stateHash, 0.03f, 0, 0f);
    }

    public bool EquipTo(Player player, Transform holder, Vector2 localOffset)
    {
        if (player == null || (owner != null && owner != player) || !HasUsableSkills)
            return false;

        owner = player;
        if (pickupCollider == null)
            pickupCollider = GetComponent<Collider2D>();
        pickupCollider.enabled = false;
        transform.SetParent(holder, false);
        transform.localPosition = primarySkill.Kind == WeaponSkillKind.Melee ? meleeHeldOffset : localOffset;
        transform.localRotation = Quaternion.identity;
        transform.localScale = heldLocalScale;
        CancelCast();
        return true;
    }

    public void Drop()
    {
        CancelCast();
        owner = null;
        transform.SetParent(null, true);
        transform.localScale = pickupScale;
        pickupAllowedAt = Time.time + 0.5f;
        pickupCollider.enabled = true;
    }
}
