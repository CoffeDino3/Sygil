using System.Collections.Generic;
using UnityEngine;

public class LootEntry
{
    public string itemKey;
    public float chance;
    public int min = 1, max = 1;
}

public static class GameData
{
    public static readonly List<EnemyTypeRow> Enemies = new List<EnemyTypeRow>();
    public static readonly List<BossRow> Bosses = new List<BossRow>();
    public static readonly List<DestroyableRow> Destroyables = new List<DestroyableRow>();
    public static readonly List<ItemRow> Items = new List<ItemRow>();
    static readonly Dictionary<string, List<LootEntry>> loot = new Dictionary<string, List<LootEntry>>();
    static bool loaded;

    public const string BaseEnemyKey = "Enemy";

    public static void Ensure()
    {
        if (loaded) return;
        loaded = true;
        LoadDefaults();
#if SIGIL_DB
        LoadFromDatabase();
#endif
    }

    public static EnemyTypeRow EnemyByKey(string key)
    {
        foreach (var e in Enemies) if (e.typeKey == key) return e;
        return null;
    }

    public static ItemRow Item(string key)
    {
        foreach (var i in Items) if (i.itemKey == key) return i;
        return null;
    }

    public static BossRow BossByEnemyKey(string key)
    {
        foreach (var b in Bosses) if (b.enemyKey == key) return b;
        return null;
    }

    public static List<LootEntry> LootFor(string typeKey) => loot.TryGetValue(typeKey, out var l) ? l : null;

    public static EnemyTypeRow PickEnemy(float elapsed)
    {
        float total = 0f;
        foreach (var e in Enemies) total += Weight(e, elapsed);
        if (total <= 0f) return EnemyByKey(BaseEnemyKey);
        float roll = Random.value * total;
        foreach (var e in Enemies)
        {
            roll -= Weight(e, elapsed);
            if (roll <= 0f && Weight(e, elapsed) > 0f) return e;
        }
        return EnemyByKey(BaseEnemyKey);
    }

    static float Weight(EnemyTypeRow e, float elapsed)
    {
        if (e.category == "boss" || e.firstSpawnSeconds > elapsed) return 0f;
        if (e.typeKey == BaseEnemyKey) return 6f;
        return e.category == "elite" ? 0.35f : 3f;
    }

    static EnemyTypeRow E(string key, string name, string cat, float hp, float speed, float dmg, int xp, int start) =>
        new EnemyTypeRow { typeKey = key, displayName = name, category = cat, maxHealth = hp, moveSpeed = speed, contactDamage = dmg, xpValue = xp, firstSpawnSeconds = start };

    static ItemRow It(string key, string name, string type, string rarity, string stat, float value, int stack, string desc) =>
        new ItemRow { itemKey = key, name = name, itemType = type, rarity = rarity, effectStat = stat, effectValue = value, maxStack = stack, description = desc };

    static void L(string owner, string item, float chance, int min, int max)
    {
        if (!loot.TryGetValue(owner, out var l)) { l = new List<LootEntry>(); loot[owner] = l; }
        l.Add(new LootEntry { itemKey = item, chance = chance, min = min, max = max });
    }

    static void LoadDefaults()
    {
        Enemies.Clear(); Bosses.Clear(); Destroyables.Clear(); Items.Clear(); loot.Clear();

        Enemies.Add(E("Enemy", "Grunt", "normal", 3, 2.5f, 1, 1, 0));
        Enemies.Add(E("Runner", "Runner", "normal", 2, 4f, 1, 1, 45));
        Enemies.Add(E("Swarmer", "Swarmer", "normal", 1, 3.2f, 1, 1, 90));
        Enemies.Add(E("Brute", "Brute", "elite", 25, 1.8f, 3, 6, 150));
        Enemies.Add(E("Warden", "Stone Warden", "elite", 40, 1.5f, 3, 10, 240));
        Enemies.Add(E("HollowWarden", "Hollow Warden", "boss", 300, 2f, 4, 50, 300));
        Enemies.Add(E("GloomMatriarch", "Gloom Matriarch", "boss", 700, 2.2f, 5, 90, 600));
        Enemies.Add(E("EclipseWyrm", "Eclipse Wyrm", "boss", 1500, 2.6f, 6, 200, 900));

        Bosses.Add(new BossRow { enemyKey = "HollowWarden", title = "Keeper of the Hollow", spawnAtSeconds = 300, phaseCount = 2, rewardItemKey = "wardens_crest" });
        Bosses.Add(new BossRow { enemyKey = "GloomMatriarch", title = "Mother of Rot", spawnAtSeconds = 600, phaseCount = 3, rewardItemKey = "matriarch_fang" });
        Bosses.Add(new BossRow { enemyKey = "EclipseWyrm", title = "Devourer of Daylight", spawnAtSeconds = 900, phaseCount = 3, rewardItemKey = "eclipse_heart", isFinal = true });

        Destroyables.Add(new DestroyableRow { typeKey = "Crate", displayName = "Wooden Crate", maxHealth = 3, xpValue = 0, blocksMovement = true });
        Destroyables.Add(new DestroyableRow { typeKey = "Urn", displayName = "Clay Urn", maxHealth = 2, xpValue = 1, blocksMovement = false });
        Destroyables.Add(new DestroyableRow { typeKey = "Pillar", displayName = "Rune Pillar", maxHealth = 12, xpValue = 3, blocksMovement = true });
        Destroyables.Add(new DestroyableRow { typeKey = "Crystal", displayName = "Crystal Cluster", maxHealth = 6, xpValue = 5, blocksMovement = false });

        Items.Add(It("health_charm", "Health Charm", "passive", "common", "max_health", 2f, 5, "+2 max health"));
        Items.Add(It("swift_boots", "Swift Boots", "passive", "common", "move_speed", 0.10f, 3, "+10% move speed"));
        Items.Add(It("magnet_ring", "Magnet Ring", "passive", "uncommon", "pickup_range", 0.5f, 3, "Gems drift in from farther"));
        Items.Add(It("lucky_coin", "Lucky Coin", "passive", "uncommon", "luck", 0.05f, 4, "Better drop chances"));
        Items.Add(It("heart_fragment", "Heart Fragment", "consumable", "common", "heal", 3f, 10, "Heals 3 on pickup"));
        Items.Add(It("ember_flask", "Ember Flask", "consumable", "rare", "screen_burn", 5f, 3, "Burns everything nearby on pickup"));
        Items.Add(It("gold_shard", "Gold Shard", "currency", "common", null, 0f, 999, "Currency"));
        Items.Add(It("wardens_crest", "Warden's Crest", "relic", "rare", "armor", 0.15f, 1, "Take 15% less damage"));
        Items.Add(It("matriarch_fang", "Matriarch Fang", "relic", "rare", "damage", 0.20f, 1, "+20% damage"));
        Items.Add(It("eclipse_heart", "Eclipse Heart", "relic", "legendary", "cooldown", -0.25f, 1, "Cooldowns 25% shorter"));

        L("Enemy", "gold_shard", 0.25f, 1, 1); L("Enemy", "heart_fragment", 0.03f, 1, 1);
        L("Runner", "gold_shard", 0.25f, 1, 2);
        L("Swarmer", "gold_shard", 0.10f, 1, 1);
        L("Brute", "gold_shard", 0.8f, 2, 4); L("Brute", "health_charm", 0.15f, 1, 1); L("Brute", "swift_boots", 0.10f, 1, 1);
        L("Warden", "gold_shard", 1f, 3, 5); L("Warden", "magnet_ring", 0.20f, 1, 1);
        L("HollowWarden", "gold_shard", 1f, 10, 15);
        L("GloomMatriarch", "gold_shard", 1f, 20, 30);
        L("EclipseWyrm", "gold_shard", 1f, 40, 60);
        L("Crate", "gold_shard", 0.50f, 1, 3);
        L("Urn", "heart_fragment", 0.25f, 1, 1); L("Urn", "gold_shard", 0.30f, 1, 2);
        L("Pillar", "lucky_coin", 0.20f, 1, 1); L("Pillar", "health_charm", 0.25f, 1, 1);
        L("Crystal", "ember_flask", 0.10f, 1, 1); L("Crystal", "magnet_ring", 0.15f, 1, 1);
    }

#if SIGIL_DB
    static void LoadFromDatabase()
    {
        var db = GameDatabase.Instance;
        if (db == null || !db.useDatabaseContent || !db.IsConnected()) return;
        var enemies = db.GetEnemyTypes();
        var items = db.GetItems();
        var destr = db.GetDestroyables();
        if (enemies.Count == 0 || items.Count == 0) return;

        var enemyKey = new Dictionary<int, string>();
        var itemKey = new Dictionary<int, string>();
        foreach (var e in enemies) enemyKey[e.id] = e.typeKey;
        foreach (var i in items) itemKey[i.id] = i.itemKey;

        var bosses = db.GetBosses();
        foreach (var b in bosses)
        {
            b.enemyKey = enemyKey.TryGetValue(b.enemyTypeId, out string k) ? k : null;
            b.rewardItemKey = itemKey.TryGetValue(b.rewardItemId, out k) ? k : null;
        }

        Enemies.Clear(); Enemies.AddRange(enemies);
        Items.Clear(); Items.AddRange(items);
        Destroyables.Clear(); Destroyables.AddRange(destr);
        Bosses.Clear(); Bosses.AddRange(bosses);
        loot.Clear();
        foreach (var e in enemies)
            foreach (var d in db.GetEnemyDrops(e.id)) L(e.typeKey, d.itemKey, d.chance, d.minQty, d.maxQty);
        foreach (var x in destr)
            foreach (var d in db.GetDestroyableDrops(x.id)) L(x.typeKey, d.itemKey, d.chance, d.minQty, d.maxQty);
        Debug.Log("[GameData] loaded " + enemies.Count + " enemies, " + items.Count + " items, " + destr.Count + " props from DB");
    }
#endif
}
