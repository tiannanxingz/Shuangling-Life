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
        public DateTime Since;
        public string Stage;
        public string Elapsed(DateTime now)
        {
            if (!Active || Since == DateTime.MinValue || Since > now)
                return "";
            var d = now - Since;
            return d.TotalHours < 1 ? d.ToString(@"mm\:ss") : (int)d.TotalHours + d.ToString(@"\:mm\:ss");
        }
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
        public DateTime FileTime;
        public DateTime Latest;
        public DateTime Started;
        public string Stage;
        public string State;
        public DateTime StateTime;
    }

    private readonly Dictionary<string, Cursor> tails =
        new Dictionary<string, Cursor>(StringComparer.OrdinalIgnoreCase);
    // Only match top-level record headers. Never interpret a quoted event inside
    // a tool result, user message or other payload as a lifecycle update.
    private static readonly Regex eventHeader = new Regex(
        @"^\{""timestamp"":""(?<when>[^""]+)"",(?:""ordinal"":\d+,)?""type"":""(?<kind>event_msg|response_item)"",""payload"":\{""type"":""(?<event>[a-z_]+)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex spaces = new Regex(@"[\p{C}\s]+");

    private static string Lifecycle(string header, out DateTime when, out string stage, out bool started)
    {
        started = false;
        when = DateTime.MinValue;
        stage = null;
        var match = eventHeader.Match(header);
        if (!match.Success || !DateTime.TryParse(match.Groups["when"].Value,
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out when))
            return null;
        if (match.Groups["kind"].Value == "response_item")
        {
            switch (match.Groups["event"].Value)
            {
                case "function_call":
                case "custom_tool_call":
                case "web_search_call":
                    stage = "调用工具";
                    break;
                case "function_call_output":
                case "custom_tool_call_output":
                    stage = "处理结果";
                    break;
                case "message":
                    stage = "处理消息";
                    break;
            }
            return null;
        }
        switch (match.Groups["event"].Value)
        {
            case "task_started":
            case "turn_started":
                started = true;
                stage = "开始任务";
                return "进行中";
            case "user_input_response":
                stage = "继续处理";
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
        if (!info.Exists)
            return null;
        Cursor prev;
        if (!tails.TryGetValue(file, out prev) || prev.Position > info.Length)
            prev = new Cursor();
        if (prev.Position == info.Length && prev.FileTime == info.LastWriteTimeUtc)
            return prev;
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.RandomAccess))
        {
            // A live Windows writer can keep LastWriteTime unchanged for hours.
            // Use length for append detection and event timestamps for freshness.
            long end = stream.Length, limit = Math.Max(prev.Position, end - 64 * 1024 * 1024);
            long pos = end, complete = 0;
            byte[] buffer = new byte[65536 + 384];
            bool found = false, sawState = false, sawStage = false, sawTime = false;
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
                    string stage;
                    bool started;
                    var state = Lifecycle(head, out stamp, out stage, out started);
                    if (stamp == DateTime.MinValue)
                        continue;
                    if (!sawTime)
                    {
                        prev.Latest = stamp;
                        sawTime = true;
                    }
                    if (!sawStage && stage != null)
                    {
                        prev.Stage = stage;
                        sawStage = true;
                    }
                    if (state == null)
                        continue;
                    if (!sawState)
                    {
                        prev.State = state;
                        prev.StateTime = stamp;
                        sawState = true;
                    }
                    if (started)
                    {
                        prev.Started = stamp;
                        found = true;
                    }
                    else if (state != "等待回应" && state != "进行中")
                    {
                        prev.Started = DateTime.MinValue;
                        found = true;
                    }
                    if (found)
                        break;
                }
                pos = start;
            }
            if (complete > 0)
                prev.Position = complete;
            prev.FileTime = info.LastWriteTimeUtc;
            tails[file] = prev;
            return prev;
        }
    }

    // Null means unreadable. An empty array means connected, with no current tasks.
    internal Item[] Current()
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
        var rows = Index.Top(db);
        if (rows == null)
            return null;
        bool anyReadable = rows.Count == 0;
        foreach (var row in rows)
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
                if (tail == null)
                    continue;
                anyReadable = true;
                if (tail.State == null)
                    continue;
                string title = spaces.Replace(row.Item2 ?? "", " ").Trim();
                var item = new Item
                {
                    Title = title.Length == 0 ? "Codex 任务" : title, State = tail.State,
                    Changed = tail.Latest, Since = tail.Started, Stage = tail.Stage
                };
                if (item.Active && now - tail.Latest > TimeSpan.FromMinutes(12))
                    continue;
                if (!item.Active && now - tail.StateTime > TimeSpan.FromSeconds(45))
                    continue;
                list.Add(item);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
        }
        if (!anyReadable)
            return null;
        // A stable order keeps active titles from jumping on every write.
        return list.OrderByDescending(i => i.Active).ThenByDescending(i => i.Since)
                   .ThenByDescending(i => i.Changed).ToArray();
    }

    private static class Index
    {
        const string Dll = "winsqlite3.dll";
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_open_v2(byte[] file, out IntPtr p, int flags, IntPtr vfs);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_close(IntPtr db);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_busy_timeout(IntPtr db, int ms);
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
                    return null;
                sqlite3_busy_timeout(db, 350);
                if (sqlite3_prepare_v2(db, Encoding.UTF8.GetBytes(sql + "\0"), -1, out stmt, IntPtr.Zero) != 0)
                    return null;
                int rc;
                while ((rc = sqlite3_step(stmt)) == 100)
                    results.Add(Tuple.Create(Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 0)) ?? "",
                        Marshal.PtrToStringUni(sqlite3_column_text16(stmt, 1))));
                if (rc != 101)
                    return null;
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
        if (Lifecycle(prefix + "task_started\"", out t, out _, out bool started) != "进行中" || !started ||
           Lifecycle(prefix + "task_complete\"", out t, out _, out _) != "已完成" ||
           Lifecycle(prefix + "turn_aborted\"", out t, out _, out _) != "已中断" ||
           Lifecycle(prefix + "agent_message\"", out t, out _, out _) != null)
            throw new Exception("Lifecycle test failed");
    }
}
