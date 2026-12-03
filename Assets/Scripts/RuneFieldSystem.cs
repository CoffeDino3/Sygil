using System.Collections.Generic;
using UnityEngine;

public class RuneFieldSystem : MonoBehaviour
{
    static RuneFieldSystem instance;
    public static RuneFieldSystem Instance
    {
        get
        {
            if (instance == null) instance = new GameObject("Rune Fields").AddComponent<RuneFieldSystem>();
            return instance;
        }
    }

    public enum FieldType { Bait, Gravity, Eclipse, Linger }

    class Field
    {
        public FieldType type;
        public Vector2 pos;
        public float radius, life, age, tick, tickEvery, damage, strength;
        public int level;
        public CastCtx ctx;
        public Color color;
        public SpriteRenderer disc, ring;
    }

    class Orbiter
    {
        public SigilInstance sigil;
        public CastCtx ctx;
        public float angle, radius, speed, life, damage, trailTimer;
        public bool knockback;
        public SpriteRenderer sr;
        public readonly Dictionary<EnemyChase, float> cooldown = new Dictionary<EnemyChase, float>();
    }

    const int MaxFields = 40;
    readonly List<Field> fields = new List<Field>();
    readonly List<Orbiter> orbiters = new List<Orbiter>();

    void Awake() { instance = this; ProcSprites.Ensure(); }
    void OnDestroy() { if (instance == this) instance = null; }

    static Transform OwnerTf => SigilCaster.Instance != null ? SigilCaster.Instance.transform : null;

    SpriteRenderer NewSprite(Sprite sprite, int order)
    {
        var go = new GameObject("RuneFx");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        var m = ProcSprites.Material;
        if (m != null) sr.sharedMaterial = m;
        return sr;
    }

    public void AddField(FieldType type, Vector2 pos, float radius, float life, CastCtx ctx, int level,
                         Color color, float tickEvery = 0f, float damage = 0f, float strength = 1f)
    {
        if (fields.Count >= MaxFields)
        {
            Destroy(fields[0].disc.gameObject);
            fields.RemoveAt(0);
        }
        var f = new Field
        {
            type = type, pos = pos, radius = radius, life = life, ctx = ctx, level = level, color = color,
            tickEvery = tickEvery, damage = damage, strength = strength, tick = tickEvery
        };
        f.disc = NewSprite(ProcSprites.Disc, -7);
        f.ring = NewSprite(ProcSprites.Ring, -6);
        f.disc.transform.SetParent(transform, false);
        f.ring.transform.SetParent(f.disc.transform, false);
        f.ring.transform.localScale = Vector3.one;
        f.disc.transform.position = new Vector3(pos.x, pos.y, 0f);
        fields.Add(f);
    }

    void FixedUpdate()
    {
        if (fields.Count == 0) return;
        EnemyView.Refresh();
        for (int i = 0; i < fields.Count; i++)
        {
            var f = fields[i];
            if (f.type != FieldType.Bait && f.type != FieldType.Gravity) continue;
            for (int k = 0; k < EnemyView.Count; k++)
            {
                if (!EnemyView.IsAlive(k)) continue;
                Vector2 to = f.pos - EnemyView.Pos[k];
                float d = to.magnitude;
                if (d > f.radius + EnemyView.Rad[k]) continue;
                if (f.type == FieldType.Gravity)
                {
                    float pull = f.level == 1 ? 2.2f : f.level == 2 ? 4f : 5.5f;
                    if (d > 0.2f) EnemyView.List[k].Drive(to / d * pull * Mathf.Max(0.5f, f.strength));
                }
            }
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        EnemyView.Refresh();
        Transform owner = OwnerTf;

        for (int i = fields.Count - 1; i >= 0; i--)
        {
            var f = fields[i];
            f.age += dt;
            if (f.age >= f.life)
            {
                Destroy(f.disc.gameObject);
                fields.RemoveAt(i);
                continue;
            }
            float vis = Mathf.Clamp01(f.age / 0.15f) * Mathf.Clamp01((f.life - f.age) / 0.35f);
            Color c = f.color;
            float discA = f.type == FieldType.Eclipse ? 0.38f : 0.12f;
            f.disc.color = new Color(c.r, c.g, c.b, discA * vis);
            f.ring.color = new Color(c.r, c.g, c.b, 0.6f * vis);
            float pulse = f.type == FieldType.Gravity ? 1f - 0.08f * Mathf.Sin(f.age * 8f) : 1f;
            f.disc.transform.localScale = new Vector3(f.radius * pulse, f.radius * pulse, 1f);

            for (int k = 0; k < EnemyView.Count; k++)
            {
                if (!EnemyView.IsAlive(k)) continue;
                float reach = f.radius + EnemyView.Rad[k];
                if ((EnemyView.Pos[k] - f.pos).sqrMagnitude > reach * reach) continue;
                var st = EnemyView.List[k].Status;
                if (st == null) continue;
                if (f.type == FieldType.Bait)
                    st.Bait(f.pos, 0.3f, f.level >= 2 ? 0.2f : 0f, f.level >= 3);
                else if (f.type == FieldType.Eclipse)
                    st.Eclipse(0.3f, f.level >= 2 ? 0.15f : 0f, f.level >= 3 ? 0.3f : 0f);
            }

            if (f.tickEvery > 0f && f.damage > 0f)
            {
                f.tick -= dt;
                if (f.tick <= 0f)
                {
                    f.tick += f.tickEvery;
                    CastCtx prev = CastCtx.Current;
                    CastCtx.Current = f.ctx;
                    for (int k = 0; k < EnemyView.Count; k++)
                    {
                        if (!EnemyView.IsAlive(k)) continue;
                        float reach = f.type == FieldType.Gravity ? 0.9f : f.radius + EnemyView.Rad[k];
                        if ((EnemyView.Pos[k] - f.pos).sqrMagnitude > reach * reach) continue;
                        Damage.HitAs(EnemyView.List[k], f.damage, f.ctx);
                    }
                    CastCtx.Current = prev;
                }
            }
        }

        for (int i = orbiters.Count - 1; i >= 0; i--)
        {
            var o = orbiters[i];
            o.life -= dt;
            if (o.life <= 0f || owner == null || (o.sigil != null && !SigilCaster.Instance.Owned.Contains(o.sigil)))
            {
                Destroy(o.sr.gameObject);
                orbiters.RemoveAt(i);
                continue;
            }
            o.angle += o.speed * dt;
            float a = o.angle * Mathf.Deg2Rad;
            Vector2 pos = (Vector2)owner.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * o.radius;
            o.sr.transform.position = new Vector3(pos.x, pos.y, 0f);
            o.sr.transform.Rotate(0f, 0f, 540f * dt);

            o.trailTimer -= dt;
            if (o.trailTimer <= 0f)
            {
                o.trailTimer = 0.07f;
                SigilVfxSystem.Instance.Trail(ProcSprites.Wisp, pos, new Vector2(0.35f, 0.2f), o.angle + 90f, o.ctx.color);
            }

            float now = Time.time;
            for (int k = 0; k < EnemyView.Count; k++)
            {
                if (!EnemyView.IsAlive(k)) continue;
                float reach = 0.4f + EnemyView.Rad[k];
                if ((EnemyView.Pos[k] - pos).sqrMagnitude > reach * reach) continue;
                var e = EnemyView.List[k];
                if (o.cooldown.TryGetValue(e, out float until) && until > now) continue;
                o.cooldown[e] = now + 0.6f;
                CastCtx prev = CastCtx.Current;
                CastCtx.Current = o.ctx;
                Damage.HitAs(e, o.damage, o.ctx);
                CastCtx.Current = prev;
                if (o.knockback && e != null) e.Knockback((EnemyView.Pos[k] - pos).normalized * 8f);
                SigilVfxSystem.Instance.Impact(EnemyView.Pos[k], o.ctx.color, 0.3f);
            }
            if (o.cooldown.Count > 40) o.cooldown.Clear();
        }
    }

    public void SetOrbit(SigilInstance sigil, CastCtx ctx, int level, float damage, float life, Color color, float strength)
    {
        int want = level >= 3 ? 2 : 1;
        float radius = level >= 2 ? 2.3f : 1.6f;
        float speed = level >= 2 ? 300f : 190f;
        int have = 0;
        foreach (var o in orbiters)
        {
            if (o.sigil != sigil) continue;
            o.life = life; o.ctx = ctx; o.damage = damage; o.radius = radius; o.speed = speed; o.knockback = level >= 3;
            have++;
        }
        for (int i = have; i < want; i++)
        {
            var o = new Orbiter
            {
                sigil = sigil, ctx = ctx, life = life, damage = damage, radius = radius, speed = speed,
                knockback = level >= 3, angle = i * 180f
            };
            o.sr = NewSprite(ProcSprites.Diamond != null ? ProcSprites.Diamond : ProcSprites.Orb, 9);
            o.sr.color = ctx.Tinted(color);
            o.sr.transform.localScale = Vector3.one * 0.38f;
            orbiters.Add(o);
        }
    }
}
