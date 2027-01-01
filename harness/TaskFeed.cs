using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using ZstdSharp;

// Harness desktop v4 stores consecutive independent Zstandard frames. Keep an
// offset only at a clean frame boundary. A partial append is retried on the next poll.
internal sealed partial class TaskFeed
{
    private sealed class Cursor
    {
        internal long Position;
        internal DateTime Written, Changed, Since;
        internal bool Header, Child;
        internal int Step;
        internal string Title, State, Stage;
        internal Cursor Copy() { return (Cursor)MemberwiseClone(); }
    }

    private readonly Dictionary<string, Cursor> tails = new Dictionary<string, Cursor>(StringComparer.OrdinalIgnoreCase);
    private static readonly Regex Header = new Regex(@"^\{""type"":""(?<type>[a-zA-Z0-9_/-]+)"",""seq"":\d+,""time"":(?<time>\d{13}),""data"":", RegexOptions.Compiled);
    private static readonly Regex Step = new Regex(@"""step"":(\d+)");
    private static readonly Regex Reason = new Regex(@"""reason"":\{""kind"":""([a-z_-]+)""");
    private static readonly Regex Depth = new Regex(@"""delegationDepth"":([0-9]+)");
    private static readonly Regex Spaces = new Regex(@"[\p{C}\s]+");
    internal int Readable { get; private set; }
    internal int WithTurns { get; private set; }

    private static void Apply(Cursor c, string prefix, bool complete)
    {
        if (prefix.StartsWith("{\"type\":\"session\",\"version\":4,", StringComparison.Ordinal))
        {
            c.Header = true;
            var depth = Depth.Match(prefix);
            c.Child = depth.Success && depth.Groups[1].Value != "0";
            return;
        }
        if (!c.Header || c.Child)
            return;
        var entry = Header.Match(prefix);
        if (!entry.Success)
            return;
        string kind = entry.Groups["type"].Value;
        DateTime stamp = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(entry.Groups["time"].Value)).UtcDateTime;
        if (kind == "session/title")
        {
            if (!complete)
                return;
            var row = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(prefix);
            var payload = row["data"] as Dictionary<string, object>;
            if (payload != null && payload.TryGetValue("title", out object value) && value is string)
            {
                var label = Spaces.Replace((string)value, " ").Trim();
                c.Title = label.Substring(0, Math.Min(label.Length, 128));
            }
            return;
        }
        if (kind == "turn/start")
        {
            c.Since = c.Changed = stamp;
            c.Step = 0;
            c.State = "进行中";
            c.Stage = "开始任务";
            return;
        }
        if (c.State != "进行中" && c.State != "等待回应")
            return;
        c.Changed = stamp;
        switch (kind)
        {
            case "step/start":
                if (int.TryParse(Step.Match(prefix).Groups[1].Value, out int step))
                    c.Step = step;
                c.Stage = "处理请求";
                break;
            case "request/header": c.Stage = "请求模型"; break;
            case "assistant/message": c.Stage = "生成回复"; break;
            case "tool/call": c.Stage = "调用工具"; break;
            case "tool/result": c.Stage = "处理结果"; break;
            case "approval/asked": c.State = "等待回应"; c.Stage = "等待批准"; break;
            case "approval/decided": c.State = "进行中"; c.Stage = "继续处理"; break;
            case "turn/end":
                c.Stage = null;
                c.Since = DateTime.MinValue;
                switch (Reason.Match(prefix).Groups[1].Value)
                {
                    case "completed": c.State = "已完成"; break;
                    case "error": c.State = "失败"; break;
                    case "aborted":
                    case "interrupted": c.State = "已中断"; break;
                    default: c.State = "已结束"; break;
                }
                break;
        }
    }

    private static void Decode(Stream input, Cursor next)
    {
        // Retain only the short header for message/tool rows. No conversations
        // or tool payloads are deserialized. Only title records need a JSON parser.
        using (var stream = new DecompressionStream(input, checkEndOfStream: true))
        {
            var buffer = new byte[32768];
            var line = new byte[8192];
            int used = 0, n;
            bool truncated = false;
            long total = 0;
            while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += n;
                if (total > 256L * 1024 * 1024)
                    throw new InvalidDataException();
                for (int i = 0; i < n;)
                {
                    int newline = Array.IndexOf(buffer, (byte)10, i, n - i);
                    int size = (newline < 0 ? n : newline) - i;
                    int copy = Math.Min(size, line.Length - used);
                    if (copy > 0)
                        Buffer.BlockCopy(buffer, i, line, used, copy);
                    used += copy;
                    truncated |= copy != size;
                    if (newline < 0)
                        break;
                    int take = Math.Min(used, 256);
                    string header = Encoding.UTF8.GetString(line, 0, take);
                    if (used > take && (header.StartsWith("{\"type\":\"session/title\",", StringComparison.Ordinal)
                         || header.StartsWith("{\"type\":\"session\",", StringComparison.Ordinal)))
                        header = Encoding.UTF8.GetString(line, 0, used);
                    Apply(next, header, !truncated);
                    used = 0;
                    truncated = false;
                    i = newline + 1;
                }
            }
            if (used != 0)
                throw new EndOfStreamException();
        }
    }

    private Cursor Read(FileInfo file)
    {
        tails.TryGetValue(file.FullName, out Cursor prev);
        if (prev != null && prev.Position == file.Length && prev.Written == file.LastWriteTimeUtc)
            return prev;
        try
        {
            using (var input = file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var next = prev != null && prev.Position < input.Length ? prev.Copy() : new Cursor();
                var end = input.Length;
                if (end - next.Position > 64L * 1024 * 1024)
                    return null;
                input.Position = next.Position;
                Decode(input, next);
                if (end != input.Length || !next.Header)
                    return prev;
                next.Position = end;
                next.Written = file.LastWriteTimeUtc;
                return tails[file.FullName] = next;
            }
        }
        catch (Exception)
        {
            // A frame can be in flight while the writer still holds the file.
            return prev;
        }
    }

    private static HashSet<string> Archived(string root)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dir = new DirectoryInfo(Path.Combine(root, "storages"));
        if (!HarnessRuntime.Local(dir))
            return result;
        var index = HarnessRuntime.Json(Path.Combine(dir.FullName, "workspace.json"));
        if (index != null && index.TryGetValue("global", out object settings) &&
            settings is Dictionary<string, object> global && global.TryGetValue("archivedSessionIds", out object ids)
            && ids is System.Collections.IEnumerable list)
            foreach (var id in list)
                if (id is string)
                    result.Add((string)id);
        return result;
    }

    internal Item[] Current()
    {
        string home = HarnessRuntime.Home();
        var sessions = new DirectoryInfo(Path.Combine(home, "sessions"));
        Readable = WithTurns = 0;
        if (!HarnessRuntime.Local(sessions))
            return null;
        var archived = Archived(home);
        var files = new List<FileInfo>();
        foreach (var workspace in sessions.EnumerateDirectories().Where(HarnessRuntime.Local))
        {
            foreach (var folder in workspace.EnumerateDirectories().Where(HarnessRuntime.Local))
            {
                if (archived.Contains(folder.Name))
                    continue;
                var file = new FileInfo(Path.Combine(folder.FullName, "session.v4.jsonl.zstd"));
                if (HarnessRuntime.Local(file))
                    files.Add(file);
            }
        }
        var now = DateTime.UtcNow;
        var results = new List<Item>();
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Length changes get priority even when Windows caches LastWriteTime.
        foreach (var file in files.OrderByDescending(f => tails.TryGetValue(f.FullName, out Cursor c) && f.Length != c.Position)
                                   .ThenByDescending(f => f.LastWriteTimeUtc).Take(32))
        {
            keep.Add(file.FullName);
            var c = Read(file);
            if (c == null)
                continue;
            Readable++;
            if (c.Child || c.State == null)
                continue;
            WithTurns++;
            var item = new Item { Title = string.IsNullOrWhiteSpace(c.Title) ? "新任务" : c.Title,
                State = c.State, Changed = c.Changed, Since = c.Since, Stage = c.Stage, Step = c.Step };
            if (now - item.Changed <= (item.Active ? TimeSpan.FromMinutes(12) : TimeSpan.FromSeconds(45)))
                results.Add(item);
        }
        foreach (var key in tails.Keys.Where(k => !keep.Contains(k)).ToArray())
            tails.Remove(key);
        if (files.Count != 0 && Readable == 0)
            return null;
        return results.OrderByDescending(i => i.Active).ThenByDescending(i => i.Since)
                      .ThenByDescending(i => i.Changed).Take(8).ToArray();
    }

    internal static void Verify()
    {
        HarnessTests.Run();
        var c = new Cursor { Header = true };
        Apply(c, "{\"type\":\"turn/start\",\"seq\":1,\"time\":1700000000000,\"data\":{\"turn\":1}}", true);
        if (c.State != "进行中")
            throw new Exception("Harness start");
        Apply(c, "{\"type\":\"turn/end\",\"seq\":2,\"time\":1700000005000,\"data\":{\"turn\":1,\"reason\":{\"kind\":\"completed\"}}}", true);
        if (c.State != "已完成")
            throw new Exception("Harness end");
    }
}
