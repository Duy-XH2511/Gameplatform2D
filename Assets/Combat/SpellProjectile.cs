using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(SpriteRenderer))]
public sealed class SpellProjectile : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float speed = 10f;
    [SerializeField, Min(0.01f)] private float maxDistance = 8f;
    [SerializeField, Min(1)] private int damage = 1;
    [SerializeField] private LayerMask blockingLayers = (1 << 6) | (1 << 7);
    [Tooltip("Optional terrain layers for a projectile that rolls along the ground.")]
    [SerializeField] private LayerMask rollingGroundLayers;
    [SerializeField] private GameObject rangeEndEffect;
    [SerializeField] private GameObject impactEffect;
    [SerializeField, Min(0.01f)] private float breakEffectDuration = 0.8f;

    private Rigidbody2D body;
    private CircleCollider2D hitCollider;
    private ProjectileTravel travel;
    private Player owner;
    private Vector2 direction;
    private bool launched;
    private bool spent;

    private bool RollsOnGround => rollingGroundLayers.value != 0;
    private float WorldRadius => hitCollider.radius *
        Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
    public float MaxDistance => maxDistance;
    public int Damage => damage;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        hitCollider = GetComponent<CircleCollider2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        hitCollider.isTrigger = true;
    }

    public void Launch(Player caster, int facingDirection, int? damageOverride = null, float? rangeOverride = null)
    {
        if (damageOverride.HasValue) damage = Mathf.Max(1, damageOverride.Value);
        owner = caster;
        direction = facingDirection < 0 ? Vector2.left : Vector2.right;
        GetComponent<SpriteRenderer>().flipX = facingDirection < 0;
        travel = new ProjectileTravel(Mathf.Max(0.01f, rangeOverride ?? maxDistance));
        launched = true;
        if (RollsOnGround)
        {
            float? floor = GroundHeight(body.position);
            if (floor.HasValue && floor.Value > body.position.y)
                body.position = new Vector2(body.position.x, floor.Value);
        }

        if (owner != null)
        {
            Vector2 origin = new Vector2(owner.transform.position.x, body.position.y);
            Vector2 offset = body.position - origin;
            if (offset.sqrMagnitude > 0f)
                Sweep(origin + (Vector2)transform.TransformVector(hitCollider.offset), offset.normalized, offset.magnitude);
        }
    }

    private void FixedUpdate()
    {
        if (!launched || spent)
            return;

        float distance = travel.Advance(Mathf.Max(0.01f, speed), Time.fixedDeltaTime);
        Vector2 center = body.position + (Vector2)transform.TransformVector(hitCollider.offset);
        Vector2 step = direction * distance;
        if (RollsOnGround)
        {
            float? floor = GroundHeight(center + step);
            float y = center.y - 8f * Time.fixedDeltaTime;
            if (floor.HasValue)
                y = Mathf.Max(y, floor.Value);
            step.y = y - center.y;
        }
        if (Sweep(center, step.normalized, step.magnitude))
            return;

        body.position += step;
        if (travel.IsComplete)
            Expire(center + step, rangeEndEffect);
    }

    private float? GroundHeight(Vector2 center)
    {
        RaycastHit2D ground = Physics2D.Raycast(center + Vector2.up * 0.05f,
            Vector2.down, 20f, rollingGroundLayers);
        return IsRollingGround(ground.collider) && ground.fraction > 0f && ground.normal.y > 0.5f
            ? ground.point.y + WorldRadius / ground.normal.y + 0.02f
            : null;
    }

    private bool IsRollingGround(Collider2D collider) => collider != null && !collider.isTrigger &&
        (rollingGroundLayers.value & (1 << collider.gameObject.layer)) != 0;

    private bool Sweep(Vector2 origin, Vector2 castDirection, float distance)
    {
        // Check both the muzzle offset and each flight step, including thin blockers.
        RaycastHit2D[] hits = Physics2D.CircleCastAll(origin, WorldRadius, castDirection, distance);
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.normal.y > 0.5f && IsRollingGround(hit.collider))
                continue;
            Vector2 hitCenter = origin + castDirection * hit.distance;
            if (!TryHit(hit.collider, hitCenter))
                continue;

            body.position = hitCenter - (Vector2)transform.TransformVector(hitCollider.offset);
            return true;
        }
        return false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // The sweep supplies a surface normal so a rolling projectile can distinguish a wall from its floor.
        if (launched && !IsRollingGround(other))
            TryHit(other, body.position + (Vector2)transform.TransformVector(hitCollider.offset));
    }

    private bool TryHit(Collider2D other, Vector2 hitCenter)
    {
        if (spent || other == null || other == hitCollider || other.GetComponentInParent<Player>() != null ||
            other.GetComponentInParent<Weapon>() != null || other.GetComponentInParent<SpellProjectile>() != null)
            return false;

        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy != null)
        {
            if (enemy.Health.IsDead)
                return false;

            spent = true;
            enemy.TakeDamage(damage, hitCenter - direction);
            Expire(hitCenter, impactEffect);
            return true;
        }

        if (!other.isTrigger && (blockingLayers.value & (1 << other.gameObject.layer)) != 0)
        {
            Expire(hitCenter, impactEffect);
            return true;
        }
        return false;
    }

    private void Expire(Vector2 center, GameObject effectPrefab)
    {
        spent = true;
        hitCollider.enabled = false;
        if (effectPrefab != null)
        {
            Vector3 position = new Vector3(center.x, center.y, transform.position.z);
            GameObject effect = Instantiate(effectPrefab, position, Quaternion.identity);
            Vector3 scale = transform.lossyScale;
            scale.x = Mathf.Abs(scale.x) * direction.x;
            scale.y = Mathf.Abs(scale.y);
            effect.transform.localScale = Vector3.Scale(effect.transform.localScale, scale);
            Destroy(effect, Mathf.Max(0.01f, breakEffectDuration));
        }
        Destroy(gameObject);
    }

    private void OnValidate()
    {
        speed = Mathf.Max(0.01f, speed);
        maxDistance = Mathf.Max(0.01f, maxDistance);
        damage = Mathf.Max(1, damage);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.right * maxDistance);
    }
}
