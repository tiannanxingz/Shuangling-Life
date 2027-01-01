using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// Local-only. The desktop and a separately launched app-server do not share
// in-memory thread states. Use the read-only index and lifecycle event headers.
internal sealed class TaskFeed
{
    internal sealed class Item
    {
        public string Title;
        public string State;
        public DateTime Changed;
        public bool Active
        {
            get
            {
                return State == "进行中" || State == "等待回应";
            }
        }
    }

    private sealed class Cursor
    {
        public long Position;
        public DateTime Modified;
        public string State;
        public DateTime Ended;
    }

    private readonly Dictionary<string, Cursor> tails =
        new Dictionary<string, Cursor>(StringComparer.OrdinalIgnoreCase);
    private static readonly Regex eventHeader = new Regex(
        @"^\{""timestamp"":""(?<when>[^""]+)"",.*?""type"":""event_msg"",""payload"":\{""type"":""(?<event>[a-z_]+)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex spaces = new Regex(@"[\p{C}\s]+");

    private static string Lifecycle(string header, out DateTime when)
    {
        when = DateTime.MinValue;
        var match = eventHeader.Match(header);
        if (!match.Success)
            return null;
        DateTime.TryParse(match.Groups["when"].Value, null,
            System.Globalization.DateTimeStyles.AdjustToUniversal, out when);
        switch (match.Groups["event"].Value)
        {
            case "task_started":
            case "turn_started":
            case "user_input_response":
                return "进行中";
            case "request_user_input":
                return "等待回应";
            case "turn_aborted":
            case "task_cancelled":
                return "已中断";
            case "turn_failed":
            case "task_failed":
                return "失败";
            case "task_complete":
            case "turn_complete":
                return "已完成";
            default:
                return null;
        }
    }

    // Follow a session incrementally, backwards from the last complete line.
    // Never deserialize a conversation, tool output or assistant message.
    private Cursor ReadState(string file)
    {
        var info = new FileInfo(file);
        if (!info.Exists || info.LastWriteTimeUtc < DateTime.UtcNow.AddHours(-3))
            return null;
        Cursor prev;
        if (!tails.TryGetValue(file, out prev) || prev.Position > info.Length)
            prev = new Cursor();
        if (prev.Position == info.Length && prev.Modified == info.LastWriteTimeUtc)
            return prev;
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.RandomAccess))
        {
            long end = stream.Length, limit = Math.Max(prev.Position, end - 16 * 1024 * 1024);
            long pos = end, complete = 0;
            byte[] buffer = new byte[65536 + 384];
            bool found = false;
            while (pos > limit && !found)
            {
                long start = Math.Max(limit, pos - 65536);
                int size = (int)(pos - start);
                stream.Position = start;
                int read = stream.Read(buffer, 0, (int)Math.Min(end - start, size + 384));
                if (read < size)
                    break;
                for (int i = size - 1; i >= -1; i--)
                {
                    if (i < 0 ? start != prev.Position : buffer[i] != 10)
                        continue;
                    long line = start + i + 1;
                    if (complete == 0)
                    {
                        complete = line;
                        continue;
                    }
                    if (line >= complete || buffer[i + 1] != 123)
                        continue;
                    int take = (int)Math.Min(384, Math.Min(complete - line, read - i - 1));
                    var head = Encoding.UTF8.GetString(buffer, i + 1, take);
                    DateTime stamp;
                    var state = Lifecycle(head, out stamp);
                    if (state == null)
                        continue;
                    prev.State = state;
                    prev.Ended = stamp;
                    found = true;
                    break;
                }
                pos = start;
            }
            if (complete > 0)
                prev.Position = complete;
            prev.Modified = info.LastWriteTimeUtc;
            tails[file] = prev;
            return prev;
        }
    }

    internal Item Current()
    {
        var home = Environment.GetEnvironmentVariable("CODEX_HOME");
        if (string.IsNullOrWhiteSpace(home))
            home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
        var sessionRoot = Path.GetFullPath(Path.Combine(home, "sessions")) + Path.DirectorySeparatorChar;
        if (sessionRoot.StartsWith(@"\\", StringComparison.Ordinal))
            return null;
        var db = Path.Combine(home, "state_5.sqlite");
        if (!File.Exists(db))
            return null;
        var now = DateTime.UtcNow;
        var list = new List<Item>();
        if (tails.Count > 40)
            tails.Clear();
        foreach (var row in Index.Top(db))
        {
            try
            {
                string path = row.Item1;
                if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
                    path = path.Substring(4);
                if (!Path.IsPathRooted(path) || path.StartsWith(@"\\", StringComparison.Ordinal))
                    continue;
                path = Path.GetFullPath(path);
                if (!path.StartsWith(sessionRoot, StringComparison.OrdinalIgnoreCase)
                   || !path.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase)
                   || !Path.GetFileName(path).StartsWith("rollout-", StringComparison.OrdinalIgnoreCase))
                    continue;
                var tail = ReadState(path);
                if (tail == null || tail.State == null)
                    continue;
                string title = spaces.Replace(row.Item2 ?? "", " ").Trim();
                var item = new Item { Title = title.Length == 0 ? "Codex 任务" : title, State = tail.State, Changed = tail.Modified };
                if (item.Active && now - tail.Modified > TimeSpan.FromMinutes(12))
                    continue;
                if (!item.Active && now - tail.Ended > TimeSpan.FromSeconds(45))
                    continue;
                list.Add(item);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
        }
        return list.OrderByDescending(i => i.Active).ThenByDescending(i => i.Changed).FirstOrDefault();
    }

    private static class Index
    {
        const string Dll = "winsqlite3.dll";
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_open_v2(byte[] file, out IntPtr p, int flags, IntPtr vfs);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_close(IntPtr db);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int count, out IntPtr stmt, IntPtr tail);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr sqlite3_column_text16(IntPtr stmt, int col);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_finalize(IntPtr stmt);
        public static List<Tuple<string, string>> Top(string file)
        {
            var results = new List<Tuple<string, string>>();
            const string sql = "SELECT rollout_path,substr(name,1,128) FROM threads WHERE archived=0 " +
                "AND source IN ('vscode','cli','exec','appServer') AND rollout_path IS NOT NULL " +
                "ORDER BY updated_at DESC LIMIT 8";
            IntPtr db = IntPtr.Zero, stmt = IntPtr.Zero;
            try
            {
                const int ReadOnly = 1;
                if (sqlite3_open_v2(Encoding.UTF8.GetBytes(file + "\0"), out db, ReadOnly, IntPtr.Zero) != 0)
                    return results;
                if (sqlite3_prepare_v2(db, Encoding.UTF8.GetBytes(sql + "\0"), -1, out stmt, IntPtr.Zero) != 0)
                    return results;
                while (sqlite3_step(stmt) == 100)
                    results.Add(Tuple.Create(Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 0)) ?? "",
                        Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 1))));
            }
            finally
            {
                if (stmt != IntPtr.Zero)
                    sqlite3_finalize(stmt);
                if (db != IntPtr.Zero)
                    sqlite3_close(db);
            }
            return results;
        }
    }

    internal static void Verify()
    {
        DateTime t;
        string prefix = "{\"timestamp\":\"2027-01-01T01:02:03Z\",\"ordinal\":53,\"type\":\"event_msg\",\"payload\":{\"type\":\"";
        if (Lifecycle(prefix + "task_started\"", out t) != "进行中" ||
           Lifecycle(prefix + "task_complete\"", out t) != "已完成" ||
           Lifecycle(prefix + "turn_aborted\"", out t) != "已中断" ||
           Lifecycle(prefix + "agent_message\"", out t) != null)
            throw new Exception("Lifecycle test failed");
    }
}
