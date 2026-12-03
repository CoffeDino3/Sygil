using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [SerializeField] EnemyChase enemyPrefab;
    [SerializeField] Transform player;
    [Header("Spawn rate")]
    [SerializeField] float startInterval = 1.5f;
    [SerializeField] float minInterval = 0.25f;
    [SerializeField] float rampSeconds = 120f;
    [Header("Limits")]
    [SerializeField] private int maxEnemies = 150;
    [Header("Placement")]
    [SerializeField] float spawnPadding = 1.5f;
    [SerializeField] float extraDepth = 4f;
    [Header("Surround events (0 = off)")]
    [SerializeField] float surroundEvery = 30f;
    [SerializeField] int surroundCount = 14;
    [Header("Destroyables")]
    [SerializeField] int maxProps = 14;
    [SerializeField] float propEvery = 3.5f;

    public static EnemySpawner Instance { get; private set; }
    readonly System.Collections.Generic.HashSet<string> bossesSpawned = new System.Collections.Generic.HashSet<string>();
    float propTimer = 0.5f;
    Camera cam;
    float timer;
    float elapsed;
    private float surroundTimer;

    void Awake()
    {
        cam = Camera.main;
        Instance = this;
        GameData.Ensure();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    private void Update()
    {
        if (player == null || enemyPrefab == null) return;

        elapsed += Time.deltaTime;
        UpdateBosses();
        UpdateProps();
        if (surroundEvery > 0f)
        {
            surroundTimer += Time.deltaTime;
            if (surroundTimer >= surroundEvery)
            {
                surroundTimer = 0f;
                SpawnRing();
            }
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        float t = Mathf.Clamp01(elapsed / rampSeconds);
        timer = Mathf.Lerp(startInterval, minInterval, t);

        if (EnemyChase.Active.Count >= maxEnemies) return;
        SpawnOne();
    }

    void SpawnOne()
    {
        float halfH = cam.orthographicSize + spawnPadding;
        float halfW = cam.orthographicSize * cam.aspect + spawnPadding;
        float w = halfW * 2f;
        float h = halfH * 2f;

        float p = Random.value * 2f * (w + h);
        Vector2 local, normal;
        if (p < w)
        {
            local = new Vector2(-halfW + p, halfH);
            normal = Vector2.up;
        }
        else if ((p -= w) < h)
        {
            local = new Vector2(halfW, halfH - p);
            normal = Vector2.right;
        }
        else if ((p -= h) < w)
        {
            local = new Vector2(halfW - p, -halfH);
            normal = Vector2.down;
        }
        else
        {
            p -= w;
            local = new Vector2(-halfW, -halfH + p);
            normal = Vector2.left;
        }

        Vector2 center = cam.transform.position;
        Vector2 pos = center + local + normal * Random.Range(0f, extraDepth);
        var type = GameData.PickEnemy(elapsed);
        int pack = type != null && type.typeKey == "Swarmer" ? 4 : 1;
        for (int i = 0; i < pack; i++)
        {
            if (EnemyChase.Active.Count >= maxEnemies) break;
            Spawn(type, pos + Random.insideUnitCircle * (pack > 1 ? 0.9f : 0f));
        }
    }

    public static void SpawnByKey(string key, Vector2 pos)
    {
        if (Instance == null) return;
        Instance.Spawn(GameData.EnemyByKey(key), pos);
    }

    EnemyChase Spawn(EnemyTypeRow type, Vector2 pos)
    {
        var e = Instantiate(enemyPrefab, pos, Quaternion.identity);
        if (type == null || type.typeKey == GameData.BaseEnemyKey) return e;

        bool boss = type.category == "boss";
        bool elite = type.category == "elite";
        float scale = boss ? 3f : elite ? 1.5f : (type.maxHealth <= 1f ? 0.75f : 1f);
        Color tint = TintFor(type);

        e.gameObject.name = type.typeKey;
        e.transform.localScale *= scale;
        e.Configure(type.typeKey, type.moveSpeed, 0.25f * scale, boss, elite, false, type.xpValue);
        var h = e.GetComponent<Health>();
        if (h != null) h.SetMax(type.maxHealth);
        var cd = e.GetComponent<EnemyContactDamage>();
        if (cd != null) cd.Configure(type.contactDamage);
        foreach (var sr in e.GetComponentsInChildren<SpriteRenderer>()) sr.color = tint;

        if (boss)
        {
            var bb = e.gameObject.AddComponent<BossBehaviour>();
            var row = GameData.BossByEnemyKey(type.typeKey);
            bb.Setup(row, MinionFor(type.typeKey), 0.25f * scale + 1.1f);
        }
        return e;
    }

    static string MinionFor(string bossKey)
    {
        switch (bossKey)
        {
            case "GloomMatriarch": return "Swarmer";
            case "EclipseWyrm": return "Runner";
            default: return "Enemy";
        }
    }

    static Color TintFor(EnemyTypeRow t)
    {
        switch (t.typeKey)
        {
            case "Runner": return new Color(1f, 0.85f, 0.35f);
            case "Swarmer": return new Color(0.6f, 1f, 0.55f);
            case "Brute": return new Color(1f, 0.55f, 0.35f);
            case "Warden": return new Color(0.65f, 0.7f, 0.85f);
            case "HollowWarden": return new Color(0.75f, 0.6f, 1f);
            case "GloomMatriarch": return new Color(0.55f, 0.85f, 0.4f);
            case "EclipseWyrm": return new Color(0.45f, 0.35f, 0.8f);
        }
        return t.category == "boss" ? new Color(0.8f, 0.5f, 1f) : t.category == "elite" ? new Color(1f, 0.6f, 0.4f) : Color.white;
    }

    void UpdateBosses()
    {
        foreach (var b in GameData.Bosses)
        {
            if (string.IsNullOrEmpty(b.enemyKey) || elapsed < b.spawnAtSeconds || bossesSpawned.Contains(b.enemyKey)) continue;
            bossesSpawned.Add(b.enemyKey);
            float halfH = cam.orthographicSize;
            float radius = Mathf.Sqrt(halfH * halfH * (1f + cam.aspect * cam.aspect)) + 3f;
            Vector2 pos = (Vector2)player.position + Random.insideUnitCircle.normalized * radius;
            Spawn(GameData.EnemyByKey(b.enemyKey), pos);
            Debug.Log("[Boss] " + b.title + " spawned");
        }
    }

    void UpdateProps()
    {
        if (GameData.Destroyables.Count == 0) return;
        propTimer -= Time.deltaTime;
        if (propTimer > 0f || Destroyable.Count >= maxProps) return;
        propTimer = propEvery;
        float halfH = cam.orthographicSize;
        float inner = halfH * 0.9f;
        Vector2 dir = Random.insideUnitCircle.normalized;
        Vector2 pos = (Vector2)player.position + dir * Random.Range(inner + 2f, inner * 2.2f + 4f);
        var row = GameData.Destroyables[Random.Range(0, GameData.Destroyables.Count)];
        if ((row.typeKey == "Pillar" || row.typeKey == "Crystal") && Random.value < 0.5f) return;
        var ed = enemyPrefab.GetComponent<EnemyDeath>();
        Destroyable.Create(row, pos, ed != null ? ed.GemPrefab : null);
    }

    void SpawnRing()
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        float radius = Mathf.Sqrt(halfW * halfW + halfH * halfH) + spawnPadding + 1f;
        float offset = Random.value * Mathf.PI * 2f;
        for (int i = 0; i < surroundCount; i++)
        {
            if (EnemyChase.Active.Count >= maxEnemies) break;
            float angle = offset + i * Mathf.PI * 2f / surroundCount;
            Vector2 pos = (Vector2)player.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            Instantiate(enemyPrefab, pos, Quaternion.identity);
        }
    }
}
