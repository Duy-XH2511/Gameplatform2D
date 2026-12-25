using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(SpriteRenderer))]
public sealed class EnemyProjectile : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float speed = 5f;
    [SerializeField, Min(0.1f)] private float maxDistance = 12f;
    [SerializeField] private LayerMask blockingLayers = (1 << 6) | (1 << 7);

    private Rigidbody2D body;
    private CircleCollider2D hitCollider;
    private Health target;
    private Vector2 direction;
    private ProjectileTravel travel;
    private int damage;
    private bool spent;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        hitCollider = GetComponent<CircleCollider2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        hitCollider.isTrigger = true;
    }

    public void Launch(Vector2 aim, Health player, int amount)
    {
        target = player;
        direction = aim.x < 0f ? Vector2.left : Vector2.right;
        damage = Mathf.Max(1, amount);
        travel = new ProjectileTravel(maxDistance);
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }

    private void FixedUpdate()
    {
        if (travel == null || spent) return;
        if (target == null || target.IsDead || !target.gameObject.activeInHierarchy) { Expire(); return; }
        float distance = travel.Advance(speed, Time.fixedDeltaTime);
        float radius = hitCollider.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
        foreach (RaycastHit2D hit in Physics2D.CircleCastAll(body.position, radius, direction, distance))
        {
            if (TryHit(hit.collider)) return;
        }
        body.position += direction * distance;
        if (travel.IsComplete) Expire();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (travel != null) TryHit(other);
    }

    private bool TryHit(Collider2D other)
    {
        if (spent || other == null) return false;
        if (target != null && other.GetComponentInParent<Health>() == target)
        {
            target.TakeDamage(damage);
            Expire();
            return true;
        }
        if (!other.isTrigger && (blockingLayers.value & (1 << other.gameObject.layer)) != 0)
        {
            Expire();
            return true;
        }
        return false;
    }

    private void Expire()
    {
        spent = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
