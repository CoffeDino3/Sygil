using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using UnityEngine;

public static class LeaderboardExport
{
    public enum Format { Txt, Csv, Xml, Json, Bin }

    static readonly string[] Ext = { "txt", "csv", "xml", "json", "bin" };
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    const string DateFmt = "yyyy-MM-dd HH:mm:ss";
    const int BinVersion = 1;

    public static string Folder
    {
        get
        {
            var dir = new DirectoryInfo(Application.dataPath);
            while (dir != null)
            {
                if (string.Equals(dir.Name, "Sygil", StringComparison.OrdinalIgnoreCase) && dir.Parent != null)
                    return dir.Parent.FullName;
                dir = dir.Parent;
            }
            return Path.Combine(Application.persistentDataPath, "Leaderboard");
        }
    }

    public static string Save(List<LeaderboardRow> rows, Format format, LeaderboardFilter filter, out string path)
    {
        path = null;
        if (rows == null || rows.Count == 0) return "Nothing to export";
        if (filter == null) filter = new LeaderboardFilter();

        try
        {
            Directory.CreateDirectory(Folder);
            string ext = Ext[(int)format];
            string file = Path.Combine(Folder, "leaderboard_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv) + "." + ext);

            switch (format)
            {
                case Format.Txt: File.WriteAllText(file, BuildTxt(rows, filter), new UTF8Encoding(false)); break;
                case Format.Csv: File.WriteAllText(file, BuildCsv(rows), new UTF8Encoding(true)); break; // BOM for excel
                case Format.Json: File.WriteAllText(file, BuildJson(rows, filter), new UTF8Encoding(false)); break;
                case Format.Xml: WriteXml(file, rows, filter); break;
                default: WriteBin(file, rows); break;
            }
            path = file;
            return "Exported " + rows.Count + " runs (" + ext.ToUpperInvariant() + ")";
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Export] " + e.Message);
            return "Export failed: " + e.Message;
        }
    }

    static string TimeStr(int seconds) => (seconds / 60) + ":" + (seconds % 60).ToString("00", Inv);
    static string Stamp(DateTime d) => d.ToString(DateFmt, Inv);
    static string Num(float f) => f.ToString("0.##", Inv);

    static string Fit(string s, int w)
    {
        s ??= "";
        return s.Length <= w ? s.PadRight(w) : s.Substring(0, w - 1) + " ";
    }

    static string BuildTxt(List<LeaderboardRow> rows, LeaderboardFilter filter)
    {
        var sb = new StringBuilder();
        sb.AppendLine("SIGIL LEADERBOARD");
        sb.AppendLine("Exported: " + Stamp(DateTime.Now));
        sb.AppendLine(filter.Describe());
        sb.AppendLine("Runs: " + rows.Count);
        sb.AppendLine();

        string head = Fit("RANK", 6) + Fit("PLAYER", 20) + Fit("RESULT", 8) + Fit("TIME", 8) + Fit("LEVEL", 7) +
                      Fit("KILLS", 7) + Fit("BROKEN", 8) + Fit("HP", 6) + Fit("SIGILS", 7) + Fit("RUNES", 7) + Fit("STARTED", 20) + "LOADOUT";
        sb.AppendLine(head);
        sb.AppendLine(new string('-', head.Length + 20));
        foreach (var r in rows)
        {
            sb.AppendLine(Fit("#" + r.rank, 6) + Fit(r.username, 20) + Fit(r.outcome, 8) + Fit(TimeStr(r.durationSeconds), 8) +
                          Fit(r.playerLevel.ToString(Inv), 7) + Fit(r.enemiesKilled.ToString(Inv), 7) +
                          Fit(r.destroyablesBroken.ToString(Inv), 8) + Fit(Num(r.maxHealth), 6) +
                          Fit(r.sigilCount.ToString(Inv), 7) + Fit(r.runeCount.ToString(Inv), 7) +
                          Fit(Stamp(r.startedAt), 20) + (r.sigils ?? ""));
        }
        return sb.ToString();
    }

    static string Csv(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if ("=+-@".IndexOf(s[0]) >= 0) s = "'" + s; // stop excel formula injection
        if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
            s = "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    static string BuildCsv(List<LeaderboardRow> rows)
    {
        var sb = new StringBuilder();
        sb.Append("rank,run_id,player,outcome,duration_seconds,duration,player_level,enemies_killed,destroyables_broken,max_health,sigil_count,rune_count,sigils,started_at\r\n");
        foreach (var r in rows)
        {
            sb.Append(r.rank.ToString(Inv)).Append(',')
              .Append(r.runId.ToString(Inv)).Append(',')
              .Append(Csv(r.username)).Append(',')
              .Append(Csv(r.outcome)).Append(',')
              .Append(r.durationSeconds.ToString(Inv)).Append(',')
              .Append(TimeStr(r.durationSeconds)).Append(',')
              .Append(r.playerLevel.ToString(Inv)).Append(',')
              .Append(r.enemiesKilled.ToString(Inv)).Append(',')
              .Append(r.destroyablesBroken.ToString(Inv)).Append(',')
              .Append(Num(r.maxHealth)).Append(',')
              .Append(r.sigilCount.ToString(Inv)).Append(',')
              .Append(r.runeCount.ToString(Inv)).Append(',')
              .Append(Csv(r.sigils)).Append(',')
              .Append(Stamp(r.startedAt)).Append("\r\n");
        }
        return sb.ToString();
    }

    static string J(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s ?? "")
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", Inv));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    static string BuildJson(List<LeaderboardRow> rows, LeaderboardFilter f)
    {
        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append("  \"exportedAt\": ").Append(J(Stamp(DateTime.Now))).Append(",\n");
        sb.Append("  \"filters\": { \"result\": ").Append(J(string.IsNullOrEmpty(f.outcome) ? "all" : f.outcome))
          .Append(", \"onlyMe\": ").Append(f.mineOnly ? "true" : "false")
          .Append(", \"periodDays\": ").Append(f.days.ToString(Inv))
          .Append(", \"sort\": ").Append(J(f.SortLabel.ToLowerInvariant())).Append(" },\n");
        sb.Append("  \"count\": ").Append(rows.Count.ToString(Inv)).Append(",\n");
        sb.Append("  \"runs\": [\n");
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            sb.Append("    {")
              .Append("\"rank\": ").Append(r.rank.ToString(Inv))
              .Append(", \"runId\": ").Append(r.runId.ToString(Inv))
              .Append(", \"player\": ").Append(J(r.username))
              .Append(", \"outcome\": ").Append(J(r.outcome))
              .Append(", \"durationSeconds\": ").Append(r.durationSeconds.ToString(Inv))
              .Append(", \"playerLevel\": ").Append(r.playerLevel.ToString(Inv))
              .Append(", \"enemiesKilled\": ").Append(r.enemiesKilled.ToString(Inv))
              .Append(", \"destroyablesBroken\": ").Append(r.destroyablesBroken.ToString(Inv))
              .Append(", \"maxHealth\": ").Append(Num(r.maxHealth))
              .Append(", \"sigilCount\": ").Append(r.sigilCount.ToString(Inv))
              .Append(", \"runeCount\": ").Append(r.runeCount.ToString(Inv))
              .Append(", \"sigils\": ").Append(J(r.sigils))
              .Append(", \"startedAt\": ").Append(J(r.startedAt.ToString("yyyy-MM-ddTHH:mm:ss", Inv)))
              .Append(i < rows.Count - 1 ? "},\n" : "}\n");
        }
        sb.Append("  ]\n}\n");
        return sb.ToString();
    }

    static void WriteXml(string file, List<LeaderboardRow> rows, LeaderboardFilter f)
    {
        var s = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
        using (var w = XmlWriter.Create(file, s))
        {
            w.WriteStartDocument();
            w.WriteStartElement("Leaderboard");
            w.WriteAttributeString("exportedAt", Stamp(DateTime.Now));
            w.WriteAttributeString("count", rows.Count.ToString(Inv));

            w.WriteStartElement("Filters");
            w.WriteAttributeString("result", string.IsNullOrEmpty(f.outcome) ? "all" : f.outcome);
            w.WriteAttributeString("onlyMe", f.mineOnly ? "true" : "false");
            w.WriteAttributeString("periodDays", f.days.ToString(Inv));
            w.WriteAttributeString("sort", f.SortLabel.ToLowerInvariant());
            w.WriteEndElement();

            foreach (var r in rows)
            {
                w.WriteStartElement("Run");
                w.WriteAttributeString("rank", r.rank.ToString(Inv));
                w.WriteAttributeString("id", r.runId.ToString(Inv));
                w.WriteElementString("Player", r.username ?? "");
                w.WriteElementString("Outcome", r.outcome ?? "");
                w.WriteElementString("DurationSeconds", r.durationSeconds.ToString(Inv));
                w.WriteElementString("PlayerLevel", r.playerLevel.ToString(Inv));
                w.WriteElementString("EnemiesKilled", r.enemiesKilled.ToString(Inv));
                w.WriteElementString("DestroyablesBroken", r.destroyablesBroken.ToString(Inv));
                w.WriteElementString("MaxHealth", Num(r.maxHealth));
                w.WriteElementString("SigilCount", r.sigilCount.ToString(Inv));
                w.WriteElementString("RuneCount", r.runeCount.ToString(Inv));
                w.WriteElementString("Sigils", r.sigils ?? "");
                w.WriteElementString("StartedAt", r.startedAt.ToString("yyyy-MM-ddTHH:mm:ss", Inv));
                w.WriteEndElement();
            }
            w.WriteEndElement();
            w.WriteEndDocument();
        }
    }

    static void WriteBin(string file, List<LeaderboardRow> rows)
    {
        using (var w = new BinaryWriter(File.Create(file), new UTF8Encoding(false)))
        {
            w.Write(new[] { (byte)'S', (byte)'G', (byte)'L', (byte)'B' });
            w.Write(BinVersion);
            w.Write(rows.Count);
            foreach (var r in rows)
            {
                w.Write(r.rank);
                w.Write(r.runId);
                w.Write(r.username ?? "");
                w.Write(r.outcome ?? "");
                w.Write(r.durationSeconds);
                w.Write(r.playerLevel);
                w.Write(r.enemiesKilled);
                w.Write(r.destroyablesBroken);
                w.Write(r.maxHealth);
                w.Write(r.sigilCount);
                w.Write(r.runeCount);
                w.Write(r.sigils ?? "");
                w.Write(r.startedAt.Ticks);
            }
        }
    }

    public static List<LeaderboardRow> ReadBin(string file)
    {
        var rows = new List<LeaderboardRow>();
        using (var r = new BinaryReader(File.OpenRead(file), new UTF8Encoding(false)))
        {
            byte[] magic = r.ReadBytes(4);
            if (magic.Length != 4 || magic[0] != 'S' || magic[1] != 'G' || magic[2] != 'L' || magic[3] != 'B')
                throw new InvalidDataException("Not a leaderboard file");
            if (r.ReadInt32() != BinVersion) throw new InvalidDataException("Unsupported leaderboard file version");

            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var row = new LeaderboardRow
                {
                    rank = r.ReadInt32(),
                    runId = r.ReadInt32(),
                    username = r.ReadString(),
                    outcome = r.ReadString(),
                    durationSeconds = r.ReadInt32(),
                    playerLevel = r.ReadInt32(),
                    enemiesKilled = r.ReadInt32(),
                    destroyablesBroken = r.ReadInt32(),
                    maxHealth = r.ReadSingle(),
                    sigilCount = r.ReadInt32(),
                    runeCount = r.ReadInt32(),
                    sigils = r.ReadString(),
                    startedAt = new DateTime(r.ReadInt64())
                };
                rows.Add(row);
            }
        }
        return rows;
    }
}
