using UnityEngine;

public class EnemyContactDamage : MonoBehaviour
{
    [SerializeField] private float damage = 1f;
    [SerializeField] private float cooldown = 0.5f;
    private float nextHitTime;
    EnemyChase chase;

    private void Awake() => chase = GetComponent<EnemyChase>();
    public void Configure(float dmg) => damage = dmg;

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (Time.time < nextHitTime) return;
        if (chase != null && chase.Status != null && (chase.Status.IsFrenzied || chase.Status.IsStunned)) return;
        if (collision.gameObject.TryGetComponent(out PlayerController _) &&
            collision.gameObject.TryGetComponent(out Health health))
        {
            health.TakeDamage(damage, chase);
            nextHitTime = Time.time + cooldown;
        }
    }
}
