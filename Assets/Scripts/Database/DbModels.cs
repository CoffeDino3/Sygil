using System;

public class PlayerRow
{
    public int id;
    public string username;
    public DateTime createdAt, lastLogin;
}

public class RunRow
{
    public int id, playerId;
    public DateTime startedAt;
    public DateTime? endedAt;
    public int durationSeconds, playerLevel, enemiesKilled, destroyablesBroken;
    public float maxHealth;
    public string outcome;
}

public class EnemyTypeRow
{
    public int id;
    public string typeKey, displayName, category = "normal", description = "";
    public float maxHealth = 3f, moveSpeed = 2.5f, contactDamage = 1f;
    public int xpValue = 1, firstSpawnSeconds;
}

public class BossRow
{
    public int id, enemyTypeId;
    public string title;
    public int spawnAtSeconds, phaseCount = 1;
    public int rewardItemId;
    public string enemyKey, rewardItemKey;
    public bool isFinal;
}

public class DestroyableRow
{
    public int id;
    public string typeKey, displayName, description = "";
    public float maxHealth = 3f;
    public int xpValue;
    public bool blocksMovement;
}

public class ItemRow
{
    public int id;
    public string itemKey, name, description = "", itemType = "passive", rarity = "common", effectStat;
    public float effectValue;
    public int maxStack = 1;
}

public class DropRow
{
    public int ownerId, itemId;
    public string itemName, itemKey;
    public float chance = 0.1f;
    public int minQty = 1, maxQty = 1;
}

public class RunItemRow
{
    public int itemId, quantity;
    public string itemKey, name;
}

public class LeaderboardRow
{
    public int rank, runId, durationSeconds, playerLevel, enemiesKilled;
    public string username, outcome;
    public DateTime startedAt;
    public float maxHealth;
    public int destroyablesBroken, sigilCount, runeCount;
    public string sigils = "";
}

public class LeaderboardFilter
{
    public static readonly string[] Outcomes = { "", "won", "died", "quit" };
    public static readonly string[] OutcomeLabels = { "All", "Won", "Died", "Quit" };
    public static readonly int[] DayOptions = { 0, 1, 7, 30 };
    public static readonly string[] DayLabels = { "All time", "24h", "7d", "30d" };
    public static readonly string[] SortLabels = { "Rank", "Kills", "Level", "Newest" };

    public string outcome = "";
    public bool mineOnly;
    public int days;
    public int sort;
    public int limit = 50;

    public bool HasFilters => outcome != "" || mineOnly || days != 0;
    public string OutcomeLabel => OutcomeLabels[Math.Max(0, Array.IndexOf(Outcomes, outcome))];
    public string DaysLabel => DayLabels[Math.Max(0, Array.IndexOf(DayOptions, days))];
    public string SortLabel => SortLabels[Math.Max(0, Math.Min(sort, SortLabels.Length - 1))];

    public void CycleOutcome() => outcome = Outcomes[(Array.IndexOf(Outcomes, outcome) + 1) % Outcomes.Length];
    public void CycleDays() => days = DayOptions[(Array.IndexOf(DayOptions, days) + 1) % DayOptions.Length];
    public void CycleSort() => sort = (sort + 1) % SortLabels.Length;

    public string Describe()
    {
        return "Result: " + OutcomeLabel + " | Player: " + (mineOnly ? "Me" : "All") +
               " | Period: " + DaysLabel + " | Sort: " + SortLabel;
    }
}
