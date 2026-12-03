using System.Collections.Generic;
using UnityEngine;

public static class RuneEngine
{
    static SigilCaster C => SigilCaster.Instance;
    static int overflowDepth;

    public const float DayLength = 60f;
    public static bool IsNight => Time.timeSinceLevelLoad % (DayLength * 2f) >= DayLength;

    static float By(int lv, float a, float b, float c) => lv <= 0 ? 0f : lv == 1 ? a : lv == 2 ? b : c;
    static Color ColorOf(RuneKind k) => RuneLibrary.Get(k).color;

    public static void BurstNeutral(Vector2 pos, float radius, float damage, Color color, float knock)
    {
        CastCtx prev = CastCtx.Current;
        CastCtx.Current = CastCtx.Neutral;
        ZoneSystem.Instance.Burst(pos, radius, damage, color, false, knock);
        CastCtx.Current = prev;
    }

    public static void SlowArea(Vector2 pos, float radius, float amount, float seconds)
    {
        EnemyView.Refresh();
        for (int k = 0; k < EnemyView.Count; k++)
        {
            if (!EnemyView.IsAlive(k)) continue;
            if ((EnemyView.Pos[k] - pos).sqrMagnitude > radius * radius) continue;
            EnemyView.List[k].ApplySlow(amount, seconds);
        }
        SigilVfxSystem.Instance.Emit(ProcSprites.Ring, pos, Vector2.one * radius * 0.4f, Vector2.one * radius,
            0f, 0f, new Color(0.88f, 0.76f, 0.99f, 0.7f), 0.5f, Vector2.zero, 5);
    }

    static void Nearest(Vector2 from, float range, int count, EnemyChase exclude, List<EnemyChase> result)
    {
        result.Clear();
        EnemyView.Refresh();
        for (int n = 0; n < count; n++)
        {
            int bestK = -1; float bestSqr = range * range;
            for (int k = 0; k < EnemyView.Count; k++)
            {
                if (!EnemyView.IsAlive(k)) continue;
                var e = EnemyView.List[k];
                if (e == exclude || e.IsProp || result.Contains(e)) continue;
                float sq = (EnemyView.Pos[k] - from).sqrMagnitude;
                if (sq < bestSqr) { bestSqr = sq; bestK = k; }
            }
            if (bestK < 0) break;
            result.Add(EnemyView.List[bestK]);
        }
    }
    static readonly List<EnemyChase> tmp = new List<EnemyChase>();

    static void Arc(Vector2 a, Vector2 b, Color color)
    {
        for (int i = 1; i < 5; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, i / 5f) + Random.insideUnitCircle * 0.12f;
            SigilVfxSystem.Instance.Emit(ProcSprites.Star, p, Vector2.one * 0.2f, Vector2.zero, Random.Range(0f, 90f), 120f,
                new Color(color.r, color.g, color.b, 0.9f), 0.15f, Vector2.zero, 14);
        }
    }

    public static void StaticChain(Vector2 from, float damage, int targets)
    {
        Nearest(from, 6f, targets, null, tmp);
        Vector2 last = from;
        foreach (var e in new List<EnemyChase>(tmp))
        {
            if (e == null) continue;
            Arc(last, e.Position, ColorOf(RuneKind.Static));
            Damage.HitSecondary(e, damage, CastCtx.Neutral);
            last = e.Position;
        }
    }

    public static float ModifyHit(CastCtx ctx, EnemyChase t, float amount)
    {
        var st = t.Status;
        float now = Time.time;
        RuneEffect e;

        e = ctx.Get(RuneKind.Name);
        if (e.level > 0 && !string.IsNullOrEmpty(ctx.namedType))
        {
            if (t.TypeId == ctx.namedType)
            {
                amount *= 1f + By(e.level, 1f, 2f, 3f) * e.strength;
                if (e.level >= 3 && st != null) st.bonusLoot = Mathf.Max(st.bonusLoot, 2);
            }
            else if (e.level == 1) amount *= 1f - 0.3f * e.strength;
        }

        e = ctx.Get(RuneKind.Grudge);
        if (e.level > 0 && C != null && !string.IsNullOrEmpty(C.LastHurtType) && t.TypeId == C.LastHurtType)
        {
            amount *= 1f + By(e.level, 0.3f, 0.6f, 1f) * e.strength;
            if (e.level >= 3 && st != null) st.bonusLoot = Mathf.Max(st.bonusLoot, 1);
        }

        e = ctx.Get(RuneKind.Rot);
        if (e.level > 0 && st != null)
        {
            float rate = By(e.level, 0.05f, 0.08f, 0.12f) * e.strength;
            if (!st.rotting || now - st.rotLast > 4f) st.rotStart = now;
            st.rotting = true; st.rotLast = now; st.rotSpreads = e.level >= 3;
            amount *= 1f + Mathf.Min(3f, rate * (now - st.rotStart));
        }

        e = ctx.Get(RuneKind.Void);
        if (e.level >= 2 && st != null && st.CanRoll(ref st.rollVoid))
        {
            float r = Random.value;
            if (e.level >= 3 && r < 0.2f && !t.IsBoss)
            {
                SigilVfxSystem.Instance.Impact(t.Position, ColorOf(RuneKind.Void), 0.8f);
                return t.Health.Current + 1000f;
            }
            if (r < (e.level >= 3 ? 0.3f : 0.1f)) amount *= 3f;
        }
        return amount;
    }

    public static void OnHit(CastCtx ctx, EnemyChase t, float amount)
    {
        if (ctx == CastCtx.Neutral || ctx.sigil == null) return;
        var st = t.Status;
        if (st == null) return;
        var c = C;
        var s = ctx.sigil;
        float now = Time.time;
        Vector2 tp = t.Position;
        RuneEffect e;

        if (ctx.inherit != null) st.Apply(ctx.inherit, ctx);

        e = ctx.Get(RuneKind.Fire);
        if (e.level > 0) st.Ignite(ctx, amount * By(e.level, 0.3f, 0.5f, 0.5f) * e.strength, e.level == 1 ? 3f : 5f, e.level >= 3);

        e = ctx.Get(RuneKind.Frost);
        if (e.level > 0) st.AddChill(ctx, By(e.level, 0.2f, 0.35f, 0.5f) * e.strength, e.level);

        e = ctx.Get(RuneKind.Venom);
        if (e.level > 0)
            st.Poison(ctx, 1, Mathf.RoundToInt(By(e.level, 3f, 5f, 8f)), amount * 0.18f * e.strength, e.level >= 2, e.level >= 3, 4f);

        e = ctx.Get(RuneKind.Thunder);
        if (e.level > 0) Thunder(ctx, t, amount, e);

        e = ctx.Get(RuneKind.Frenzy);
        if (e.level > 0) st.Frenzy(ctx, By(e.level, 2f, 4f, 6f), e.level >= 2 ? 0.3f : 0f, e.level >= 3);

        e = ctx.Get(RuneKind.Banish);
        if (e.level > 0 && st.CanRoll(ref st.rollBanish) && Random.value < By(e.level, 0.05f, 0.10f, 0.15f) * e.strength)
            Banish(t, e.level);

        Vector2 away = c != null ? (tp - (Vector2)c.transform.position) : Vector2.up;
        if (away.sqrMagnitude < 0.01f) away = Random.insideUnitCircle;
        away.Normalize();

        e = ctx.Get(RuneKind.Gale);
        if (e.level > 0)
        {
            t.Knockback(away * By(e.level, 3f, 6f, 9f) * e.strength);
            if (e.level >= 3) st.Push(ctx, 0.7f, Mathf.Max(0.5f, amount * 0.5f));
        }

        e = ctx.Get(RuneKind.Stone);
        if (e.level > 0)
        {
            t.Knockback(away * By(e.level, 4f, 6f, 8f) * e.strength);
            if (e.level >= 3 && now >= s.nextShock)
            {
                s.nextShock = now + 0.5f;
                BurstNeutral(tp, 1.3f, amount * 0.35f, ColorOf(RuneKind.Stone), 5f);
            }
        }

        e = ctx.Get(RuneKind.Cursed);
        if (e.level >= 3) st.Curse(0.15f, 5f);

        e = ctx.Get(RuneKind.Hunger);
        if (e.level > 0 && c != null && c.PlayerHealth != null && now >= s.nextHunger)
        {
            s.nextHunger = now + 0.08f;
            float heal = c.PlayerHealth.Max * By(e.level, 0.01f, 0.02f, 0.03f) * e.strength;
            float over = c.PlayerHealth.HealOverflow(heal);
            if (e.level >= 3 && over > 0f) c.PlayerHealth.AddShield(over, 6f);
        }

        e = ctx.Get(RuneKind.Magnet);
        if (e.level > 0 && c != null && now >= s.nextMagnet)
        {
            s.nextMagnet = now + 0.2f;
            float rad = By(e.level, 5f, 8f, 999f);
            Vector2 pp = c.transform.position;
            foreach (var g in XpGem.All)
                if (g != null && (rad > 100f || ((Vector2)g.transform.position - pp).sqrMagnitude < rad * rad)) g.Attract();
        }

        e = ctx.Get(RuneKind.Mirror);
        if (e.level > 0)
        {
            Nearest(tp, 6f, e.level, t, tmp);
            float pct = By(e.level, 0.2f, 0.4f, 0.6f) * e.strength;
            foreach (var o in new List<EnemyChase>(tmp))
            {
                if (o == null) continue;
                Arc(tp, o.Position, ColorOf(RuneKind.Mirror));
                Damage.HitSecondary(o, amount * pct, ctx);
            }
        }

        e = ctx.Get(RuneKind.Plague);
        if (e.level > 0) { st.plagueLevel = e.level; st.plagueCtx = ctx; }
    }

    static void Thunder(CastCtx ctx, EnemyChase first, float amount, RuneEffect e)
    {
        int jumps = Mathf.RoundToInt(By(e.level, 2f, 4f, 6f));
        var visited = new List<EnemyChase> { first };
        EnemyChase cur = first;
        float dmg = amount * 0.6f * e.strength;
        for (int j = 0; j < jumps; j++)
        {
            EnemyChase next = null; float bestSqr = 4.5f * 4.5f;
            EnemyView.Refresh();
            for (int k = 0; k < EnemyView.Count; k++)
            {
                if (!EnemyView.IsAlive(k)) continue;
                var o = EnemyView.List[k];
                if (o == cur) continue;
                bool seen = visited.Contains(o);
                if (seen && !(e.level >= 3 && o == first && j >= 2)) continue;
                float sq = (EnemyView.Pos[k] - cur.Position).sqrMagnitude;
                if (sq < bestSqr) { bestSqr = sq; next = o; }
            }
            if (next == null) break;
            Arc(cur.Position, next.Position, ColorOf(RuneKind.Thunder));
            Damage.HitSecondary(next, dmg, ctx);
            if (next != null && next.Status != null && e.level >= 2) next.Status.Stun(0.35f);
            if (!visited.Contains(next)) visited.Add(next);
            cur = next;
        }
    }

    static void Banish(EnemyChase t, int level)
    {
        Vector2 pp = C != null ? (Vector2)C.transform.position : t.Position;
        if (t.IsBoss)
        {
            if (level >= 3) t.Knockback((t.Position - pp).normalized * 14f);
            return;
        }
        float reach = 12f;
        var cam = Camera.main;
        if (cam != null) reach = cam.orthographicSize * cam.aspect * 1.15f + 4f;
        SigilVfxSystem.Instance.Impact(t.Position, ColorOf(RuneKind.Banish), 0.6f);
        t.Teleport(pp + Random.insideUnitCircle.normalized * reach);
        if (level >= 2 && t.Status != null) t.Status.Weaken(6f);
    }

    public static void OnKill(CastCtx ctx, EnemyChase t, float overkill, float amount)
    {
        var c = C;
        var st = t.Status;
        Vector2 pos = t.Position;
        if (c != null) c.NoteKill(t, pos, ctx);

        if (ctx != null && ctx != CastCtx.Neutral && ctx.sigil != null && c != null)
        {
            var s = ctx.sigil;
            ctx.kills++;
            if (ctx.Lv(RuneKind.Blood) >= 3 && c.PlayerHealth != null) c.PlayerHealth.Heal(c.PlayerHealth.Max * 0.05f);
            if (ctx.Lv(RuneKind.Swift) >= 3) s.timer -= 1f;
            if (ctx.Lv(RuneKind.Hush) >= 3) s.timer = 0f;

            var e = ctx.Get(RuneKind.Overflow);
            if (e.level > 0 && overkill > 0.05f && overflowDepth < (e.level >= 3 ? 4 : 1))
            {
                Nearest(pos, 6f, e.level, t, tmp);
                float carry = overkill * (e.level == 1 ? 0.5f : 1f) * e.strength;
                overflowDepth++;
                foreach (var o in new List<EnemyChase>(tmp))
                {
                    if (o == null) continue;
                    Arc(pos, o.Position, ColorOf(RuneKind.Overflow));
                    Damage.HitSecondary(o, carry, ctx);
                }
                overflowDepth--;
            }

            e = ctx.Get(RuneKind.Shatter);
            if (e.level > 0) Shatter(ctx, t, pos, amount, e);

            e = ctx.Get(RuneKind.Volatile);
            if (e.level > 0) Explode(ctx, pos, amount, e.level);
        }

        if (st != null)
        {
            if (st.plagueLevel > 0 && st.plagueCtx != null)
            {
                int lv = st.plagueLevel;
                Nearest(pos, 5f, lv, t, tmp);
                foreach (var o in new List<EnemyChase>(tmp))
                {
                    if (o == null || o.Status == null) continue;
                    Arc(pos, o.Position, ColorOf(RuneKind.Plague));
                    o.Status.CopyFrom(st);
                    if (lv >= 3) { o.Status.plagueLevel = 3; o.Status.plagueCtx = st.plagueCtx; }
                    Damage.HitSecondary(o, Mathf.Max(0.5f, st.lastHitAmount * 0.5f), st.plagueCtx);
                }
            }
            if (st.rotting && st.rotSpreads)
            {
                Nearest(pos, 4f, 3, t, tmp);
                foreach (var o in tmp)
                {
                    if (o == null || o.Status == null) continue;
                    o.Status.rotting = true; o.Status.rotSpreads = true;
                    o.Status.rotStart = st.rotStart; o.Status.rotLast = Time.time;
                }
            }
            if (st.FrenzyExplodes) BurstNeutral(pos, 1.8f, 3f, ColorOf(RuneKind.Frenzy), 5f);
        }
    }

    static void Shatter(CastCtx ctx, EnemyChase t, Vector2 pos, float amount, RuneEffect e)
    {
        int n = e.level == 1 ? 5 : 8;
        if (e.level >= 3 && t.IsElite) n += 6;
        var spec = new ShotSpec
        {
            source = (SigilKind)(-1),
            damage = Mathf.Max(0.5f, amount * 0.35f) * e.strength,
            speed = 9f, size = 0.3f, radius = 0.14f,
            lifetime = e.level == 1 ? 0.35f : 0.55f,
            pierce = e.level >= 3 ? 2 : 0,
            color = ctx.color, motion = ShotMotion.Straight, round = true,
            ctx = CastCtx.Neutral
        };
        float off = Random.Range(0f, 360f);
        for (int i = 0; i < n; i++)
        {
            float a = (off + i * 360f / n) * Mathf.Deg2Rad;
            ShotSystem.Instance.Fire(pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), spec);
        }
    }

    public static void Explode(CastCtx ctx, Vector2 pos, float amount, int level)
    {
        float radius = By(level, 1.6f, 2.3f, 3.2f);
        float dmg = Mathf.Max(amount * 0.8f, ctx.baseDamage * 0.6f);
        BurstNeutral(pos, radius, dmg, ColorOf(RuneKind.Volatile), 6f);
        if (level >= 3)
            RuneFieldSystem.Instance.AddField(RuneFieldSystem.FieldType.Linger, pos, radius * 0.8f, 3f, CastCtx.Neutral, 1,
                new Color(1f, 0.45f, 0.15f), 0.5f, dmg * 0.25f);
    }

    public static void AfterCast(SigilCaster c, SigilInstance s, CastCtx ctx)
    {
        Vector2 pp = ctx.hasOrigin ? ctx.origin : (Vector2)c.transform.position;
        Vector2 f = ctx.hasFocus ? ctx.focus : pp;
        var fields = RuneFieldSystem.Instance;
        RuneEffect e;

        e = ctx.Get(RuneKind.Bait);
        if (e.level > 0) fields.AddField(RuneFieldSystem.FieldType.Bait, f, By(e.level, 2.8f, 4.2f, 6.5f), 1.6f, ctx, e.level, ColorOf(RuneKind.Bait));

        e = ctx.Get(RuneKind.Gravity);
        if (e.level > 0)
        {
            float dmg = e.level >= 3 ? ctx.baseDamage * 0.4f : 0f;
            fields.AddField(RuneFieldSystem.FieldType.Gravity, f, By(e.level, 3.2f, 4.6f, 6.5f), 1.8f, ctx, e.level,
                ColorOf(RuneKind.Gravity), 0.4f, dmg, e.strength);
        }

        e = ctx.Get(RuneKind.Eclipse);
        if (e.level > 0) fields.AddField(RuneFieldSystem.FieldType.Eclipse, f, By(e.level, 2.4f, 3.4f, 5.2f), 4f, ctx, e.level, ColorOf(RuneKind.Eclipse));

        e = ctx.Get(RuneKind.Linger);
        if (e.level > 0)
            fields.AddField(RuneFieldSystem.FieldType.Linger, f, By(e.level, 1.3f, 1.9f, 1.9f), By(e.level, 2f, 4f, 6f), ctx, e.level,
                ColorOf(RuneKind.Linger), e.level >= 3 ? 0.25f : 0.5f, Mathf.Max(0.3f, ctx.baseDamage * 0.3f * e.strength));

        e = ctx.Get(RuneKind.Repulse);
        if (e.level > 0) Repulse(ctx, f, e);

        e = ctx.Get(RuneKind.Orbit);
        if (e.level > 0)
            fields.SetOrbit(s, ctx, e.level, Mathf.Max(0.3f, ctx.baseDamage), Mathf.Max(2f, c.CooldownOf(s) + 0.6f), s.def.color, e.strength);

        e = ctx.Get(RuneKind.Beacon);
        if (e.level > 0) Mark(c, e);

        e = ctx.Get(RuneKind.Split);
        if (e.level > 0 && !IsShotSigil(s.def.kind)) SplitAt(ctx, f, e);

        int para = c.LocalLevel(s, RuneKind.Parasite);
        if (para > 0 && s.parasitePool > 0.05f)
        {
            float dmg = s.parasitePool * By(para, 1f, 1.5f, 2f);
            BurstNeutral(f, 2.6f, dmg, ColorOf(RuneKind.Parasite), 6f);
            s.parasitePool = 0f;
            if (para >= 3)
            {
                foreach (var o in c.Owned)
                    if (o != s) { o.returnUntil = Time.time + 4f; o.returnBuff = 0.20f; }
            }
        }
    }

    static bool IsShotSigil(SigilKind k) =>
        k == SigilKind.Bolt || k == SigilKind.Nova || k == SigilKind.Familiar || k == SigilKind.Totem || k == SigilKind.Spirit;

    static void Repulse(CastCtx ctx, Vector2 pos, RuneEffect e)
    {
        float radius = By(e.level, 2.4f, 3.4f, 3.4f);
        float push = By(e.level, 8f, 12f, 12f) * e.strength;
        EnemyView.Refresh();
        for (int k = 0; k < EnemyView.Count; k++)
        {
            if (!EnemyView.IsAlive(k)) continue;
            Vector2 d = EnemyView.Pos[k] - pos;
            if (d.sqrMagnitude > radius * radius) continue;
            var en = EnemyView.List[k];
            en.Knockback((d.sqrMagnitude < 0.01f ? Random.insideUnitCircle : d).normalized * push);
            if (e.level >= 3 && en.Status != null)
            {
                en.Status.Stun(0.4f);
                en.Status.Push(ctx, 0.8f, Mathf.Max(0.5f, ctx.baseDamage * 0.4f));
            }
        }
        SigilVfxSystem.Instance.Shockwave(pos, ColorOf(RuneKind.Repulse), radius);
    }

    static void Mark(SigilCaster c, RuneEffect e)
    {
        int want = e.level >= 3 ? 2 : 1;
        int have = 0;
        foreach (var st in EnemyStatus.Marked) if (st != null && st.IsMarked) have++;
        if (have >= want) return;
        Vector2 pp = c.transform.position;
        EnemyView.Refresh();
        for (int n = have; n < want; n++)
        {
            int bestK = -1; float bestSqr = 12f * 12f;
            for (int k = 0; k < EnemyView.Count; k++)
            {
                if (!EnemyView.IsAlive(k)) continue;
                var st = EnemyView.List[k].Status;
                if (st == null || st.IsMarked) continue;
                float sq = (EnemyView.Pos[k] - pp).sqrMagnitude;
                if (sq < bestSqr) { bestSqr = sq; bestK = k; }
            }
            if (bestK < 0) break;
            EnemyView.List[bestK].Status.Mark(e.level >= 2 ? 0.2f : 0f, e.level == 1 ? 4f : 8f);
        }
    }

    static void SplitAt(CastCtx ctx, Vector2 pos, RuneEffect e)
    {
        int n = e.level + 1;
        float pct = By(e.level, 0.4f, 0.5f, 0.6f);
        var spec = new ShotSpec
        {
            source = (SigilKind)(-1),
            damage = Mathf.Max(0.3f, ctx.baseDamage * pct),
            speed = 9f, size = 0.3f, radius = 0.14f, lifetime = 1f,
            color = ctx.color, motion = ShotMotion.Straight, round = true, ctx = ctx
        };
        float off = Random.Range(0f, 360f);
        for (int i = 0; i < n; i++)
        {
            float a = (off + i * 360f / n) * Mathf.Deg2Rad;
            ShotSystem.Instance.Fire(pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), spec);
        }
    }
}
