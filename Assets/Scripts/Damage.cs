using System.Collections.Generic;
using UnityEngine;

public static class EnemyEvents
{
    public static event System.Action<Vector2> Died;
    public static void RaiseDied(Vector2 position) => Died?.Invoke(position);
}

public static class Damage
{
    private static readonly Dictionary<EnemyChase, EnemyChase> links = new Dictionary<EnemyChase, EnemyChase>();
    static bool sharing;
    static int depth;

    public static void Hit(EnemyChase target, float amount) => Apply(target, amount, CastCtx.Current, true, false);
    public static void HitAs(EnemyChase target, float amount, CastCtx ctx) => Apply(target, amount, ctx, true, false);
    public static void HitSecondary(EnemyChase target, float amount, CastCtx ctx) => Apply(target, amount, ctx, false, false);
    public static void HitDot(EnemyChase target, float amount, CastCtx ctx) => Apply(target, amount, ctx, false, false);

    static void Apply(EnemyChase target, float amount, CastCtx ctx, bool primary, bool shared)
    {
        if (target == null || target.Health == null || target.Health.Current <= 0f) return;
        if (depth > 6) return; // avoid infinite recursion
        depth++;

        float before = target.Health.Current;
        if (!shared)
        {
            if (ctx != null) amount = RuneEngine.ModifyHit(ctx, target, amount);
            if (target.Status != null)
            {
                amount *= target.Status.IncomingMul;
                target.Status.lastHitAmount = amount;
            }
        }
        target.Health.TakeDamage(amount);
        bool dead = target.Health.Current <= 0f;

        if (!shared && !sharing && links.TryGetValue(target, out EnemyChase other) && other != null &&
            other.Health != null && other.Health.Current > 0f)
        {
            sharing = true;
            Apply(other, amount, ctx, false, true);
            sharing = false;
        }

        if (!dead && primary && ctx != null) RuneEngine.OnHit(ctx, target, amount);
        if (dead) RuneEngine.OnKill(ctx, target, amount - before, amount);
        depth--;
    }

    public static bool IsLinked(EnemyChase e) => links.ContainsKey(e);
    public static void Link(EnemyChase a, EnemyChase b) { links[a] = b; links[b] = a; }

    public static void Unlink(EnemyChase a, EnemyChase b)
    {
        if (!object.ReferenceEquals(a, null)) links.Remove(a);
        if (!object.ReferenceEquals(b, null)) links.Remove(b);
    }

    public static void ClearLinks()
    {
        links.Clear();
        sharing = false;
        depth = 0;
    }
}

public static class EnemyView
{
    public static EnemyChase[] List = new EnemyChase[256];
    public static Vector2[] Pos = new Vector2[256];
    public static float[] Rad = new float[256];
    public static int Count;

    public static bool OnlyUnaware;
    public static bool UnawareIncludesLostSight;

    private static int frame = -1;

    public static void Refresh()
    {
        if (frame == Time.frameCount) return;
        frame = Time.frameCount;

        int n = EnemyChase.Active.Count;
        if (n > List.Length)
        {
            int size = Mathf.NextPowerOfTwo(n);
            System.Array.Resize(ref List, size);
            System.Array.Resize(ref Pos, size);
            System.Array.Resize(ref Rad, size);
        }

        int i = 0;
        foreach (var e in EnemyChase.Active)
        {
            List[i] = e;
            Pos[i] = e.Position;
            Rad[i] = e.HitRadius;
            i++;
        }
        Count = i;
    }

    public static bool IsAlive(int index)
    {
        var e = List[index];
        return e != null && e.Health != null && e.Health.Current > 0f;
    }

    static bool Allowed(int k)
    {
        if (List[k].IsProp) return false;
        if (!OnlyUnaware) return true;
        var st = List[k].Status;
        return st != null && st.Unaware(UnawareIncludesLostSight);
    }

    public static bool AnyUnaware(Vector2 from, float range, bool includeLostSight)
    {
        Refresh();
        float r2 = range * range;
        for (int k = 0; k < Count; k++)
        {
            if (!IsAlive(k) || (Pos[k] - from).sqrMagnitude > r2) continue;
            var st = List[k].Status;
            if (st != null && st.Unaware(includeLostSight)) return true;
        }
        return false;
    }

    public static int Nearest(Vector2 from, float range)
    {
        Refresh();
        int best = -1, bestMarked = -1;
        float bestSqr = range * range, bestMarkedSqr = range * range;
        bool anyMarks = EnemyStatus.Marked.Count > 0;

        for (int k = 0; k < Count; k++)
        {
            if (!IsAlive(k) || !Allowed(k)) continue;
            float sqr = (Pos[k] - from).sqrMagnitude;
            if (sqr < bestSqr) { bestSqr = sqr; best = k; }
            if (anyMarks && sqr < bestMarkedSqr && List[k].Status != null && List[k].Status.IsMarked)
            {
                bestMarkedSqr = sqr;
                bestMarked = k;
            }
        }
        return bestMarked >= 0 ? bestMarked : best;
    }

    public static int Weakest(Vector2 from, float range)
    {
        Refresh();
        int best = -1;
        float bestHp = float.MaxValue;
        float r2 = range * range;
        for (int k = 0; k < Count; k++)
        {
            if (!IsAlive(k) || List[k].IsProp || (Pos[k] - from).sqrMagnitude > r2) continue;
            float h = List[k].Health.Current;
            if (h < bestHp) { bestHp = h; best = k; }
        }
        return best;
    }

    public static int RandomIn(Vector2 from, float range)
    {
        Refresh();
        int pick = -1, seen = 0, markedPick = -1, markedSeen = 0;
        float rangeSqr = range * range;
        bool anyMarks = EnemyStatus.Marked.Count > 0;

        for (int k = 0; k < Count; k++)
        {
            if (!IsAlive(k) || !Allowed(k)) continue;
            if ((Pos[k] - from).sqrMagnitude > rangeSqr) continue;

            seen++;
            if (Random.Range(0, seen) == 0) pick = k;
            if (anyMarks && List[k].Status != null && List[k].Status.IsMarked)
            {
                markedSeen++;
                if (Random.Range(0, markedSeen) == 0) markedPick = k;
            }
        }
        return markedPick >= 0 ? markedPick : pick;
    }
}
