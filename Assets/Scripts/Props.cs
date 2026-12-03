using System;
using UnityEngine;

public static class PropSprites
{
    static Sprite square, coin, gem, crate, urn, pillar, crystal;

    static Sprite Make(int w, int h, Func<int, int, Color> pixel)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                t.SetPixel(x, y, pixel(x, y));
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
    }

    static readonly Color Clear = new Color(0, 0, 0, 0);
    static Color C(int hex) => new Color32((byte)((hex >> 16) & 255), (byte)((hex >> 8) & 255), (byte)(hex & 255), 255);

    public static Sprite Square => square ?? (square = Make(4, 4, (x, y) => Color.white));

    public static Sprite Coin => coin ?? (coin = Make(16, 16, (x, y) =>
    {
        float dx = x - 7.5f, dy = y - 7.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
        if (d > 7f) return Clear;
        if (d > 5.6f) return C(0xB8860B);
        return (x + y) % 6 == 0 ? Color.white : Color.white * 0.95f + new Color(0, 0, 0, 0.05f);
    }));

    public static Sprite Gem => gem ?? (gem = Make(16, 16, (x, y) =>
    {
        float d = Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f);
        if (d > 7.5f) return Clear;
        if (d > 6f) return new Color(0.55f, 0.55f, 0.55f, 1f);
        return x < 8 && y > 7 ? Color.white : new Color(0.82f, 0.82f, 0.82f, 1f);
    }));

    public static Sprite Crate => crate ?? (crate = Make(32, 32, (x, y) =>
    {
        if (x < 2 || y < 2 || x > 29 || y > 29) return C(0x4A2F17);
        if (Mathf.Abs(x - y) < 2 || Mathf.Abs(x - (31 - y)) < 2) return C(0x6B4423);
        if (x < 5 || y < 5 || x > 26 || y > 26) return C(0x8A5A2E);
        return C(0xB07A40);
    }));

    public static Sprite Urn => urn ?? (urn = Make(24, 28, (x, y) =>
    {
        float t = y / 27f;
        float half = 3.5f + 7.5f * Mathf.Sin(Mathf.Clamp01(t * 0.9f + 0.05f) * Mathf.PI);
        if (y > 23) half = 5f;
        float dx = Mathf.Abs(x - 11.5f);
        if (dx > half) return Clear;
        if (dx > half - 1.6f || y < 1 || y > 26) return C(0x7A3E22);
        if (y > 17 && y < 20) return C(0xD9A066);
        return x < 10 ? C(0xC5683B) : C(0xA8532D);
    }));

    public static Sprite Pillar => pillar ?? (pillar = Make(24, 48, (x, y) =>
    {
        if (x < 1 || x > 22) return Clear;
        if (y < 4 || y > 43) return x < 2 || x > 21 ? Clear : C(0x6E6E7E);
        if (x < 3 || x > 20) return C(0x4E4E5C);
        bool glyph = x > 8 && x < 15 && ((y > 14 && y < 18) || (y > 22 && y < 26) || (y > 30 && y < 34));
        if (glyph) return C(0x8FE3C0);
        return x < 12 ? C(0x9A9AAA) : C(0x85858F);
    }));

    public static Sprite Crystal => crystal ?? (crystal = Make(24, 32, (x, y) =>
    {
        float cx = 11.5f;
        float top = 31f - Mathf.Abs(x - cx) * 2.2f;
        float bottom = 4f + Mathf.Abs(x - cx) * 1.4f;
        if (y > top || y < bottom) return Clear;
        if (y > top - 2f || y < bottom + 1.5f) return C(0x3D8FB5);
        return x < cx ? C(0xA8E8FF) : C(0x6FC6EE);
    }));

    public static Sprite ForDestroyable(string key)
    {
        switch (key)
        {
            case "Crate": return Crate;
            case "Urn": return Urn;
            case "Pillar": return Pillar;
            case "Crystal": return Crystal;
            default: return Crate;
        }
    }
}

public class Destroyable : MonoBehaviour
{
    public static int Count;

    string typeKey;
    float xp;
    Health hp;
    SpriteRenderer sr;
    Color baseColor;
    float flash;
    static Transform playerTf;
    GameObject gemPrefab;

    public static Destroyable Create(DestroyableRow row, Vector2 pos, GameObject gemPrefab)
    {
        var go = new GameObject(row.typeKey);
        go.transform.position = pos;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.bodyType = row.blocksMovement ? RigidbodyType2D.Static : RigidbodyType2D.Kinematic;

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = PropSprites.ForDestroyable(row.typeKey);
        renderer.sortingOrder = 1;

        float radius;
        Bounds b = renderer.sprite.bounds;
        if (row.blocksMovement)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(b.size.x * 0.9f, b.size.y * 0.8f);
            radius = Mathf.Max(b.size.x, b.size.y) * 0.45f;
        }
        else
        {
            var cc = go.AddComponent<CircleCollider2D>();
            cc.radius = b.size.x * 0.4f;
            cc.isTrigger = true;
            radius = cc.radius;
        }

        var h = go.AddComponent<Health>();
        h.SetMax(row.maxHealth);
        var chase = go.AddComponent<EnemyChase>();
        chase.Configure(row.typeKey, 0f, radius, false, false, true, 0);

        var d = go.AddComponent<Destroyable>();
        d.typeKey = row.typeKey;
        d.xp = row.xpValue;
        d.gemPrefab = gemPrefab;
        return d;
    }

    void Awake()
    {
        hp = GetComponent<Health>();
        sr = GetComponent<SpriteRenderer>();
        baseColor = sr != null ? sr.color : Color.white;
    }

    void OnEnable() { Count++; if (hp != null) { hp.OnDied += Break; hp.OnHealthChanged += OnHurt; } }
    void OnDisable() { Count--; if (hp != null) { hp.OnDied -= Break; hp.OnHealthChanged -= OnHurt; } }

    void Start()
    {
        hp = GetComponent<Health>();
        hp.OnDied -= Break; hp.OnDied += Break;
        hp.OnHealthChanged -= OnHurt; hp.OnHealthChanged += OnHurt;
    }

    void OnHurt(float cur, float max) => flash = 0.12f;

    void Update()
    {
        if (sr != null)
        {
            if (flash > 0f) { flash -= Time.deltaTime; sr.color = Color.Lerp(baseColor, Color.white, 0.8f); }
            else sr.color = baseColor;
        }
        if (playerTf == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTf = pc.transform;
        }
        if (playerTf != null && ((Vector2)playerTf.position - (Vector2)transform.position).sqrMagnitude > 45f * 45f)
            Destroy(gameObject);
    }

    void Break()
    {
        Vector2 pos = transform.position;
        RunRecorder.NoteDestroyed(typeKey);
        SigilVfxSystem.Instance.Impact(pos, new Color(0.9f, 0.75f, 0.5f), 0.7f);
        if (xp > 0f && gemPrefab != null)
        {
            var gem = Instantiate(gemPrefab, pos, Quaternion.identity);
            var xg = gem.GetComponent<XpGem>();
            if (xg != null) xg.SetValue(Mathf.RoundToInt(xp));
        }
        LootSystem.Roll(typeKey, pos);
        Destroy(gameObject);
    }
}
