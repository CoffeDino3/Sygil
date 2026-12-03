#if SIGIL_DB
using System;
using System.Collections.Generic;
using Npgsql;
using UnityEngine;

public partial class GameDatabase : MonoBehaviour
{
    static GameDatabase instance;
    public static GameDatabase Instance
    {
        get
        {
            if (instance == null) instance = FindFirstObjectByType<GameDatabase>();
            if (instance == null)
                instance = new GameObject("GameDatabase").AddComponent<GameDatabase>();
            return instance;
        }
    }

    [Header("PostgreSQL connection")]
    public string host = "localhost";
    public int port = 5432;
    public string database = "sigil_game";
    public string username = "postgres";
    public string password = "1234";
    [Header("Behaviour")]
    public bool recordRuns = true;
    public bool useDatabaseContent = true;

    public string LastError { get; private set; }
    float retryAt;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    string ConnectionString =>
        $"Host={host};Port={port};Database={database};Username={username};Password={password};Timeout=2;Command Timeout=5";

    T Run<T>(Func<NpgsqlConnection, T> work, T fallback)
    {
        if (Time.realtimeSinceStartup < retryAt)
        {
            LastError = "Database is offline, retrying soon";
            return fallback;
        }
        bool opened = false;
        try
        {
            using (var c = new NpgsqlConnection(ConnectionString))
            {
                c.Open();
                opened = true;
                LastError = null;
                return work(c);
            }
        }
        catch (Exception e)
        {
            LastError = e.Message;
            if (!opened) retryAt = Time.realtimeSinceStartup + 60f;
            Debug.LogWarning("[DB] " + e.Message);
            return fallback;
        }
    }

    static NpgsqlCommand Cmd(NpgsqlConnection c, NpgsqlTransaction tx, string sql, object[] kv)
    {
        var cmd = new NpgsqlCommand(sql, c, tx);
        for (int i = 0; i + 1 < kv.Length; i += 2)
            cmd.Parameters.AddWithValue((string)kv[i], kv[i + 1] ?? DBNull.Value);
        return cmd;
    }

    static int ExecOn(NpgsqlConnection c, NpgsqlTransaction tx, string sql, params object[] kv)
    {
        using (var cmd = Cmd(c, tx, sql, kv)) return cmd.ExecuteNonQuery();
    }

    static object ScalarOn(NpgsqlConnection c, NpgsqlTransaction tx, string sql, params object[] kv)
    {
        using (var cmd = Cmd(c, tx, sql, kv)) return cmd.ExecuteScalar();
    }

    int Exec(string sql, params object[] kv) => Run(c => ExecOn(c, null, sql, kv), 0);

    int Insert(string sql, params object[] kv)
    {
        return Run(c =>
        {
            object o = ScalarOn(c, null, sql, kv);
            return o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o);
        }, 0);
    }

    List<T> Query<T>(string sql, Func<NpgsqlDataReader, T> map, params object[] kv)
    {
        return Run(c =>
        {
            var list = new List<T>();
            using (var cmd = Cmd(c, null, sql, kv))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(map(r));
            return list;
        }, new List<T>());
    }

    T QueryOne<T>(string sql, Func<NpgsqlDataReader, T> map, params object[] kv) where T : class
    {
        var l = Query(sql, map, kv);
        return l.Count > 0 ? l[0] : null;
    }

    static int I(NpgsqlDataReader r, int i) => Convert.ToInt32(r.GetValue(i));
    static int? IN(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? (int?)null : Convert.ToInt32(r.GetValue(i));
    static float F(NpgsqlDataReader r, int i) => Convert.ToSingle(r.GetValue(i));
    static string S(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    public bool IsConnected() => Run(c => true, false);

    const string PlayerCols = "player_id, username, created_at, last_login";
    static PlayerRow ReadPlayer(NpgsqlDataReader r) => new PlayerRow { id = I(r, 0), username = S(r, 1), createdAt = r.GetDateTime(2), lastLogin = r.GetDateTime(3) };

    public int CreatePlayer(string name) => Insert("INSERT INTO players (username) VALUES (@n) RETURNING player_id", "n", name);
    public int GetOrCreatePlayer(string name) => Insert("INSERT INTO players (username) VALUES (@n) ON CONFLICT (username) DO UPDATE SET last_login = now() RETURNING player_id", "n", name);
    public PlayerRow GetPlayer(int id) => QueryOne("SELECT " + PlayerCols + " FROM players WHERE player_id = @id", ReadPlayer, "id", id);
    public PlayerRow GetPlayerByName(string name) => QueryOne("SELECT " + PlayerCols + " FROM players WHERE username = @n", ReadPlayer, "n", name);
    public List<PlayerRow> GetPlayers() => Query("SELECT " + PlayerCols + " FROM players ORDER BY player_id", ReadPlayer);
    public bool RenamePlayer(int id, string newName) => Exec("UPDATE players SET username = @n WHERE player_id = @id", "n", newName, "id", id) > 0;
    public bool DeletePlayer(int id) => Exec("DELETE FROM players WHERE player_id = @id", "id", id) > 0;

    const string RunCols = "run_id, player_id, started_at, ended_at, duration_seconds, player_level, max_health, enemies_killed, destroyables_broken, outcome";
    static RunRow ReadRun(NpgsqlDataReader r) => new RunRow
    {
        id = I(r, 0),
        playerId = I(r, 1),
        startedAt = r.GetDateTime(2),
        endedAt = r.IsDBNull(3) ? (DateTime?)null : r.GetDateTime(3),
        durationSeconds = I(r, 4),
        playerLevel = I(r, 5),
        maxHealth = F(r, 6),
        enemiesKilled = I(r, 7),
        destroyablesBroken = I(r, 8),
        outcome = S(r, 9)
    };

    public int StartRun(int playerId, float maxHealth) => Insert("INSERT INTO runs (player_id, max_health) VALUES (@p, @h) RETURNING run_id", "p", playerId, "h", maxHealth);
    public RunRow GetRun(int runId) => QueryOne("SELECT " + RunCols + " FROM runs WHERE run_id = @id", ReadRun, "id", runId);
    public List<RunRow> GetRecentRuns(int playerId, int limit) => Query("SELECT " + RunCols + " FROM runs WHERE player_id = @p ORDER BY started_at DESC LIMIT @l", ReadRun, "p", playerId, "l", limit);

    public bool UpdateRun(RunRow r)
    {
        return Exec("UPDATE runs SET duration_seconds = @d, player_level = @lv, max_health = @h, enemies_killed = @k, " +
                    "destroyables_broken = @b, outcome = @o WHERE run_id = @id",
                    "d", r.durationSeconds, "lv", r.playerLevel, "h", r.maxHealth, "k", r.enemiesKilled,
                    "b", r.destroyablesBroken, "o", r.outcome, "id", r.id) > 0;
    }

    public bool UpdateRunProgress(int runId, int seconds, int level, int kills, int broken)
    {
        return Exec("UPDATE runs SET duration_seconds = @d, player_level = @lv, enemies_killed = @k, destroyables_broken = @b WHERE run_id = @id",
                    "d", seconds, "lv", level, "k", kills, "b", broken, "id", runId) > 0;
    }

    public bool FinishRun(int runId, string outcome, int seconds, int level, int kills, int broken)
    {
        return Run(c =>
        {
            ScalarOn(c, null, "SELECT fn_finish_run(@id, @o, @d, @lv, @k, @b)",
                     "id", runId, "o", outcome, "d", seconds, "lv", level, "k", kills, "b", broken);
            return true;
        }, false);
    }

    public bool DeleteRun(int runId) => Exec("DELETE FROM runs WHERE run_id = @id", "id", runId) > 0;

    public int GetLastSavedRunId(int playerId)
    {
        return Run(c =>
        {
            object o = ScalarOn(c, null,
                "SELECT r.run_id FROM runs r WHERE r.player_id = @p AND EXISTS (SELECT 1 FROM run_sigils s WHERE s.run_id = r.run_id) " +
                "ORDER BY r.started_at DESC LIMIT 1", "p", playerId);
            return o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o);
        }, 0);
    }

    static readonly string[] BoardOrder =
    {
        "(r.outcome = 'won') DESC, r.duration_seconds DESC, r.run_id",
        "r.enemies_killed DESC, r.duration_seconds DESC, r.run_id",
        "r.player_level DESC, r.duration_seconds DESC, r.run_id",
        "r.started_at DESC, r.run_id DESC"
    };

    public List<LeaderboardRow> GetLeaderboard(LeaderboardFilter f, string playerName)
    {
        if (f == null) f = new LeaderboardFilter();
        string order = BoardOrder[Math.Max(0, Math.Min(f.sort, BoardOrder.Length - 1))];
        return Query(
            "SELECT row_number() OVER (ORDER BY " + order + ") AS pos, r.run_id, p.username, r.duration_seconds, r.player_level, " +
            "r.enemies_killed, r.outcome, r.started_at, r.max_health, r.destroyables_broken, " +
            "(SELECT count(*) FROM run_sigils x WHERE x.run_id = r.run_id), " +
            "(SELECT count(*) FROM run_runes x WHERE x.run_id = r.run_id), " +
            "(SELECT string_agg(s.sigil_key, ', ' ORDER BY x.slot_index) FROM run_sigils x JOIN sigils s ON s.sigil_id = x.sigil_id WHERE x.run_id = r.run_id) " +
            "FROM runs r JOIN players p ON p.player_id = r.player_id " +
            "WHERE r.outcome <> 'in_progress' " +
            "AND (@o = '' OR r.outcome = @o) " +
            "AND (@u = '' OR p.username = @u) " +
            "AND (@d = 0 OR r.started_at >= now() - make_interval(days => @d)) " +
            "ORDER BY " + order + " LIMIT @l",
            r => new LeaderboardRow
            {
                rank = I(r, 0),
                runId = I(r, 1),
                username = S(r, 2),
                durationSeconds = I(r, 3),
                playerLevel = I(r, 4),
                enemiesKilled = I(r, 5),
                outcome = S(r, 6),
                startedAt = r.GetDateTime(7),
                maxHealth = F(r, 8),
                destroyablesBroken = I(r, 9),
                sigilCount = I(r, 10),
                runeCount = I(r, 11),
                sigils = S(r, 12) ?? ""
            },
            "o", f.outcome ?? "", "u", f.mineOnly ? (playerName ?? "") : "", "d", f.days, "l", Math.Max(1, f.limit));
    }

    public List<LeaderboardRow> GetLeaderboard(int limit, string playerName) => GetLeaderboard(new LeaderboardFilter { limit = limit }, playerName);

    public bool SaveRunState(int runId, SigilCaster caster, Dictionary<string, int> kills, Dictionary<string, int> destroyed, Dictionary<string, int> items = null)
    {
        if (caster == null) return false;
        return Run(c =>
        {
            using (var tx = c.BeginTransaction())
            {
                ExecOn(c, tx, "DELETE FROM run_runes WHERE run_id = @r", "r", runId);
                ExecOn(c, tx, "DELETE FROM run_sigils WHERE run_id = @r", "r", runId);
                ExecOn(c, tx, "DELETE FROM run_kills WHERE run_id = @r", "r", runId);
                ExecOn(c, tx, "DELETE FROM run_destroyed WHERE run_id = @r", "r", runId);
                ExecOn(c, tx, "DELETE FROM run_items WHERE run_id = @r", "r", runId);

                for (int slot = 0; slot < caster.Owned.Count; slot++)
                {
                    var s = caster.Owned[slot];
                    int rowId = Convert.ToInt32(ScalarOn(c, tx,
                        "INSERT INTO run_sigils (run_id, sigil_id, slot_index, level) " +
                        "VALUES (@r, (SELECT sigil_id FROM sigils WHERE sigil_key = @k), @slot, @lv) RETURNING run_sigil_id",
                        "r", runId, "k", s.def.kind.ToString(), "slot", slot, "lv", s.level));
                    foreach (var rune in s.runes) InsertRune(c, tx, runId, rune, rowId);
                }
                foreach (var rune in caster.RuneBag) InsertRune(c, tx, runId, rune, 0);

                if (kills != null)
                    foreach (var kv in kills)
                        ExecOn(c, tx, "INSERT INTO run_kills (run_id, enemy_type_id, kills) SELECT @r, enemy_type_id, @n FROM enemy_types WHERE type_key = @k",
                               "r", runId, "n", kv.Value, "k", kv.Key);
                if (destroyed != null)
                    foreach (var kv in destroyed)
                        ExecOn(c, tx, "INSERT INTO run_destroyed (run_id, destroyable_id, broken) SELECT @r, destroyable_id, @n FROM destroyables WHERE type_key = @k",
                               "r", runId, "n", kv.Value, "k", kv.Key);
                if (items != null)
                    foreach (var kv in items)
                        ExecOn(c, tx, "INSERT INTO run_items (run_id, item_id, quantity) SELECT @r, item_id, @n FROM items WHERE item_key = @k",
                               "r", runId, "n", kv.Value, "k", kv.Key);
                tx.Commit();
            }
            return true;
        }, false);
    }

    static void InsertRune(NpgsqlConnection c, NpgsqlTransaction tx, int runId, RuneItem rune, int runSigilId)
    {
        ExecOn(c, tx, "INSERT INTO run_runes (run_id, rune_id, level, run_sigil_id) VALUES (@r, (SELECT rune_id FROM runes WHERE rune_key = @k), @lv, @s)",
               "r", runId, "k", rune.kind.ToString(), "lv", rune.level, "s", runSigilId > 0 ? (object)runSigilId : null);
    }

    class SigilSave { public int rowId; public string key; public int level; }
    class RuneSave { public string key; public int level; public int sigilRowId; }

    public bool LoadRunState(int runId, SigilCaster caster)
    {
        if (caster == null) return false;
        var sigils = Query("SELECT rs.run_sigil_id, s.sigil_key, rs.level FROM run_sigils rs JOIN sigils s USING (sigil_id) WHERE rs.run_id = @r ORDER BY rs.slot_index",
            r => new SigilSave { rowId = I(r, 0), key = S(r, 1), level = I(r, 2) }, "r", runId);
        if (sigils.Count == 0) return false;

        var runes = Query("SELECT ru.rune_key, rr.level, rr.run_sigil_id FROM run_runes rr JOIN runes ru USING (rune_id) WHERE rr.run_id = @r ORDER BY rr.run_rune_id",
            r => new RuneSave { key = S(r, 0), level = I(r, 1), sigilRowId = IN(r, 2) ?? 0 }, "r", runId);

        caster.Owned.Clear();
        caster.RuneBag.Clear();
        var kindOfRow = new Dictionary<int, SigilKind>();
        foreach (var s in sigils)
        {
            if (!Enum.TryParse(s.key, out SigilKind kind)) continue;
            if (!caster.Learn(kind)) continue;
            for (int lv = 2; lv <= s.level; lv++) caster.Upgrade(kind);
            kindOfRow[s.rowId] = kind;
        }
        foreach (var rs in runes)
        {
            if (!Enum.TryParse(rs.key, out RuneKind rk)) continue;
            caster.AddRune(rk, rs.level);
            var item = caster.RuneBag[caster.RuneBag.Count - 1];
            if (rs.sigilRowId > 0 && kindOfRow.TryGetValue(rs.sigilRowId, out SigilKind owner))
            {
                var si = caster.Find(owner);
                if (si != null) caster.Equip(item, si);
            }
        }
        return true;
    }
}
#endif
