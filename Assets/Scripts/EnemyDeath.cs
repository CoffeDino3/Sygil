using UnityEngine;

public class EnemyDeath : MonoBehaviour
{
    [SerializeField] private GameObject gemPrefab;
    Health health;
    public GameObject GemPrefab => gemPrefab;
    EnemyChase chase;

    private void Awake()
    {
        health = GetComponent<Health>();
        chase = GetComponent<EnemyChase>();
        health.OnDied += HandleDeath;
    }

    private void OnDestroy() => health.OnDied -= HandleDeath;

    void HandleDeath()
    {
        EnemyEvents.RaiseDied(transform.position);
        RunRecorder.NoteKill(chase != null ? chase.TypeId : null);
        if (gemPrefab != null)
        {
            var gem = Instantiate(gemPrefab, transform.position, Quaternion.identity);
            var xg = gem.GetComponent<XpGem>();
            if (xg != null && chase != null && chase.XpValue > 1) xg.SetValue(chase.XpValue);
            int extra = chase != null && chase.Status != null ? chase.Status.bonusLoot : 0;
            for (int i = 0; i < extra; i++)
                Instantiate(gemPrefab, (Vector2)transform.position + Random.insideUnitCircle * 0.4f, Quaternion.identity);
        }
        if (chase != null) LootSystem.DropFor(chase, transform.position);
        Destroy(gameObject);
    }
}
