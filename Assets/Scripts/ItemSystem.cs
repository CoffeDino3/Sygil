using System.Collections.Generic;
using UnityEngine;

public static class ItemSystem
{
    public static readonly Dictionary<string, int> Owned = new Dictionary<string, int>();
    public static float Luck;
    public static float Armor;

    public const string GoldKey = "gold_shard";
    public static int Gold => Owned.TryGetValue(GoldKey, out int n) ? n : 0;

    public static void ResetRun()
    {
        Owned.Clear();
        Luck = 0f;
        Armor = 0f;
    }

    public static int Count(string key) => Owned.TryGetValue(key, out int n) ? n : 0;

    public static bool Give(string key, int qty)
    {
        var it = GameData.Item(key);
        if (it == null || qty <= 0) return false;
        if (it.itemType == "consumable")
        {
            for (int i = 0; i < qty; i++) Apply(it);
            return true;
        }
        int have = Count(key);
        int add = Mathf.Min(qty, Mathf.Max(0, it.maxStack - have));
        if (add <= 0) return false;
        Owned[key] = have + add;
        if (it.itemType != "currency")
            for (int i = 0; i < add; i++) Apply(it);
        return true;
    }

    static void Apply(ItemRow it)
    {
        var caster = SigilCaster.Instance;
        var pc = caster != null ? caster.Mover : null;
        var hp = caster != null ? caster.PlayerHealth : null;
        float v = it.effectValue;
        switch (it.effectStat)
        {
            case "max_health": if (hp != null) hp.AddMax(v); break;
            case "heal": if (hp != null) hp.Heal(v); break;
            case "move_speed": if (pc != null) pc.SpeedMultiplier += v; break;
            case "pickup_range": if (PlayerXP.Instance != null) PlayerXP.Instance.AddPickupRange(v); break;
            case "luck": Luck += v; break;
            case "armor": Armor = Mathf.Min(0.6f, Armor + v); break;
            case "damage": if (caster != null) caster.DamageMultiplier += v; break;
            case "cooldown": if (caster != null) caster.CooldownMultiplier = Mathf.Max(0.2f, caster.CooldownMultiplier * (1f + v)); break;
            case "screen_burn":
                if (caster != null) RuneEngine.BurstNeutral(caster.transform.position, 9f, 6f * Mathf.Max(1f, v), new Color(1f, 0.45f, 0.15f), 8f);
                break;
        }
    }

    public static Color RarityColor(string rarity)
    {
        switch (rarity)
        {
            case "uncommon": return SygilPalette.Mint;
            case "rare": return SygilPalette.Sky;
            case "legendary": return SygilPalette.Butter;
            default: return SygilPalette.Cream;
        }
    }
}

public class ItemPickup : MonoBehaviour
{
    public string itemKey;
    public int quantity = 1;
    float age;
    bool attracted;
    Vector2 basePos;
    SpriteRenderer sr;
    const float Life = 90f;

    public static void Spawn(string key, int qty, Vector2 pos)
    {
        var it = GameData.Item(key);
        if (it == null) return;
        var go = new GameObject("Pickup_" + key);
        go.transform.position = pos;
        var p = go.AddComponent<ItemPickup>();
        p.itemKey = key;
        p.quantity = qty;
        p.basePos = pos;
        p.sr = go.AddComponent<SpriteRenderer>();
        bool coin = it.itemType == "currency";
        p.sr.sprite = coin ? PropSprites.Coin : PropSprites.Gem;
        p.sr.color = coin ? new Color(1f, 0.82f, 0.3f) : ItemSystem.RarityColor(it.rarity);
        if (it.itemType == "consumable") p.sr.color = new Color(1f, 0.5f, 0.55f);
        p.sr.sortingOrder = 6;
        go.transform.localScale = Vector3.one * (it.rarity == "legendary" ? 1.3f : 0.9f);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age > Life) { Destroy(gameObject); return; }
        if (age > Life - 8f && sr != null)
        {
            Color c = sr.color; c.a = Mathf.PingPong(age * 6f, 1f) * 0.6f + 0.4f; sr.color = c;
        }
        var xp = PlayerXP.Instance;
        if (xp == null) return;
        Vector2 me = transform.position;
        Vector2 to = (Vector2)xp.transform.position - me;
        float range = Mathf.Max(1.6f, xp.PickupRange);
        if (!attracted && to.sqrMagnitude <= range * range) attracted = true;
        if (!attracted)
        {
            transform.position = basePos + new Vector2(0f, Mathf.Sin(age * 3f) * 0.08f);
            return;
        }
        if (to.sqrMagnitude < 0.35f * 0.35f)
        {
            ItemSystem.Give(itemKey, quantity);
            SigilVfxSystem.Instance.Impact(me, sr != null ? sr.color : Color.white, 0.4f);
            Destroy(gameObject);
            return;
        }
        transform.position = me + to.normalized * 10f * Time.deltaTime;
    }
}

public static class LootSystem
{
    static float Boost(float chance) => Mathf.Clamp01(chance * (1f + 4f * ItemSystem.Luck));

    public static void DropFor(EnemyChase e, Vector2 pos)
    {
        GameData.Ensure();
        Roll(e.TypeId, pos);
        if (e.IsBoss)
        {
            var b = GameData.BossByEnemyKey(e.TypeId);
            if (b != null && !string.IsNullOrEmpty(b.rewardItemKey))
                ItemPickup.Spawn(b.rewardItemKey, 1, pos + new Vector2(0f, 0.8f));
        }
    }

    public static void Roll(string ownerKey, Vector2 pos)
    {
        var table = GameData.LootFor(ownerKey);
        if (table == null) return;
        foreach (var le in table)
        {
            if (Random.value > Boost(le.chance)) continue;
            int qty = Random.Range(le.min, le.max + 1);
            ItemPickup.Spawn(le.itemKey, qty, pos + Random.insideUnitCircle * 0.5f);
        }
    }
}
