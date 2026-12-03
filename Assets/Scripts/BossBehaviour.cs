using UnityEngine;

public class BossBehaviour : MonoBehaviour
{
    EnemyChase chase;
    Health hp;
    BossRow row;
    string summonKey;
    float summonTimer = 4f;
    bool enraged;
    Transform barRoot;
    SpriteRenderer fill;
    float barWidth = 3.2f;
    float barHeight;

    public void Setup(BossRow boss, string minionKey, float height)
    {
        row = boss;
        summonKey = minionKey;
        barHeight = height;
        chase = GetComponent<EnemyChase>();
        hp = GetComponent<Health>();

        var root = new GameObject("BossBar");
        barRoot = root.transform;
        var bg = NewBar(root.transform, "Back", new Color(0f, 0f, 0f, 0.65f), 20);
        bg.transform.localScale = new Vector3(barWidth + 0.12f, 0.34f, 1f);
        fill = NewBar(root.transform, "Fill", new Color(0.85f, 0.25f, 0.35f, 1f), 21);
        fill.transform.localScale = new Vector3(barWidth, 0.22f, 1f);
    }

    static SpriteRenderer NewBar(Transform parent, string name, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = PropSprites.Square;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    void Update()
    {
        if (hp == null || hp.Current <= 0f) return;

        summonTimer -= Time.deltaTime;
        if (summonTimer <= 0f)
        {
            summonTimer = enraged ? 5f : 8f;
            int n = enraged ? 4 : 3;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = (Vector2)transform.position + Random.insideUnitCircle.normalized * 2.2f;
                EnemySpawner.SpawnByKey(summonKey, p);
            }
            SigilVfxSystem.Instance.Impact(transform.position, new Color(0.7f, 0.4f, 1f), 1.2f);
        }

        if (!enraged && row != null && row.phaseCount > 1 && hp.Current <= hp.Max * 0.5f)
        {
            enraged = true;
            chase.MulSpeed(1.4f);
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.color = Color.Lerp(sr.color, new Color(1f, 0.25f, 0.25f), 0.5f);
            SigilVfxSystem.Instance.Impact(transform.position, new Color(1f, 0.3f, 0.3f), 2f);
        }
    }

    void LateUpdate()
    {
        if (barRoot == null || hp == null) return;
        barRoot.position = transform.position + new Vector3(0f, barHeight, 0f);
        float f = Mathf.Clamp01(hp.Current / Mathf.Max(1f, hp.Max));
        fill.transform.localScale = new Vector3(barWidth * f, 0.22f, 1f);
        fill.transform.localPosition = new Vector3(-barWidth * 0.5f * (1f - f), 0f, 0f);
    }

    void OnDestroy()
    {
        if (barRoot != null) Destroy(barRoot.gameObject);
    }
}
