#if SIGIL_DB
using System;
using System.Collections.Generic;
using Npgsql;

public partial class GameDatabase
{
    const string EnemyCols = "enemy_type_id, type_key, display_name, category, max_health, move_speed, contact_damage, xp_value, first_spawn_seconds, description";
    static EnemyTypeRow ReadEnemy(NpgsqlDataReader r) => new EnemyTypeRow
    {
        id = I(r, 0), typeKey = S(r, 1), displayName = S(r, 2), category = S(r, 3), maxHealth = F(r, 4), moveSpeed = F(r, 5),
        contactDamage = F(r, 6), xpValue = I(r, 7), firstSpawnSeconds = I(r, 8), description = S(r, 9)
    };

    public int CreateEnemyType(EnemyTypeRow e)
    {
        return Insert("INSERT INTO enemy_types (type_key, display_name, category, max_health, move_speed, contact_damage, xp_value, first_spawn_seconds, description) " +
                      "VALUES (@k, @n, @c, @h, @s, @d, @x, @f, @desc) RETURNING enemy_type_id",
                      "k", e.typeKey, "n", e.displayName, "c", e.category, "h", e.maxHealth, "s", e.moveSpeed,
                      "d", e.contactDamage, "x", e.xpValue, "f", e.firstSpawnSeconds, "desc", e.description ?? "");
    }
    public List<EnemyTypeRow> GetEnemyTypes() => Query("SELECT " + EnemyCols + " FROM enemy_types ORDER BY first_spawn_seconds, enemy_type_id", ReadEnemy);
    public EnemyTypeRow GetEnemyType(string typeKey) => QueryOne("SELECT " + EnemyCols + " FROM enemy_types WHERE type_key = @k", ReadEnemy, "k", typeKey);

    public bool UpdateEnemyType(EnemyTypeRow e)
    {
        return Exec("UPDATE enemy_types SET type_key = @k, display_name = @n, category = @c, max_health = @h, move_speed = @s, " +
                    "contact_damage = @d, xp_value = @x, first_spawn_seconds = @f, description = @desc WHERE enemy_type_id = @id",
                    "k", e.typeKey, "n", e.displayName, "c", e.category, "h", e.maxHealth, "s", e.moveSpeed,
                    "d", e.contactDamage, "x", e.xpValue, "f", e.firstSpawnSeconds, "desc", e.description ?? "", "id", e.id) > 0;
    }
    public bool DeleteEnemyType(int id) => Exec("DELETE FROM enemy_types WHERE enemy_type_id = @id", "id", id) > 0;

    const string BossCols = "boss_id, enemy_type_id, title, spawn_at_seconds, phase_count, reward_item_id, is_final";
    static BossRow ReadBoss(NpgsqlDataReader r) => new BossRow
    {
        id = I(r, 0), enemyTypeId = I(r, 1), title = S(r, 2), spawnAtSeconds = I(r, 3), phaseCount = I(r, 4),
        rewardItemId = IN(r, 5) ?? 0, isFinal = r.GetBoolean(6)
    };

    public int CreateBoss(BossRow b)
    {
        return Insert("INSERT INTO bosses (enemy_type_id, title, spawn_at_seconds, phase_count, reward_item_id, is_final) " +
                      "VALUES (@e, @t, @s, @p, @i, @f) RETURNING boss_id",
                      "e", b.enemyTypeId, "t", b.title, "s", b.spawnAtSeconds, "p", b.phaseCount,
                      "i", b.rewardItemId > 0 ? (object)b.rewardItemId : null, "f", b.isFinal);
    }
    public List<BossRow> GetBosses() => Query("SELECT " + BossCols + " FROM bosses ORDER BY spawn_at_seconds", ReadBoss);
    public BossRow GetBoss(int id) => QueryOne("SELECT " + BossCols + " FROM bosses WHERE boss_id = @id", ReadBoss, "id", id);
    public bool UpdateBoss(BossRow b)
    {
        return Exec("UPDATE bosses SET enemy_type_id = @e, title = @t, spawn_at_seconds = @s, phase_count = @p, reward_item_id = @i, is_final = @f WHERE boss_id = @id",
                    "e", b.enemyTypeId, "t", b.title, "s", b.spawnAtSeconds, "p", b.phaseCount,
                    "i", b.rewardItemId > 0 ? (object)b.rewardItemId : null, "f", b.isFinal, "id", b.id) > 0;
    }
    public bool DeleteBoss(int id) => Exec("DELETE FROM bosses WHERE boss_id = @id", "id", id) > 0;

    const string DestrCols = "destroyable_id, type_key, display_name, max_health, xp_value, blocks_movement, description";
    static DestroyableRow ReadDestr(NpgsqlDataReader r) => new DestroyableRow
    {
        id = I(r, 0), typeKey = S(r, 1), displayName = S(r, 2), maxHealth = F(r, 3), xpValue = I(r, 4),
        blocksMovement = r.GetBoolean(5), description = S(r, 6)
    };

    public int CreateDestroyable(DestroyableRow d)
    {
        return Insert("INSERT INTO destroyables (type_key, display_name, max_health, xp_value, blocks_movement, description) " +
                      "VALUES (@k, @n, @h, @x, @b, @desc) RETURNING destroyable_id",
                      "k", d.typeKey, "n", d.displayName, "h", d.maxHealth, "x", d.xpValue, "b", d.blocksMovement, "desc", d.description ?? "");
    }
    public List<DestroyableRow> GetDestroyables() => Query("SELECT " + DestrCols + " FROM destroyables ORDER BY destroyable_id", ReadDestr);
    public DestroyableRow GetDestroyable(string typeKey) => QueryOne("SELECT " + DestrCols + " FROM destroyables WHERE type_key = @k", ReadDestr, "k", typeKey);
    public bool UpdateDestroyable(DestroyableRow d)
    {
        return Exec("UPDATE destroyables SET type_key = @k, display_name = @n, max_health = @h, xp_value = @x, blocks_movement = @b, description = @desc WHERE destroyable_id = @id",
                    "k", d.typeKey, "n", d.displayName, "h", d.maxHealth, "x", d.xpValue, "b", d.blocksMovement, "desc", d.description ?? "", "id", d.id) > 0;
    }
    public bool DeleteDestroyable(int id) => Exec("DELETE FROM destroyables WHERE destroyable_id = @id", "id", id) > 0;

    const string ItemCols = "item_id, item_key, name, description, item_type, rarity, effect_stat, effect_value, max_stack";
    static ItemRow ReadItem(NpgsqlDataReader r) => new ItemRow
    {
        id = I(r, 0), itemKey = S(r, 1), name = S(r, 2), description = S(r, 3), itemType = S(r, 4), rarity = S(r, 5),
        effectStat = S(r, 6), effectValue = F(r, 7), maxStack = I(r, 8)
    };

    public int CreateItem(ItemRow i)
    {
        return Insert("INSERT INTO items (item_key, name, description, item_type, rarity, effect_stat, effect_value, max_stack) " +
                      "VALUES (@k, @n, @d, @t, @r, @s, @v, @m) RETURNING item_id",
                      "k", i.itemKey, "n", i.name, "d", i.description ?? "", "t", i.itemType, "r", i.rarity,
                      "s", i.effectStat, "v", i.effectValue, "m", i.maxStack);
    }
    public List<ItemRow> GetItems() => Query("SELECT " + ItemCols + " FROM items ORDER BY item_id", ReadItem);
    public ItemRow GetItem(string itemKey) => QueryOne("SELECT " + ItemCols + " FROM items WHERE item_key = @k", ReadItem, "k", itemKey);
    public bool UpdateItem(ItemRow i)
    {
        return Exec("UPDATE items SET item_key = @k, name = @n, description = @d, item_type = @t, rarity = @r, effect_stat = @s, effect_value = @v, max_stack = @m WHERE item_id = @id",
                    "k", i.itemKey, "n", i.name, "d", i.description ?? "", "t", i.itemType, "r", i.rarity,
                    "s", i.effectStat, "v", i.effectValue, "m", i.maxStack, "id", i.id) > 0;
    }
    public bool DeleteItem(int id) => Exec("DELETE FROM items WHERE item_id = @id", "id", id) > 0;

    static DropRow ReadDrop(NpgsqlDataReader r) => new DropRow { ownerId = I(r, 0), itemId = I(r, 1), itemName = S(r, 2), chance = F(r, 3), minQty = I(r, 4), maxQty = I(r, 5), itemKey = S(r, 6) };

    public List<DropRow> GetEnemyDrops(int enemyTypeId)
    {
        return Query("SELECT d.enemy_type_id, d.item_id, i.name, d.drop_chance, d.min_qty, d.max_qty, i.item_key FROM enemy_drops d " +
                     "JOIN items i USING (item_id) WHERE d.enemy_type_id = @id ORDER BY d.drop_chance DESC", ReadDrop, "id", enemyTypeId);
    }
    public bool SetEnemyDrop(DropRow d)
    {
        return Exec("INSERT INTO enemy_drops (enemy_type_id, item_id, drop_chance, min_qty, max_qty) VALUES (@e, @i, @c, @mn, @mx) " +
                    "ON CONFLICT (enemy_type_id, item_id) DO UPDATE SET drop_chance = @c, min_qty = @mn, max_qty = @mx",
                    "e", d.ownerId, "i", d.itemId, "c", d.chance, "mn", d.minQty, "mx", d.maxQty) > 0;
    }
    public bool RemoveEnemyDrop(int enemyTypeId, int itemId) => Exec("DELETE FROM enemy_drops WHERE enemy_type_id = @e AND item_id = @i", "e", enemyTypeId, "i", itemId) > 0;

    public List<DropRow> GetDestroyableDrops(int destroyableId)
    {
        return Query("SELECT d.destroyable_id, d.item_id, i.name, d.drop_chance, d.min_qty, d.max_qty, i.item_key FROM destroyable_drops d " +
                     "JOIN items i USING (item_id) WHERE d.destroyable_id = @id ORDER BY d.drop_chance DESC", ReadDrop, "id", destroyableId);
    }
    public bool SetDestroyableDrop(DropRow d)
    {
        return Exec("INSERT INTO destroyable_drops (destroyable_id, item_id, drop_chance, min_qty, max_qty) VALUES (@e, @i, @c, @mn, @mx) " +
                    "ON CONFLICT (destroyable_id, item_id) DO UPDATE SET drop_chance = @c, min_qty = @mn, max_qty = @mx",
                    "e", d.ownerId, "i", d.itemId, "c", d.chance, "mn", d.minQty, "mx", d.maxQty) > 0;
    }
    public bool RemoveDestroyableDrop(int destroyableId, int itemId) => Exec("DELETE FROM destroyable_drops WHERE destroyable_id = @e AND item_id = @i", "e", destroyableId, "i", itemId) > 0;

    public bool AddRunItem(int runId, string itemKey, int quantity)
    {
        return Exec("INSERT INTO run_items (run_id, item_id, quantity) SELECT @r, item_id, @q FROM items WHERE item_key = @k " +
                    "ON CONFLICT (run_id, item_id) DO UPDATE SET quantity = run_items.quantity + @q",
                    "r", runId, "k", itemKey, "q", quantity) > 0;
    }
    public List<RunItemRow> GetRunItems(int runId)
    {
        return Query("SELECT i.item_id, i.item_key, i.name, ri.quantity FROM run_items ri JOIN items i USING (item_id) WHERE ri.run_id = @r ORDER BY i.name",
                     r => new RunItemRow { itemId = I(r, 0), itemKey = S(r, 1), name = S(r, 2), quantity = I(r, 3) }, "r", runId);
    }
    public bool RemoveRunItem(int runId, string itemKey) => Exec("DELETE FROM run_items WHERE run_id = @r AND item_id = (SELECT item_id FROM items WHERE item_key = @k)", "r", runId, "k", itemKey) > 0;

    public string CrudSelfTest()
    {
        if (!IsConnected()) return "Cannot reach the database: " + LastError;
        var d = new DestroyableRow { typeKey = "_crud_test", displayName = "CRUD Test", maxHealth = 2f };
        int id = CreateDestroyable(d);
        if (id <= 0) return "Create failed: " + LastError;
        var read = GetDestroyable("_crud_test");
        if (read == null || read.id != id) return "Read failed";
        read.maxHealth = 9f;
        read.displayName = "CRUD Test Updated";
        if (!UpdateDestroyable(read)) return "Update failed: " + LastError;
        var again = GetDestroyable("_crud_test");
        if (again == null || again.maxHealth < 8.9f) return "Update did not stick";
        if (!DeleteDestroyable(id)) return "Delete failed: " + LastError;
        if (GetDestroyable("_crud_test") != null) return "Delete did not stick";
        return "CRUD test passed: row " + id;
    }
}
#endif
