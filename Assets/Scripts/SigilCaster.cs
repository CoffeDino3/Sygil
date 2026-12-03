using System;
using System.Collections.Generic;
using UnityEngine;

public class CastOpts
{
    public float addPower;
    public float mulPower = 1f;
    public float timePower;
    public bool secondary;
    public bool noChain;
    public bool noTime;
    public bool hasOrigin;
    public Vector2 origin;
    public StatusSnapshot inherit;
}

public class SigilCaster : MonoBehaviour
{
    public static SigilCaster Instance { get; private set; }

    [Header("Starting loadout")]
    [SerializeField] private SigilKind[] startingSigils = { SigilKind.Bolt };
    [SerializeField] int maxSigils = 6;
    public float DamageMultiplier = 1f;
    public float CooldownMultiplier = 1f;
    public int BonusPierce = 0;
    public ShotFlags BonusFlags = ShotFlags.None;

    public readonly List<SigilInstance> Owned = new List<SigilInstance>();
    public event Action OnSigilsChanged;
    [SerializeField] private RuneKind[] startingRunes = { };
    public readonly List<RuneItem> RuneBag = new List<RuneItem>();
    public const float CrowdRange = 6.5f;
    public const float FreeCastGap = 0.3f;
    public int CountBonus;
    public float AreaMultiplier = 1f;
    public bool ShowRuneFx = true;
    static readonly RuneKind[] Kinds = (RuneKind[])Enum.GetValues(typeof(RuneKind));
    static readonly RuneKind[] Elementals = { RuneKind.Fire, RuneKind.Frost, RuneKind.Thunder, RuneKind.Venom, RuneKind.Gale };

    public int MaxSigils => maxSigils;
    public PlayerController Mover { get; private set; }
    public Health PlayerHealth { get; private set; }
    public CastCtx LastCtx { get; private set; }
    public float LastHurtTime = -999f;
    public string LastHurtType;
    SigilInstance lastCast;
    readonly int[] best = new int[RuneLibrary.KindCount];
    bool phoenixUsed;

    class Delayed { public float time; public Action action; }
    readonly List<Delayed> delayed = new List<Delayed>();
    readonly List<float> histT = new List<float>();
    readonly List<Vector2> histP = new List<Vector2>();
    float histTimer;
    class Buff { public SigilInstance sigil; public float until, speed, mitigation, spreadPower; }
    readonly List<Buff> buffs = new List<Buff>();
    readonly List<SigilInstance> pendingRemove = new List<SigilInstance>();
    float trampleTimer;

    private void Awake()
    {
        Instance = this;
        Mover = GetComponent<PlayerController>();
        PlayerHealth = GetComponent<Health>();
        ShotSystem.Instance.Owner = transform;
        ZoneSystem.Instance.Owner = transform;

        if (PlayerHealth != null)
        {
            PlayerHealth.Mitigation = IncomingDamageMul;
            PlayerHealth.TryRevive = PhoenixRevive;
            PlayerHealth.Damaged += HandleDamaged;
        }

        foreach (SigilKind kind in startingSigils)
            Learn(kind);
        foreach (RuneKind rk in startingRunes)
            RuneBag.Add(new RuneItem(rk));
        NotifyChanged();
    }

    private void OnEnable() { EnemyEvents.Died += HandleEnemyDied; }
    private void OnDisable() { EnemyEvents.Died -= HandleEnemyDied; }
    private void OnDestroy()
    {
        if (PlayerHealth != null) PlayerHealth.Damaged -= HandleDamaged;
        if (Instance == this) Instance = null;
    }

    public SigilInstance Find(SigilKind kind)
    {
        for (int i = 0; i < Owned.Count; i++)
            if (Owned[i].def.kind == kind) return Owned[i];
        return null;
    }
    public bool Has(SigilKind kind)
    {
        return Find(kind) != null;
    }
    public bool Learn(SigilKind kind)
    {
        if (Has(kind) || Owned.Count >= maxSigils) return false;
        SigilInstance s = new SigilInstance(SigilLibrary.Get(kind));
        s.timer = 0.4f;
        s.lastDropPos = transform.position;
        Owned.Add(s);
        NotifyChanged();
        return true;
    }
    public bool Upgrade(SigilKind kind)
    {
        SigilInstance s = Find(kind);
        if (s == null || s.level >= SigilInstance.MaxLevel) return false;

        s.level++;
        SigilUpgrade up = SigilUpgrades.Get(kind, s.level);
        if (up != null) up.Apply(s);
        NotifyChanged();
        return true;
    }

    public void AddRune(RuneKind kind, int level = 1)
    {
        RuneBag.Add(new RuneItem(kind, level));
        NotifyChanged();
    }

    public bool HasRune(RuneKind kind, int level)
    {
        foreach (RuneItem r in RuneBag) if (r.kind == kind && r.level == level) return true;
        foreach (SigilInstance s in Owned)
            foreach (RuneItem r in s.runes) if (r.kind == kind && r.level == level) return true;
        return false;
    }

    public SigilInstance OwnerOf(RuneItem rune)
    {
        foreach (SigilInstance s in Owned) if (s.runes.Contains(rune)) return s;
        return null;
    }

    public bool CanEquip(RuneItem rune, SigilInstance sigil)
    {
        if (rune == null || sigil == null || !RuneBag.Contains(rune)) return false;
        if (sigil.runes.Count >= sigil.RuneSlots) return false;
        foreach (RuneItem r in sigil.runes) if (r.kind == rune.kind) return false;
        return true;
    }

    public bool Equip(RuneItem rune, SigilInstance sigil)
    {
        if (!CanEquip(rune, sigil)) return false;
        RuneBag.Remove(rune);
        sigil.runes.Add(rune);
        NotifyChanged();
        return true;
    }

    public bool CanUnequip(RuneItem rune) => rune != null && rune.kind != RuneKind.Cursed;

    public bool Unequip(RuneItem rune, SigilInstance sigil)
    {
        if (sigil == null || !CanUnequip(rune)) return false;
        if (!sigil.runes.Remove(rune)) return false;
        RuneBag.Add(rune);
        NotifyChanged();
        return true;
    }

    public RuneItem CombinePartner(RuneItem rune)
    {
        if (rune == null || rune.level >= RuneLibrary.MaxLevel || !RuneBag.Contains(rune)) return null;
        foreach (RuneItem r in RuneBag)
            if (r != rune && r.kind == rune.kind && r.level == rune.level) return r;
        return null;
    }

    public bool Combine(RuneItem rune)
    {
        RuneItem partner = CombinePartner(rune);
        if (partner == null) return false;
        RuneBag.Remove(partner);
        rune.level++;
        NotifyChanged();
        return true;
    }

    public bool Move(SigilInstance sigil, int dir)
    {
        int i = Owned.IndexOf(sigil);
        int j = i + dir;
        if (i < 0 || j < 0 || j >= Owned.Count) return false;
        SigilInstance tmp = Owned[i];
        Owned[i] = Owned[j];
        Owned[j] = tmp;
        NotifyChanged();
        return true;
    }

    public bool Swap(SigilInstance a, SigilInstance b)
    {
        int i = Owned.IndexOf(a), j = Owned.IndexOf(b);
        if (i < 0 || j < 0 || i == j) return false;
        Owned[i] = b;
        Owned[j] = a;
        NotifyChanged();
        return true;
    }

    public bool CombineInto(RuneItem keep, RuneItem consume)
    {
        if (keep == null || consume == null || keep == consume) return false;
        if (!RuneBag.Contains(keep) || !RuneBag.Contains(consume)) return false;
        if (keep.kind != consume.kind || keep.level != consume.level || keep.level >= RuneLibrary.MaxLevel) return false;
        RuneBag.Remove(consume);
        keep.level++;
        NotifyChanged();
        return true;
    }

    public int CombineAll()
    {
        int merged = 0;
        bool again = true;
        while (again)
        {
            again = false;
            foreach (RuneItem r in new List<RuneItem>(RuneBag))
            {
                if (!RuneBag.Contains(r)) continue;
                RuneItem partner = CombinePartner(r);
                if (partner == null) continue;
                RuneBag.Remove(partner);
                r.level++;
                merged++;
                again = true;
            }
        }
        if (merged > 0) NotifyChanged();
        return merged;
    }

    static RuneItem FindRune(SigilInstance s, RuneKind kind)
    {
        foreach (var r in s.runes) if (r.kind == kind) return r;
        return null;
    }

    public RuneItem FindRuneAnywhere(RuneKind kind)
    {
        foreach (var s in Owned)
        {
            var r = FindRune(s, kind);
            if (r != null) return r;
        }
        return null;
    }

    static bool ConduitReaches(int level, int from, int to)
    {
        if (level >= 3) return true;
        if (level == 2) return Mathf.Abs(from - to) == 1;
        return to == from + 1;
    }

    static float ConduitStrength(int level) => level >= 3 ? 1f : level == 2 ? 0.65f : 0.5f;

    void NotifyChanged()
    {
        RebuildFx();
        OnSigilsChanged?.Invoke();
    }

    void RebuildFx()
    {
        int n = RuneLibrary.KindCount;
        var local = new RuneEffect[Owned.Count][];
        for (int i = 0; i < Owned.Count; i++)
        {
            var s = Owned[i];
            var arr = new RuneEffect[n];
            foreach (var r in s.runes)
                arr[(int)r.kind] = new RuneEffect { level = r.level, strength = 1f };
            local[i] = arr;
        }

        // read raw runes only so mimic cant loop
        for (int i = 0; i < Owned.Count; i++)
        {
            foreach (var m in Owned[i].runes)
            {
                if (m.kind != RuneKind.Mimic) continue;
                int j = i + 1 < Owned.Count ? i + 1 : i - 1;
                if (j < 0) continue;
                RuneItem nb = null;
                foreach (var r in Owned[j].runes)
                {
                    if (r.kind == RuneKind.Mimic || r.kind == RuneKind.Conduit) continue;
                    if (nb == null || r.level > nb.level) nb = r;
                }
                if (nb == null) continue;
                int lv = m.level == 1 ? 1 : m.level == 2 ? 2 : Mathf.Min(RuneLibrary.MaxLevel, nb.level + 1);
                if (lv > local[i][(int)nb.kind].level)
                    local[i][(int)nb.kind] = new RuneEffect { level = lv, strength = 1f };
            }
        }

        for (int me = 0; me < Owned.Count; me++)
        {
            var arr = (RuneEffect[])local[me].Clone();
            for (int i = 0; i < Owned.Count; i++)
            {
                if (i == me) continue;
                var conduit = FindRune(Owned[i], RuneKind.Conduit);
                if (conduit == null || !ConduitReaches(conduit.level, i, me)) continue;
                float st = ConduitStrength(conduit.level);
                for (int k = 0; k < n; k++)
                {
                    if (k == (int)RuneKind.Conduit) continue;
                    var o = local[i][k];
                    if (o.level == 0) continue;
                    if (o.level * st > arr[k].level * arr[k].strength)
                        arr[k] = new RuneEffect { level = o.level, strength = st };
                }
            }
            Owned[me].fx = arr;
            Owned[me].localFx = local[me];
        }

        for (int k = 0; k < n; k++) best[k] = 0;
        foreach (var s in Owned)
            foreach (var r in s.runes)
                if (r.level > best[(int)r.kind]) best[(int)r.kind] = r.level;

        var xp = PlayerXP.Instance;
        if (xp != null) xp.XpMultiplier = best[(int)RuneKind.Magnet] >= 3 ? 1.1f : 1f;
    }

    public RuneEffect RuneOf(SigilInstance s, RuneKind kind)
    {
        if (s.fx == null) RebuildFx();
        return s.fx[(int)kind];
    }

    public int LocalLevel(SigilInstance s, RuneKind kind)
    {
        if (s.localFx == null) RebuildFx();
        return s.localFx[(int)kind].level;
    }

    public int BestLevel(RuneKind kind) { return best[(int)kind]; }

    public int EnemiesNear(float range)
    {
        EnemyView.Refresh();
        Vector2 p = transform.position;
        float r2 = range * range;
        int n = 0;
        for (int k = 0; k < EnemyView.Count; k++)
            if ((EnemyView.Pos[k] - p).sqrMagnitude <= r2 && EnemyView.IsAlive(k) && !EnemyView.List[k].IsProp) n++;
        return n;
    }

    public bool LinkedByConduit(int i, int j)
    {
        if (i < 0 || j < 0 || i >= Owned.Count || j >= Owned.Count) return false;
        RuneItem a = FindRune(Owned[i], RuneKind.Conduit);
        RuneItem b = FindRune(Owned[j], RuneKind.Conduit);
        return (a != null && ConduitReaches(a.level, i, j)) || (b != null && ConduitReaches(b.level, j, i));
    }

    public bool LinkedByChain(int i)
    {
        return i >= 0 && i < Owned.Count && RuneOf(Owned[i], RuneKind.Chain).level > 0;
    }

    public List<string> RuneSummary(SigilInstance s)
    {
        List<string> lines = new List<string>();
        int me = Owned.IndexOf(s);
        foreach (RuneKind kind in Kinds)
        {
            RuneEffect e = RuneOf(s, kind);
            if (e.level == 0) continue;
            string via = FindRune(s, kind) != null ? "" : (LocalLevel(s, kind) > 0 ? " [via Mimic]" : " [via Conduit " + Mathf.RoundToInt(e.strength * 100f) + "%]");
            string body = "";
            switch (kind)
            {
                case RuneKind.Bounce:
                    body = "ricochets " + RuneLibrary.BounceCount(e) + "x";
                    if (e.level >= 3) body += ", +" + Mathf.RoundToInt(RuneLibrary.BounceGain(e) * 100f) + "% per bounce";
                    break;
                case RuneKind.Chain:
                    {
                        List<string> names = new List<string>();
                        int reach = RuneLibrary.ChainReach(e.level);
                        for (int k = 1; k <= reach && me + k < Owned.Count; k++) names.Add(Owned[me + k].def.name);
                        body = names.Count > 0 ? "triggers " + string.Join(", ", names) : "nothing to its right to trigger";
                        if (e.level >= 2) body += ", +" + Mathf.RoundToInt(RuneLibrary.ChainPower(e) * 100f) + "% power";
                        break;
                    }
                case RuneKind.Conduit:
                    {
                        List<string> names = new List<string>();
                        for (int i = 0; i < Owned.Count; i++)
                            if (i != me && ConduitReaches(e.level, me, i)) names.Add(Owned[i].def.name);
                        body = names.Count > 0 ? "shares its runes with " + string.Join(", ", names) + " at " + Mathf.RoundToInt(ConduitStrength(e.level) * 100f) + "%"
                                               : "no touching sigil to share with";
                        break;
                    }
                case RuneKind.Crowd:
                    {
                        int n = EnemiesNear(CrowdRange);
                        float add = Mathf.Min(n, RuneLibrary.CrowdMax(e.level)) * RuneLibrary.CrowdPer(e.level) * e.strength;
                        if (n <= 1 && e.level < 3) add -= 0.1f;
                        body = n + " enemies near: " + (add >= 0f ? "+" : "") + Mathf.RoundToInt(add * 100f) + "% power";
                        break;
                    }
                default:
                    body = RuneLibrary.Get(kind).levels[e.level - 1];
                    break;
            }
            lines.Add(RuneLibrary.Get(kind).name + " Lv" + e.level + ": " + body + via);
        }
        return lines;
    }

    float IncomingDamageMul()
    {
        float m = 1f - ItemSystem.Armor;
        int stone = best[(int)RuneKind.Stone];
        if (stone > 0) m *= 1f - 0.1f * stone;
        if (best[(int)RuneKind.Anchor] >= 2 && Mover != null && Mover.IsStill) m *= 0.8f;
        if (best[(int)RuneKind.LastBreath] >= 3 && PlayerHealth != null &&
            PlayerHealth.Current <= PlayerHealth.Max * 0.5f) m *= 0.85f;
        float now = Time.time;
        foreach (var b in buffs) if (b.until > now) m *= 1f - b.mitigation;
        return m;
    }

    public void Later(float delay, Action action)
    {
        delayed.Add(new Delayed { time = Time.time + delay, action = action });
    }

    public Vector2 PositionAgo(float seconds)
    {
        float target = Time.time - seconds;
        for (int i = histT.Count - 1; i >= 0; i--)
            if (histT[i] <= target) return histP[i];
        return histP.Count > 0 ? histP[0] : (Vector2)transform.position;
    }

    float BuffPowerFor(SigilInstance s)
    {
        float now = Time.time;
        float sum = 0f;
        int idx = Owned.IndexOf(s);
        foreach (Buff b in buffs)
        {
            if (b.until <= now || b.spreadPower <= 0f) continue;
            int bi = Owned.IndexOf(b.sigil);
            if (bi >= 0 && Mathf.Abs(bi - idx) == 1) sum += b.spreadPower;
        }
        return sum;
    }

    bool SharesRunes(SigilInstance a, SigilInstance b)
    {
        foreach (RuneItem ra in a.runes)
        {
            if (ra.kind == RuneKind.Kindred || ra.kind == RuneKind.Conduit) continue;
            foreach (RuneItem rb in b.runes) if (rb.kind == ra.kind) return true;
        }
        return false;
    }

    static float By(RuneEffect e, float a, float b, float c) => e.level <= 0 ? 0f : (e.level == 1 ? a : e.level == 2 ? b : c);

    CastCtx BeginCast(SigilInstance s, CastOpts o)
    {
        if (s.fx == null) RebuildFx();
        var ctx = new CastCtx { sigil = s, color = s.def.color };
        for (int i = 0; i < ctx.fx.Length; i++) { ctx.fx[i] = s.fx[i]; ctx.tint[i] = s.fx[i].level > 0 ? 0.45f : -1f; }
        ctx.inherit = o.inherit;
        if (o.hasOrigin) { ctx.hasOrigin = true; ctx.origin = o.origin; }
        Vector2 here = o.hasOrigin ? o.origin : (Vector2)transform.position;
        ctx.focus = here;

        RuneEffect wild = ctx.fx[(int)RuneKind.Wild];
        if (wild.level > 0)
        {
            var pool = new List<RuneKind>(Elementals);
            int picks = wild.level == 1 ? 1 : wild.level == 2 ? 2 : 3;
            for (int p = 0; p < picks && pool.Count > 0; p++)
            {
                int ix = UnityEngine.Random.Range(0, pool.Count);
                RuneKind k = pool[ix]; pool.RemoveAt(ix);
                int lv = wild.level == 1 ? 1 : wild.level == 2 ? 1 : (p == 0 ? 3 : 2);
                ctx.Set(k, lv, wild.strength);
                ctx.tint[(int)k] = 0.5f;
            }
        }

        if (ctx.fx[(int)RuneKind.Name].level > 0)
        {
            var it = FindRuneAnywhere(RuneKind.Name);
            if (it != null)
            {
                if (string.IsNullOrEmpty(it.namedType)) it.namedType = MostCommonEnemyType();
                ctx.namedType = it.namedType;
            }
        }

        var m = Mover;
        var hp = PlayerHealth;
        float hpFrac = hp != null ? hp.Current / Mathf.Max(1f, hp.Max) : 1f;
        bool still = m == null || m.IsStill;
        float now = Time.time;
        float add = 0f, mul = 1f;
        RuneEffect e;

        e = ctx.fx[(int)RuneKind.Anchor];
        if (e.level > 0) { if (still) { add += By(e, 0.5f, 1f, 1.5f) * e.strength; ctx.tint[(int)RuneKind.Anchor] = 1f; } else ctx.tint[(int)RuneKind.Anchor] = -1f; }
        e = ctx.fx[(int)RuneKind.Blood];
        if (e.level > 0) { add += By(e, 0.4f, 0.7f, 1f) * e.strength; ctx.tint[(int)RuneKind.Blood] = 0.7f; }
        e = ctx.fx[(int)RuneKind.Cursed];
        if (e.level > 0) { add += By(e, 0.4f, 0.7f, 1f) * e.strength; }
        e = ctx.fx[(int)RuneKind.Crowd];
        if (e.level > 0)
        {
            int n = EnemiesNear(CrowdRange);
            int max = RuneLibrary.CrowdMax(e.level);
            add += Mathf.Min(n, max) * RuneLibrary.CrowdPer(e.level) * e.strength;
            if (n <= 1 && e.level < 3) add -= 0.1f;
            ctx.tint[(int)RuneKind.Crowd] = n <= 0 ? -1f : Mathf.Clamp01(n / (float)max);
        }
        e = ctx.fx[(int)RuneKind.Harvest];
        if (e.level > 0)
        {
            int max = e.level == 1 ? 5 : e.level == 2 ? 8 : 10;
            int used = Mathf.Min(s.charges, max);
            add += used * By(e, 0.10f, 0.15f, 0.20f) * e.strength;
            ctx.tint[(int)RuneKind.Harvest] = used <= 0 ? -1f : used / (float)max;
        }
        e = ctx.fx[(int)RuneKind.Hollow];
        if (e.level > 0)
        {
            float need = e.level == 1 ? 0.999f : e.level == 2 ? 0.8f : 0.6f;
            bool on = hpFrac >= need;
            if (on && e.level >= 3 && hpFrac >= 0.999f) add += 0.3f * e.strength;
            ctx.tint[(int)RuneKind.Hollow] = on ? 0.6f : -1f;
        }
        e = ctx.fx[(int)RuneKind.Hush];
        if (e.level > 0) { add += By(e, 0.5f, 1f, 2f) * e.strength; ctx.stealth = true; }
        e = ctx.fx[(int)RuneKind.Kindred];
        if (e.level > 0)
        {
            int matches = 0;
            foreach (var o2 in Owned) if (o2 != s && SharesRunes(s, o2)) matches++;
            add += matches * By(e, 0.15f, 0.25f, 0.35f) * e.strength;
            ctx.tint[(int)RuneKind.Kindred] = matches <= 0 ? -1f : Mathf.Clamp01(matches / 3f);
        }
        e = ctx.fx[(int)RuneKind.LastBreath];
        if (e.level > 0)
        {
            float need = By(e, 0.3f, 0.4f, 0.5f);
            if (hpFrac <= need) { mul *= 1f + (By(e, 2f, 2.5f, 3f) - 1f) * e.strength; ctx.tint[(int)RuneKind.LastBreath] = 1f; }
            else ctx.tint[(int)RuneKind.LastBreath] = -1f;
        }
        e = ctx.fx[(int)RuneKind.LoneWolf];
        if (e.level > 0)
        {
            int empty = Mathf.Max(0, maxSigils - Owned.Count);
            add += empty * By(e, 0.2f, 0.3f, 0.4f) * e.strength;
            ctx.tint[(int)RuneKind.LoneWolf] = empty <= 0 ? -1f : empty / (float)maxSigils;
        }
        e = ctx.fx[(int)RuneKind.Oath];
        if (e.level > 0)
        {
            float bonus = OathBonus(e.level) * e.strength;
            add += bonus;
            ctx.tint[(int)RuneKind.Oath] = bonus <= 0f ? -1f : Mathf.Clamp01(bonus / (By(e, 0.3f, 0.5f, 0.8f)));
        }
        e = ctx.fx[(int)RuneKind.Stampede];
        if (e.level > 0)
        {
            float f = m != null ? m.SpeedFraction : 0f;
            add += f * By(e, 0.3f, 0.6f, 1f) * e.strength;
            ctx.tint[(int)RuneKind.Stampede] = f <= 0.05f ? -1f : f;
        }
        e = ctx.fx[(int)RuneKind.Tide];
        if (e.level > 0)
        {
            bool night = RuneEngine.IsNight;
            float v = night ? By(e, 0.2f, 0.35f, 0.5f) : By(e, -0.1f, 0f, 0.2f);
            add += v * e.strength;
            ctx.tint[(int)RuneKind.Tide] = night ? 0.8f : 0.3f;
        }
        if (o.timePower > 0f) { add += o.timePower; ctx.tint[(int)RuneKind.Time] = 0.8f; }
        e = ctx.fx[(int)RuneKind.Wake];
        if (e.level == 2 && o.hasOrigin) add += 0.3f * e.strength;
        e = ctx.fx[(int)RuneKind.Sacrifice];
        if (e.level > 0)
        {
            var it = FindRune(s, RuneKind.Sacrifice);
            if (it != null && it.fed) { add += By(e, 0.6f, 1f, 1.5f); ctx.tint[(int)RuneKind.Sacrifice] = 0.8f; }
            else ctx.tint[(int)RuneKind.Sacrifice] = -1f;
        }
        e = ctx.fx[(int)RuneKind.Fading];
        if (e.level > 0)
        {
            var it = FindRune(s, RuneKind.Fading);
            int max = e.level == 1 ? 10 : 12;
            int uses = it != null ? it.uses : 0;
            add += uses * By(e, 0.10f, 0.15f, 0.20f) * e.strength;
            ctx.tint[(int)RuneKind.Fading] = Mathf.Clamp01(uses / (float)max);
        }
        foreach (var p in Owned)
        {
            if (p == s || LocalLevel(p, RuneKind.Parasite) <= 0) continue;
            float pct = By(p.localFx[(int)RuneKind.Parasite], 0.10f, 0.15f, 0.20f);
            mul *= 1f - pct;
            p.parasitePool += s.def.damage * DamageMultiplier * pct * 4f;
            ctx.tint[(int)RuneKind.Parasite] = 0.35f;
        }
        if (s.returnUntil > now) add += s.returnBuff;
        add += BuffPowerFor(s);
        add += o.addPower;

        e = ctx.fx[(int)RuneKind.Rhythm];
        if (e.level > 0 && !o.secondary && RhythmReady(s, e.level))
        {
            mul *= 2f; ctx.free = true; ctx.tint[(int)RuneKind.Rhythm] = 1f;
        }
        else if (e.level > 0) ctx.tint[(int)RuneKind.Rhythm] = -1f;

        e = ctx.fx[(int)RuneKind.Void];
        if (e.level > 0)
        {
            float sw = By(e, 0.3f, 0.4f, 0.5f);
            mul *= 1f + UnityEngine.Random.Range(-sw, sw);
        }
        mul *= o.mulPower;

        if (ShowRuneFx) ComputeModelTint(ctx);
        ctx.power = Mathf.Max(0.05f, (1f + add) * mul);
        ctx.baseDamage = s.def.damage * s.LevelMul * DamageMultiplier * (1f + ZoneSystem.AuraDamage) * ctx.power;
        return ctx;
    }

    void ComputeModelTint(CastCtx ctx)
    {
        float r = 0f, g = 0f, b = 0f, w = 0f, top = 0f;
        for (int i = 0; i < ctx.tint.Length; i++)
        {
            if (ctx.tint[i] < 0f || ctx.fx[i].level <= 0) continue;
            float k = Mathf.Max(0.05f, ctx.tint[i]);
            Color c = RuneLibrary.Get((RuneKind)i).color;
            float wt = k * k; // squared so dominant rune wins
            r += c.r * wt; g += c.g * wt; b += c.b * wt; w += wt;
            if (k > top) top = k;
        }
        if (w <= 0f) return;
        Color mix = new Color(r / w, g / w, b / w, 1f);
        Color.RGBToHSV(mix, out float h, out float sat, out float val);
        if (sat > 0.12f) sat = Mathf.Clamp01(sat * 1.25f + 0.1f);
        val = Mathf.Max(val, 0.95f);
        mix = Color.HSVToRGB(h, sat, val);
        ctx.runeTint = mix;
        ctx.runeTintAmount = Mathf.Lerp(CastCtx.MinTint, CastCtx.MaxTint, Mathf.Clamp01(top));
    }

    bool RhythmReady(SigilInstance s, int level)
    {
        int every = level == 1 ? 4 : 3;
        return (s.castCount + 1) % every == 0;
    }

    float OathBonus(int level)
    {
        float since = Time.time - LastHurtTime;
        int steps = Mathf.FloorToInt(since / 5f);
        float per = level == 1 ? 0.05f : level == 2 ? 0.08f : 0.10f;
        float max = level == 1 ? 0.3f : level == 2 ? 0.5f : 0.8f;
        return Mathf.Min(max, steps * per);
    }

    string MostCommonEnemyType()
    {
        EnemyView.Refresh();
        Dictionary<string, int> counts = new Dictionary<string, int>();
        string bestType = null; int bestCount = 0;
        for (int k = 0; k < EnemyView.Count; k++)
        {
            if (!EnemyView.IsAlive(k)) continue;
            if (EnemyView.List[k].IsProp) continue;
            string t = EnemyView.List[k].TypeId;
            int c; counts.TryGetValue(t, out c); c++;
            counts[t] = c;
            if (c > bestCount) { bestCount = c; bestType = t; }
        }
        return bestType;
    }

    public bool CastSigil(SigilInstance s, CastOpts o)
    {
        if (s.disabledUntil > Time.time) return false;
        CastCtx ctx = BeginCast(s, o);
        CastCtx prev = CastCtx.Current;
        bool prevOnly = EnemyView.OnlyUnaware, prevLost = EnemyView.UnawareIncludesLostSight, prevMute = SigilVfxSystem.Muted;
        CastCtx.Current = ctx;
        bool ok = false;
        try
        {
            if (ctx.stealth)
            {
                EnemyView.OnlyUnaware = true;
                EnemyView.UnawareIncludesLostSight = ctx.Lv(RuneKind.Hush) >= 2;
                SigilVfxSystem.Muted = true;
            }
            if (LocalLevel(s, RuneKind.Inverse) > 0) ok = InverseCast(s, ctx);
            else ok = SigilCasts.Cast(this, s);
            if (ok) RuneEngine.AfterCast(this, s, ctx);
        }
        finally
        {
            CastCtx.Current = prev;
            EnemyView.OnlyUnaware = prevOnly;
            EnemyView.UnawareIncludesLostSight = prevLost;
            SigilVfxSystem.Muted = prevMute;
        }
        LastCtx = ctx;
        if (ok) PostCast(s, ctx, o);
        return ok;
    }

    void PostCast(SigilInstance s, CastCtx ctx, CastOpts o)
    {
        if (o.secondary) return;

        s.castCount++;
        RuneEffect e;
        e = ctx.fx[(int)RuneKind.Blood];
        if (e.level > 0 && PlayerHealth != null) PlayerHealth.Spend(PlayerHealth.Max * 0.03f);
        if (ctx.fx[(int)RuneKind.Harvest].level > 0) s.charges = 0;

        e = ctx.fx[(int)RuneKind.Fading];
        if (e.level > 0)
        {
            var it = FindRune(s, RuneKind.Fading);
            if (it != null)
            {
                it.uses++;
                int max = it.level == 1 ? 10 : 12;
                if (it.uses >= max) FadeAway(s, it);
            }
        }
        if (ctx.free && ctx.Lv(RuneKind.Rhythm) >= 3)
        {
            int idx = Owned.IndexOf(s);
            var nb = new List<SigilInstance>();
            if (idx > 0) nb.Add(Owned[idx - 1]);
            if (idx >= 0 && idx < Owned.Count - 1) nb.Add(Owned[idx + 1]);
            if (nb.Count > 0)
            {
                var t = nb[UnityEngine.Random.Range(0, nb.Count)];
                if (t.def.kind != SigilKind.Spirit && t.def.kind != SigilKind.Reprise)
                    CastSigil(t, new CastOpts { secondary = true, noChain = true });
            }
        }
        e = ctx.fx[(int)RuneKind.Echo];
        if (e.level > 0)
        {
            float pct = (e.level == 1 ? 0.5f : 0.75f) * e.strength;
            Later(0.5f, () => EchoCast(s, pct, o));
            if (e.level >= 3) Later(1.0f, () => EchoCast(s, pct, o));
        }
        e = ctx.fx[(int)RuneKind.Anchor];
        if (e.level >= 3 && Mover != null && Mover.IsStill)
            Later(0.2f, () => CastSigil(s, new CastOpts { secondary = true, noChain = true }));
        if (!o.noChain) TriggerChain(s, 0);
    }

    void EchoCast(SigilInstance s, float pct, CastOpts original)
    {
        if (!Owned.Contains(s)) return;
        CastOpts o = new CastOpts { mulPower = pct, secondary = true, noChain = true, hasOrigin = original.hasOrigin, origin = original.origin };
        CastSigil(s, o);
    }

    void FadeAway(SigilInstance s, RuneItem it)
    {
        s.runes.Remove(it);
        if (it.level >= 3)
        {
            float dmg = Mathf.Max(1f, s.def.damage) * DamageMultiplier * 6f;
            RuneEngine.BurstNeutral(transform.position, 5.5f, dmg, it.Def.color, 9f);
        }
        NotifyChanged();
    }

    bool InverseCast(SigilInstance s, CastCtx ctx)
    {
        int lv = LocalLevel(s, RuneKind.Inverse);
        Buff b = null;
        foreach (Buff x in buffs) if (x.sigil == s) b = x;
        if (b == null) { b = new Buff { sigil = s }; buffs.Add(b); }
        b.until = Time.time + (lv == 1 ? 3f : 5f);
        b.speed = lv == 1 ? 0.12f : 0.20f;
        b.mitigation = lv == 1 ? 0.08f : 0.15f;
        b.spreadPower = lv >= 3 ? 0.25f : 0f;
        SigilVfxSystem.Instance.Cast(transform.position, ctx.color, 0.9f);
        return true;
    }

    void TriggerChain(SigilInstance src, int depth)
    {
        if (depth > 3) return;
        RuneEffect e = RuneOf(src, RuneKind.Chain);
        if (e.level == 0) return;
        int idx = Owned.IndexOf(src);
        int reach = RuneLibrary.ChainReach(e.level);
        float bonus = RuneLibrary.ChainPower(e);
        for (int k = 1; k <= reach; k++)
        {
            int j = idx + k;
            if (j >= Owned.Count) break;
            SigilInstance t = Owned[j];
            if (t.def.kind == SigilKind.Spirit || t.def.kind == SigilKind.Reprise) continue;
            bool ok = CastSigil(t, new CastOpts { addPower = bonus, secondary = true, noChain = true });
            if (!ok) continue;
            SigilVfxSystem.Instance.Cast(transform.position, t.def.color, 0.6f);
            TriggerChain(t, depth + 1);
        }
    }

    bool PrimaryCast(SigilInstance s, out float cooldown)
    {
        cooldown = CooldownOf(s);
        Vector2 p = transform.position;

        int hush = LocalLevel(s, RuneKind.Hush);
        if (hush > 0 && !EnemyView.AnyUnaware(p, 14f, hush >= 2)) return false;

        TrySacrifice(s);

        int time = LocalLevel(s, RuneKind.Time);
        if (time > 0)
        {
            int near = EnemyView.Nearest(p, 12f);
            if (near < 0) return false;
            if (time >= 2) RuneEngine.SlowArea(EnemyView.Pos[near], 3f, 0.4f, 1.2f);
            float tp = time == 1 ? 0.3f : time == 2 ? 0.6f : 1f;
            Later(1f, () => DelayedCast(s, tp, time));
            cooldown = FinalCooldown(s, cooldown, null);
            return true;
        }

        bool ok = RunWithWake(s, new CastOpts());
        if (ok) cooldown = FinalCooldown(s, cooldown, LastCtx);
        return ok;
    }

    bool RunWithWake(SigilInstance s, CastOpts baseOpts)
    {
        int wake = LocalLevel(s, RuneKind.Wake);
        if (wake <= 0) return CastSigil(s, baseOpts);
        bool ok = false;
        if (wake == 1 || wake >= 3)
        {
            var o = Clone(baseOpts); o.hasOrigin = true; o.origin = PositionAgo(1f);
            ok |= CastSigil(s, o);
        }
        if (wake >= 2)
        {
            var o = Clone(baseOpts); o.hasOrigin = true; o.origin = PositionAgo(2f);
            if (wake >= 3) o.secondary = true;
            ok |= CastSigil(s, o);
        }
        return ok;
    }

    static CastOpts Clone(CastOpts o)
    {
        return new CastOpts
        {
            addPower = o.addPower, mulPower = o.mulPower, timePower = o.timePower, secondary = o.secondary,
            noChain = o.noChain, noTime = o.noTime, hasOrigin = o.hasOrigin, origin = o.origin, inherit = o.inherit
        };
    }

    void DelayedCast(SigilInstance s, float timePower, int timeLevel)
    {
        if (!Owned.Contains(s)) return;
        var o = new CastOpts { timePower = timePower, noTime = true };
        bool ok = RunWithWake(s, o);
        if (ok && timeLevel >= 3)
        {
            var ctx = LastCtx;
            Later(1f, () =>
            {
                if (ctx != null && ctx.kills == 0 && Owned.Contains(s))
                {
                    SigilVfxSystem.Instance.Cast(transform.position, Color.white, 1f);
                    CastSigil(s, new CastOpts { timePower = timePower, secondary = true, noChain = true, noTime = true });
                }
            });
        }
    }

    float FinalCooldown(SigilInstance s, float cooldown, CastCtx ctx)
    {
        bool free = ctx != null && ctx.free;
        int hollow = LocalLevel(s, RuneKind.Hollow);
        if (hollow > 0 && PlayerHealth != null)
        {
            float need = hollow == 1 ? 0.999f : hollow == 2 ? 0.8f : 0.6f;
            if (PlayerHealth.Current / Mathf.Max(1f, PlayerHealth.Max) >= need) free = true;
        }
        int debt = LocalLevel(s, RuneKind.Debt);
        if (debt > 0)
        {
            if (debt >= 3)
            {
                if (!s.debtPending)
                {
                    s.debtPending = true;
                    free = true;
                    float owed = CooldownOf(s) * 1.5f;
                    Later(10f, () => { s.debtPending = false; s.timer += owed; });
                }
            }
            else if (s.debtOwed)
            {
                s.debtOwed = false;
                cooldown *= debt == 1 ? 2f : 1.5f;
            }
            else if (!free)
            {
                s.debtOwed = true;
                free = true;
            }
        }
        if (free) cooldown = FreeCastGap;
        return cooldown;
    }

    void TrySacrifice(SigilInstance s)
    {
        int lv = LocalLevel(s, RuneKind.Sacrifice);
        if (lv <= 0) return;
        var it = FindRune(s, RuneKind.Sacrifice);
        if (it == null || it.fed) return;
        int idx = Owned.IndexOf(s);
        SigilInstance victim = null;
        if (idx + 1 < Owned.Count) victim = Owned[idx + 1];
        else if (idx - 1 >= 0) victim = Owned[idx - 1];
        if (victim == null || pendingRemove.Contains(victim)) return;
        it.fed = true;
        victim.disabledUntil = float.MaxValue;
        pendingRemove.Add(victim);
        RuneItem keep = null;
        foreach (var r in victim.runes) if (keep == null || r.level > keep.level) keep = r;
        if (lv >= 3 && keep != null) RuneBag.Add(keep);
        victim.runes.Clear();
        SigilVfxSystem.Instance.Shockwave(transform.position, new Color(0.65f, 0.12f, 0.3f), 2f);
    }

    public bool TriggerCast(SigilInstance s, float mulPower, StatusSnapshot inherit)
    {
        if (s.disabledUntil > Time.time) return false;
        return CastSigil(s, new CastOpts { mulPower = mulPower, inherit = inherit, noTime = true });
    }

    public void NoteKill(EnemyChase t, Vector2 pos, CastCtx ctx)
    {
        float now = Time.time;
        bool wasMarked = t.Status != null && t.Status.IsMarked;
        for (int i = 0; i < Owned.Count; i++)
        {
            var s = Owned[i];
            if (s.disabledUntil > now) continue;

            var h = RuneOf(s, RuneKind.Harvest);
            if (h.level > 0)
            {
                int max = h.level == 1 ? 5 : h.level == 2 ? 8 : 10;
                s.charges = Mathf.Min(max, s.charges + 1);
                if (h.level >= 3 && s.charges >= max && !s.harvestPopping)
                {
                    s.harvestPopping = true;
                    var cap = s;
                    Later(0.05f, () =>
                    {
                        cap.harvestPopping = false;
                        if (Owned.Contains(cap) && cap.charges >= max) CastSigil(cap, new CastOpts { secondary = false, noTime = true });
                    });
                }
            }

            int sc = LocalLevel(s, RuneKind.Scavenger);
            if (sc > 0 && s.timer <= 0f && s.def.kind != SigilKind.Spirit && s.def.kind != SigilKind.Reprise)
            {
                s.timer = CooldownOf(s);
                var snap = t.Status != null ? t.Status.Snapshot() : null;
                var cap = s;
                float mul = sc == 1 ? 1f : sc == 2 ? 1.25f : 1.5f;
                int times = sc >= 3 ? 2 : 1;
                Later(0.05f, () =>
                {
                    if (!Owned.Contains(cap)) return;
                    bool any = false;
                    for (int n = 0; n < times; n++) any |= TriggerCast(cap, mul, snap);
                    if (any) cap.timer = CooldownOf(cap);
                });
            }
        }
        if (wasMarked && best[(int)RuneKind.Beacon] >= 3)
            foreach (var s in Owned) s.timer -= 1f;
    }

    void HandleDamaged(float amount, EnemyChase source)
    {
        float since = Time.time - LastHurtTime;
        if (best[(int)RuneKind.Oath] >= 3)
        {
            float bonus = OathBonusAt(since);
            if (bonus > 0.05f)
            {
                float dmg = (1f + bonus * 5f) * DamageMultiplier * 2f;
                RuneEngine.BurstNeutral(transform.position, 3.8f, dmg, RuneLibrary.Get(RuneKind.Oath).color, 8f);
            }
        }
        LastHurtTime = Time.time;
        if (source != null) LastHurtType = source.TypeId;

        for (int i = 0; i < Owned.Count; i++)
        {
            var s = Owned[i];
            if (s.disabledUntil > Time.time) continue;

            int om = LocalLevel(s, RuneKind.Omen);
            if (om > 0 && s.timer <= 0f)
            {
                float mul = om == 1 ? 1f : om == 2 ? 1.5f : 2f;
                if (TriggerCast(s, mul, null))
                {
                    s.timer = CooldownOf(s);
                    if (om >= 3) PlayerHealth.GrantInvulnerability(0.5f);
                }
            }

            var th = RuneOf(s, RuneKind.Thorns);
            if (th.level > 0 && source != null && source.Health != null && source.Health.Current > 0f)
            {
                var tctx = BeginCast(s, new CastOpts { secondary = true });
                float dmg = tctx.baseDamage * By(th, 1f, 1.5f, 2f) * th.strength;
                var prev = CastCtx.Current;
                CastCtx.Current = tctx;
                Damage.HitAs(source, dmg, tctx);
                CastCtx.Current = prev;
                if (th.level >= 2 && source != null) source.Knockback(((Vector2)source.Position - (Vector2)transform.position).normalized * 5f);
                if (th.level >= 3) RuneEngine.BurstNeutral(transform.position, 2.2f, dmg * 0.6f, RuneLibrary.Get(RuneKind.Thorns).color, 6f);
            }
        }
    }

    float OathBonusAt(float sinceHit) => Mathf.Min(0.8f, Mathf.FloorToInt(sinceHit / 5f) * 0.10f);

    bool PhoenixRevive()
    {
        if (phoenixUsed) return false;
        SigilInstance holder = null; int lv = 0;
        foreach (var s in Owned)
        {
            if (s.disabledUntil > Time.time) continue;
            int l = LocalLevel(s, RuneKind.Phoenix);
            if (l > lv) { lv = l; holder = s; }
        }
        if (holder == null) return false;
        phoenixUsed = true;
        PlayerHealth.SetFraction(lv == 1 ? 0.3f : 0.5f);
        PlayerHealth.GrantInvulnerability(1.5f);
        if (lv >= 2) RuneEngine.BurstNeutral(transform.position, 16f, 60f, RuneLibrary.Get(RuneKind.Phoenix).color, 10f);
        else RuneEngine.BurstNeutral(transform.position, 3f, 8f, RuneLibrary.Get(RuneKind.Phoenix).color, 8f);
        if (lv >= 3) holder.disabledUntil = Time.time + 60f;
        else pendingRemove.Add(holder);
        return true;
    }

    public float DamageOf(SigilInstance s)
    {
        var c = CastCtx.Current;
        float power = (c != null && c.sigil == s) ? c.power : 1f;
        return s.def.damage * s.LevelMul * DamageMultiplier * (1f + ZoneSystem.AuraDamage) * power;
    }

    public float GaleSpeed(SigilInstance s)
    {
        var x = CastCtx.Current;
        var g = (x != null && x.sigil == s) ? x.Get(RuneKind.Gale) : RuneOf(s, RuneKind.Gale);
        return g.level <= 0 ? 0f : By(g, 0.2f, 0.4f, 0.6f) * g.strength;
    }

    public float CooldownOf(SigilInstance s) => s.def.cooldown * CooldownMultiplier;
    public float RadiusOf(SigilInstance s) => s.def.radius * AreaMultiplier;
    public int CountOf(SigilInstance s) => s.def.count + CountBonus;

    bool Repeat(SigilInstance s)
    {
        if (lastCast == null) return false;
        bool any = false;
        int n = Mathf.Max(1, CountOf(s));
        for (int k = 0; k < n; k++)
            any |= CastSigil(lastCast, new CastOpts { addPower = s.echoPower, secondary = true, noChain = true });
        return any;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float now = Time.time;

        histTimer -= dt;
        if (histTimer <= 0f)
        {
            histTimer = 0.1f;
            histT.Add(now); histP.Add(transform.position);
            while (histT.Count > 0 && histT[0] < now - 2.6f) { histT.RemoveAt(0); histP.RemoveAt(0); }
        }

        for (int i = 0; i < delayed.Count; i++)
        {
            if (delayed[i].time > now) continue;
            var a = delayed[i].action;
            delayed.RemoveAt(i);
            i--;
            a();
        }

        UpdatePassives(dt, now);

        float castDt = dt * (1f + ZoneSystem.AuraCast);
        for (int i = 0; i < Owned.Count; i++)
        {
            var s = Owned[i];
            if (s.disabledUntil > now) continue;
            var swift = RuneOf(s, RuneKind.Swift);
            float speed = 1f + (swift.level > 0 ? By(swift, 0.15f, 0.30f, 0.50f) * swift.strength : 0f);
            s.timer -= castDt * speed;
            if (s.def.kind == SigilKind.Spirit)
            {
                if (s.timer < 0f) s.timer = 0f;
                continue;
            }

            if (s.timer > 0f) continue;
            if (LocalLevel(s, RuneKind.Omen) > 0 || LocalLevel(s, RuneKind.Scavenger) > 0) { s.timer = 0f; continue; }

            bool cast;
            float cooldown = CooldownOf(s);
            if (s.def.kind == SigilKind.Reprise) cast = Repeat(s);
            else cast = PrimaryCast(s, out cooldown);

            if (cast)
            {
                if (s.def.kind == SigilKind.Reprise) SigilVfxSystem.Instance.Cast(transform.position, Color.white, 0.9f);
                s.timer = cooldown;
                if (s.def.kind != SigilKind.Reprise) lastCast = s;
                KindredSync(s);
            }
            else s.timer = 0f;
        }

        if (pendingRemove.Count > 0)
        {
            foreach (var r in pendingRemove) Owned.Remove(r);
            pendingRemove.Clear();
            NotifyChanged();
        }
    }

    void KindredSync(SigilInstance s)
    {
        var k = RuneOf(s, RuneKind.Kindred);
        if (k.level < 3) return;
        foreach (var o in Owned)
            if (o != s && SharesRunes(s, o) && o.def.kind != SigilKind.Spirit) o.timer = s.timer;
    }

    void UpdatePassives(float dt, float now)
    {
        float speedMul = 1f;
        if (best[(int)RuneKind.LoneWolf] >= 3) speedMul += 0.15f;
        for (int i = buffs.Count - 1; i >= 0; i--)
        {
            if (buffs[i].until <= now) { buffs.RemoveAt(i); continue; }
            speedMul += buffs[i].speed;
        }
        if (Mover != null) Mover.RuneSpeedMultiplier = speedMul;

        bool still = Mover == null || Mover.IsStill;

        foreach (var s in Owned)
        {
            var st = RuneOf(s, RuneKind.Static);
            if (st.level <= 0) continue;
            if (!still)
            {
                float rate = st.level == 1 ? 1f : st.level == 2 ? 1.5f : 2f;
                s.charge += rate * st.strength * dt;
            }
            else if (s.charge >= 2f)
            {
                float k = st.level == 1 ? 0.35f : 0.55f;
                float dmg = Mathf.Max(0.5f, s.def.damage) * DamageMultiplier * s.charge * k;
                float rad = Mathf.Clamp(1.6f + s.charge * 0.12f, 1.6f, 4.5f);
                Vector2 pp = transform.position;
                RuneEngine.BurstNeutral(pp, rad, dmg, RuneLibrary.Get(RuneKind.Static).color, 6f);
                if (st.level >= 3) RuneEngine.StaticChain(pp, dmg * 0.6f, 4);
                s.charge = 0f;
            }
            else if (still) s.charge = 0f;
        }

        if (best[(int)RuneKind.Stampede] >= 3 && Mover != null && Mover.SpeedFraction > 0.7f)
        {
            trampleTimer -= dt;
            if (trampleTimer <= 0f)
            {
                trampleTimer = 0.15f;
                EnemyView.Refresh();
                Vector2 p = transform.position;
                for (int k = 0; k < EnemyView.Count; k++)
                {
                    if (!EnemyView.IsAlive(k)) continue;
                    if ((EnemyView.Pos[k] - p).sqrMagnitude > 0.8f * 0.8f) continue;
                    var e = EnemyView.List[k];
                    if (e.IsBoss || e.IsElite) continue;
                    bool weak = e.Health.Max <= 5f || e.Health.Current <= e.Health.Max * 0.3f;
                    if (!weak) continue;
                    SigilVfxSystem.Instance.Impact(EnemyView.Pos[k], RuneLibrary.Get(RuneKind.Stampede).color, 0.4f);
                    Damage.HitSecondary(e, e.Health.Current + 1f, CastCtx.Neutral);
                }
            }
        }
    }

    private void HandleEnemyDied(Vector2 position)
    {
        for (int i = 0; i < Owned.Count; i++)
        {
            var s = Owned[i];
            if (s.def.kind != SigilKind.Spirit || s.disabledUntil > Time.time) continue;
            var o = new CastOpts { secondary = true, noChain = true };
            var ctx = BeginCast(s, o);
            var prev = CastCtx.Current;
            CastCtx.Current = ctx;
            SigilCasts.Spirits(this, s, position);
            CastCtx.Current = prev;
        }
    }
}
