using System.Collections.Generic;
using UnityEngine;

public class EnemyStatus : MonoBehaviour
{
    public static readonly HashSet<EnemyStatus> Marked = new HashSet<EnemyStatus>();

    EnemyChase enemy;
    Health hp;

    public float stunUntil, frozenUntil, frozenBonus;
    public float weakenedUntil;
    float burnUntil, burnDps, burnTick, burnSpreadTimer; bool burnSpread; CastCtx burnCtx;
    int poisonStacks, poisonMax; float poisonUntil, poisonDps, poisonTick; bool poisonBurst, poisonSlow; CastCtx poisonCtx;
    float chill, chillAt;
    float curseUntil, curseBonus;
    float markUntil, markBonus;
    public float rotStart, rotLast; public bool rotting, rotSpreads;
    float frenzyUntil, frenzyBonus, frenzyHit; bool frenzyExplode; CastCtx frenzyCtx;
    public bool hasFrenzyGoal; public Vector2 frenzyGoal;
    float baitUntil, baitSlow; bool baitStun, baitStunned; Vector2 baitPos;
    float eclipseUntil, eclipseSlow, eclipseBonus;
    float pushedUntil, pushDamage; bool pushHit; CastCtx pushCtx;
    public int plagueLevel; public CastCtx plagueCtx; public float lastHitAmount;
    public int bonusLoot;
    public float rollBanish, rollVoid;
    float markFx;

    void Awake()
    {
        enemy = GetComponent<EnemyChase>();
        hp = GetComponent<Health>();
    }

    void OnDisable() => Marked.Remove(this);

    public bool IsStunned { get { float n = Time.time; return stunUntil > n || frozenUntil > n; } }
    public bool IsFrozen => frozenUntil > Time.time;
    public bool IsFrenzied => frenzyUntil > Time.time;
    public bool IsBurning => burnUntil > Time.time;
    public bool IsMarked => markUntil > Time.time;
    public bool InEclipse => eclipseUntil > Time.time;
    public bool IsBaited => baitUntil > Time.time;
    public bool HasPoison => poisonStacks > 0 && poisonUntil > Time.time;
    public bool IsPushed => pushedUntil > Time.time;

    public bool TryBait(out Vector2 pos)
    {
        pos = baitPos;
        return baitUntil > Time.time;
    }

    public float SpeedMul
    {
        get
        {
            float n = Time.time;
            if (stunUntil > n || frozenUntil > n) return 0f;
            float m = 1f;
            if (weakenedUntil > n) m *= 0.8f;
            if (eclipseUntil > n) m *= 1f - eclipseSlow;
            if (baitUntil > n) m *= 1f - baitSlow;
            if (poisonSlow && poisonStacks > 0 && poisonUntil > n) m *= 1f - Mathf.Min(0.25f, poisonStacks * 0.03f);
            return m;
        }
    }

    public float IncomingMul
    {
        get
        {
            float n = Time.time;
            float m = 1f;
            if (curseUntil > n) m += curseBonus;
            if (markUntil > n) m += markBonus;
            if (frozenUntil > n) m += frozenBonus;
            if (weakenedUntil > n) m += 0.25f;
            if (eclipseUntil > n) m += eclipseBonus;
            return m;
        }
    }

    public bool Unaware(bool includeLostSight)
    {
        float n = Time.time;
        if (frenzyUntil > n || baitUntil > n || enemy.ChasingDecoy) return true;
        if (includeLostSight && (eclipseUntil > n || stunUntil > n || frozenUntil > n)) return true;
        return false;
    }

    public bool CanRoll(ref float gate)
    {
        if (Time.time < gate) return false;
        gate = Time.time + 0.4f;
        return true;
    }

    public StatusSnapshot Snapshot()
    {
        var s = new StatusSnapshot();
        float n = Time.time;
        if (burnUntil > n) { s.burnDps = burnDps; s.burnTime = burnUntil - n; }
        if (poisonUntil > n) s.poison = poisonStacks;
        if (curseUntil > n) s.curse = curseBonus;
        return s;
    }

    public void Ignite(CastCtx ctx, float dps, float seconds, bool spread)
    {
        float n = Time.time;
        if (burnUntil <= n || dps >= burnDps) { burnDps = dps; burnCtx = ctx; }
        burnUntil = Mathf.Max(burnUntil, n + seconds);
        burnSpread |= spread;
        if (burnTick <= 0f) burnTick = 0.5f;
    }

    public void Poison(CastCtx ctx, int add, int max, float dpsPerStack, bool slow, bool burst, float seconds)
    {
        float n = Time.time;
        if (poisonUntil <= n) poisonStacks = 0;
        poisonStacks = Mathf.Min(max, poisonStacks + add);
        poisonMax = max;
        poisonDps = Mathf.Max(poisonUntil > n ? poisonDps : 0f, dpsPerStack);
        poisonUntil = n + seconds;
        poisonSlow |= slow;
        poisonBurst = burst;
        poisonCtx = ctx;
        if (poisonTick <= 0f) poisonTick = 0.5f;
        if (poisonBurst && poisonStacks >= poisonMax)
        {
            float dmg = poisonDps * poisonStacks * 1.5f;
            poisonStacks = 0; poisonUntil = 0f;
            RuneEngine.BurstNeutral(enemy.Position, 1.8f, dmg, new Color(0.46f, 0.77f, 0.26f), 3f);
        }
    }

    public void AddChill(CastCtx ctx, float slowAmount, int level)
    {
        float n = Time.time;
        enemy.ApplySlow(slowAmount, 1.6f);
        if (level < 2) return;
        if (n - chillAt > 3f) chill = 0f;
        chillAt = n;
        chill += 0.34f;
        if (chill >= 1f)
        {
            chill = 0f;
            frozenUntil = n + 1f;
            frozenBonus = level >= 3 ? 0.5f : 0f;
            SigilVfxSystem.Instance.Impact(enemy.Position, new Color(0.6f, 0.85f, 1f), 0.4f);
        }
    }

    public void Stun(float seconds) => stunUntil = Mathf.Max(stunUntil, Time.time + seconds);

    public void Curse(float bonus, float seconds)
    {
        curseBonus = Mathf.Max(curseBonus, bonus);
        curseUntil = Mathf.Max(curseUntil, Time.time + seconds);
    }

    public void Mark(float bonus, float seconds)
    {
        markBonus = bonus;
        markUntil = Time.time + seconds;
        Marked.Add(this);
    }

    public void Weaken(float seconds) => weakenedUntil = Mathf.Max(weakenedUntil, Time.time + seconds);

    public void Frenzy(CastCtx ctx, float seconds, float bonus, bool explode)
    {
        frenzyUntil = Mathf.Max(frenzyUntil, Time.time + seconds);
        frenzyBonus = Mathf.Max(frenzyBonus, bonus);
        frenzyExplode |= explode;
        frenzyCtx = ctx;
    }

    public bool FrenzyExplodes => frenzyExplode && frenzyUntil > Time.time;

    public void Bait(Vector2 pos, float seconds, float slow, bool stunOnArrival)
    {
        baitPos = pos;
        baitUntil = Time.time + seconds;
        baitSlow = slow;
        baitStun = stunOnArrival;
    }

    public void Eclipse(float seconds, float slow, float bonus)
    {
        eclipseUntil = Time.time + seconds;
        eclipseSlow = slow;
        eclipseBonus = bonus;
    }

    public void Push(CastCtx ctx, float seconds, float damageOnImpact)
    {
        pushedUntil = Time.time + seconds;
        pushDamage = damageOnImpact;
        pushCtx = ctx;
        pushHit = false;
    }

    public void CopyFrom(EnemyStatus o)
    {
        float n = Time.time;
        if (o.burnUntil > n) Ignite(o.burnCtx, o.burnDps, o.burnUntil - n, o.burnSpread);
        if (o.poisonUntil > n && o.poisonStacks > 0)
            Poison(o.poisonCtx, Mathf.Max(1, o.poisonStacks / 2), o.poisonMax, o.poisonDps, o.poisonSlow, o.poisonBurst, o.poisonUntil - n);
        if (o.curseUntil > n) Curse(o.curseBonus, o.curseUntil - n);
    }

    public void Apply(StatusSnapshot s, CastCtx ctx)
    {
        if (s == null) return;
        if (s.burnDps > 0f) Ignite(ctx, s.burnDps, Mathf.Max(1.5f, s.burnTime), false);
        if (s.poison > 0) Poison(ctx, s.poison, Mathf.Max(3, s.poison), 0.3f, false, false, 4f);
        if (s.curse > 0f) Curse(s.curse, 4f);
    }

    void Update()
    {
        if (hp == null || hp.Current <= 0f) return;
        float n = Time.time;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (burnUntil > n)
        {
            burnTick -= dt;
            if (burnTick <= 0f)
            {
                burnTick += 0.5f;
                SigilVfxSystem.Instance.Trail(ProcSprites.Star, enemy.Position + Random.insideUnitCircle * 0.15f,
                    Vector2.one * 0.22f, 0f, new Color(1f, 0.45f, 0.15f));
                Damage.HitDot(enemy, burnDps * 0.5f, burnCtx);
                if (hp.Current <= 0f) return;
            }
            if (burnSpread)
            {
                burnSpreadTimer -= dt;
                if (burnSpreadTimer <= 0f) { burnSpreadTimer = 1f; SpreadFire(); }
            }
        }
        else burnSpread = false;

        if (poisonUntil > n && poisonStacks > 0)
        {
            poisonTick -= dt;
            if (poisonTick <= 0f)
            {
                poisonTick += 0.5f;
                Damage.HitDot(enemy, poisonDps * poisonStacks * 0.5f, poisonCtx);
                if (hp.Current <= 0f) return;
            }
        }
        else poisonStacks = 0;

        if (frenzyUntil > n)
        {
            frenzyHit -= dt;
            EnemyChase best = null; float bestSqr = 144f;
            foreach (var o in EnemyChase.Active)
            {
                if (o == enemy || o.Health == null || o.Health.Current <= 0f) continue;
                float sq = (o.Position - enemy.Position).sqrMagnitude;
                if (sq < bestSqr) { bestSqr = sq; best = o; }
            }
            hasFrenzyGoal = best != null;
            if (best != null)
            {
                frenzyGoal = best.Position;
                if (bestSqr < 0.8f * 0.8f && frenzyHit <= 0f)
                {
                    frenzyHit = 0.5f;
                    Damage.HitSecondary(best, 2f * (1f + frenzyBonus), frenzyCtx);
                    best.Knockback((best.Position - enemy.Position).normalized * 3f);
                }
            }
        }
        else hasFrenzyGoal = false;

        if (baitUntil > n && baitStun && !baitStunned && (enemy.Position - baitPos).sqrMagnitude < 0.8f * 0.8f)
        {
            baitStunned = true;
            Stun(0.7f);
        }
        if (baitUntil <= n) baitStunned = false;

        if (pushedUntil > n && pushDamage > 0f && !pushHit)
        {
            foreach (var o in EnemyChase.Active)
            {
                if (o == enemy || o.Health == null || o.Health.Current <= 0f) continue;
                if ((o.Position - enemy.Position).sqrMagnitude > 0.55f * 0.55f) continue;
                pushHit = true;
                Damage.HitSecondary(enemy, pushDamage, pushCtx);
                if (o != null) Damage.HitSecondary(o, pushDamage, pushCtx);
                SigilVfxSystem.Instance.Impact(enemy.Position, new Color(0.7f, 0.92f, 0.84f), 0.35f);
                break;
            }
        }

        if (markUntil > n)
        {
            markFx -= dt;
            if (markFx <= 0f)
            {
                markFx = 0.3f;
                SigilVfxSystem.Instance.Emit(ProcSprites.Ring, enemy.Position, Vector2.one * 0.9f, Vector2.one * 0.45f,
                    0f, 0f, new Color(1f, 0.88f, 0.4f, 0.8f), 0.3f, Vector2.zero, 13);
            }
        }
        else if (markUntil > 0f) { markUntil = 0f; Marked.Remove(this); }
    }

    void SpreadFire()
    {
        float n = Time.time;
        foreach (var o in EnemyChase.Active)
        {
            if (o == enemy || o.Health == null || o.Health.Current <= 0f || o.Status == null) continue;
            if (o.Status.burnUntil > n) continue;
            if ((o.Position - enemy.Position).sqrMagnitude > 1.7f * 1.7f) continue;
            o.Status.Ignite(burnCtx, burnDps * 0.8f, Mathf.Max(1.5f, burnUntil - n), true);
        }
    }
}
