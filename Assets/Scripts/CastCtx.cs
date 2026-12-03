using UnityEngine;

public class CastCtx
{
    public static CastCtx Current;
    public static readonly CastCtx Neutral = new CastCtx();

    public SigilInstance sigil;
    public readonly RuneEffect[] fx = new RuneEffect[RuneLibrary.KindCount];

    public float power = 1f;
    public float baseDamage;
    public Color color = Color.white;

    public Vector2 origin;
    public bool hasOrigin;
    public Vector2 focus;
    public bool hasFocus;

    public bool stealth;
    public int kills;
    public string namedType;
    public StatusSnapshot inherit;

    public Color runeTint = Color.white;
    public float runeTintAmount;
    public const float MinTint = 0.75f;
    public const float MaxTint = 1f;

    public static float CoreWhite(float tintAmount) => Mathf.Lerp(0.75f, 0.1f, Mathf.Clamp01(tintAmount));

    public Color Tinted(Color c)
    {
        if (runeTintAmount <= 0f) return c;
        float t = runeTintAmount;
        return new Color(c.r + (runeTint.r - c.r) * t, c.g + (runeTint.g - c.g) * t, c.b + (runeTint.b - c.b) * t, c.a);
    }

    public bool free;
    public readonly float[] tint = new float[RuneLibrary.KindCount];

    public RuneEffect Get(RuneKind k) => fx[(int)k];
    public int Lv(RuneKind k) => fx[(int)k].level;
    public bool Has(RuneKind k) => fx[(int)k].level > 0;
    public float St(RuneKind k) { var e = fx[(int)k]; return e.level > 0 ? e.strength : 0f; }

    public void Set(RuneKind k, int level, float strength)
    {
        var e = fx[(int)k];
        if (level * strength > e.level * e.strength)
            fx[(int)k] = new RuneEffect { level = level, strength = strength };
    }

    public float ByLevel(RuneKind k, float a, float b, float c)
    {
        int l = fx[(int)k].level;
        return l <= 0 ? 0f : l == 1 ? a : l == 2 ? b : c;
    }
}

public class StatusSnapshot
{
    public float burnDps, burnTime;
    public int poison;
    public float curse;
}
