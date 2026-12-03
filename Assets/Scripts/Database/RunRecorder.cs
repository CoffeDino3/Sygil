using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RunRecorder : MonoBehaviour
{
    public static RunRecorder Instance { get; private set; }

    public static int RunId { get; private set; }
    public static int PlayerId { get; private set; }
    public static bool InRun => RunId > 0;

    public static readonly Dictionary<string, int> Kills = new Dictionary<string, int>();
    public static readonly Dictionary<string, int> Destroyed = new Dictionary<string, int>();
    public static int TotalKills { get; private set; }
    public static int TotalDestroyed { get; private set; }
    public static string BoardError { get; private set; }

    public static string PlayerName
    {
        get => PlayerPrefs.GetString("sigil_player_name", "Player");
        set => PlayerPrefs.SetString("sigil_player_name", string.IsNullOrWhiteSpace(value) ? "Player" : value.Trim());
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        new GameObject("RunRecorder").AddComponent<RunRecorder>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void Start() => BeginRun();
    void OnDestroy() { if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded; }
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => BeginRun();
    void OnApplicationQuit() => EndRun("quit");

    public static void NoteKill(string typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return;
        Kills.TryGetValue(typeId, out int n);
        Kills[typeId] = n + 1;
        TotalKills++;
    }

    public static void NoteDestroyed(string typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return;
        Destroyed.TryGetValue(typeId, out int n);
        Destroyed[typeId] = n + 1;
        TotalDestroyed++;
    }

    static void ResetCounters()
    {
        Kills.Clear();
        Destroyed.Clear();
        TotalKills = 0;
        TotalDestroyed = 0;
        ItemSystem.ResetRun();
    }

#if SIGIL_DB
    public static void BeginRun()
    {
        if (InRun) EndRun("quit");
        ResetCounters();
        var db = GameDatabase.Instance;
        if (db == null || !db.recordRuns) return;
        var pc = FindFirstObjectByType<PlayerController>();
        var hp = pc != null ? pc.GetComponent<Health>() : null;
        int pid = db.GetOrCreatePlayer(PlayerName);
        if (pid <= 0) return;
        PlayerId = pid;
        RunId = db.StartRun(pid, hp != null ? hp.Max : 10f);
        if (RunId <= 0) RunId = 0;
    }

    public static void EndRun(string outcome)
    {
        if (!InRun) return;
        int id = RunId;
        RunId = 0;
        var db = GameDatabase.Instance;
        if (db == null) return;
        var xp = PlayerXP.Instance;
        var caster = SigilCaster.Instance;
        if (caster != null) db.SaveRunState(id, caster, Kills, Destroyed, ItemSystem.Owned);
        db.FinishRun(id, outcome, Mathf.RoundToInt(Time.timeSinceLevelLoad), xp != null ? xp.Level : 1, TotalKills, TotalDestroyed);
    }

    public static string SaveNow()
    {
        var db = GameDatabase.Instance;
        if (db == null || !InRun) return "No run active. " + (db != null ? db.LastError : "");
        var caster = SigilCaster.Instance;
        var xp = PlayerXP.Instance;
        bool ok = caster != null && db.SaveRunState(RunId, caster, Kills, Destroyed, ItemSystem.Owned);
        if (ok) db.UpdateRunProgress(RunId, Mathf.RoundToInt(Time.timeSinceLevelLoad), xp != null ? xp.Level : 1, TotalKills, TotalDestroyed);
        return ok ? "Saved run #" + RunId : "Save failed: " + db.LastError;
    }

    public static string LoadLast()
    {
        var db = GameDatabase.Instance;
        if (db == null || PlayerId <= 0) return "DB not connected. " + (db != null ? db.LastError : "");
        int runId = db.GetLastSavedRunId(PlayerId);
        if (runId <= 0) return "No save found";
        return db.LoadRunState(runId, SigilCaster.Instance) ? "Loaded run #" + runId : "Load failed: " + db.LastError;
    }

    public static string DeleteLastSave()
    {
        var db = GameDatabase.Instance;
        if (db == null || PlayerId <= 0) return "DB not connected. " + (db != null ? db.LastError : "");
        int runId = db.GetLastSavedRunId(PlayerId);
        if (runId <= 0) return "No save to delete";
        bool wasCurrent = runId == RunId;
        bool ok = db.DeleteRun(runId);
        if (ok && wasCurrent) RunId = db.StartRun(PlayerId, 10f);
        return ok ? "Deleted run #" + runId : "Delete failed: " + db.LastError;
    }

    public static string CrudTest() => GameDatabase.Instance == null ? "Database is off" : GameDatabase.Instance.CrudSelfTest();

    public static List<LeaderboardRow> GetLeaderboard(LeaderboardFilter filter)
    {
        if (filter == null) filter = new LeaderboardFilter();
        var db = GameDatabase.Instance;
        var rows = db != null ? db.GetLeaderboard(filter, PlayerName) : new List<LeaderboardRow>();
        if (rows.Count > 0) BoardError = null;
        else if (db != null && db.LastError != null) BoardError = db.LastError;
        else BoardError = filter.HasFilters ? "No runs match filters" : "No finished runs yet";
        return rows;
    }

    public static List<LeaderboardRow> GetLeaderboard(int limit) => GetLeaderboard(new LeaderboardFilter { limit = limit });
#else
    public static void BeginRun() => ResetCounters();
    public static void EndRun(string outcome) { }
    const string Off = "Database is off. Install Npgsql and add SIGIL_DB to Scripting Define Symbols.";
    public static string SaveNow() => Off;
    public static string LoadLast() => Off;
    public static string DeleteLastSave() => Off;
    public static string CrudTest() => Off;
    public static List<LeaderboardRow> GetLeaderboard(LeaderboardFilter filter) { BoardError = Off; return new List<LeaderboardRow>(); }
    public static List<LeaderboardRow> GetLeaderboard(int limit) { BoardError = Off; return new List<LeaderboardRow>(); }
#endif
}
