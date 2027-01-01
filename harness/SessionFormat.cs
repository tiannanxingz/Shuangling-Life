using System;
using System.IO;
using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

// Read named fields, not their positions. The format number belongs to the
// persisted session and is independent of the Harness desktop release number.
internal sealed partial class TaskFeed
{
    [DataContract]
    private sealed class Metadata
    {
        [DataMember(Name = "type")] public string Type { get; set; }
        [DataMember(Name = "version")] public int Version { get; set; }
        [DataMember(Name = "delegationDepth")] public int? Depth { get; set; }
        [DataMember(Name = "time")] public string Time { get; set; }
        [DataMember(Name = "timestamp")] public string Timestamp { get; set; }
    }

    [DataContract]
    private sealed class Detail
    {
        [DataMember(Name = "data")] public Fields Data { get; set; }
    }

    [DataContract]
    private sealed class Fields
    {
        [DataMember(Name = "step")] public int Step { get; set; }
        [DataMember(Name = "title")] public string Title { get; set; }
        [DataMember(Name = "reason")] public Outcome Reason { get; set; }
    }

    [DataContract]
    private sealed class Outcome
    {
        [DataMember(Name = "kind")] public string Kind { get; set; }
    }

    private static readonly Regex LeadingType = new Regex(@"^\s*\{\s*""type""\s*:\s*""([a-zA-Z0-9_/-]+)""", RegexOptions.Compiled);
    private static readonly Regex Spaces = new Regex(@"[\p{C}\s]+");

    private static T Project<T>(byte[] line, int size)
    {
        using (var input = new MemoryStream(line, 0, size, false))
            return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(input);
    }

    private static DateTime Timestamp(string text)
    {
        if (text != null && long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long value))
        {
            if (text.Length == 13)
                return DateTimeOffset.FromUnixTimeMilliseconds(value).UtcDateTime;
            if (text.Length == 10)
                return DateTimeOffset.FromUnixTimeSeconds(value).UtcDateTime;
        }
        if (text != null && text.Length >= 20 && text[10] == 'T' &&
            DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date))
            return date.UtcDateTime;
        throw new InvalidDataException("Missing or unsupported event timestamp.");
    }

    private static bool Tracked(string type)
    {
        switch (type)
        {
            case "session":
            case "turn/start":
            case "turn/end":
            case "session/title":
            case "step/start":
            case "approval/asked":
            case "approval/decided":
            case "tool/call":
            case "tool/result":
            case "request/header":
            case "assistant/message":
                return true;
            default:
                return false;
        }
    }

    private static void Extra(Cursor c, string type)
    {
        c.ExtraEvents = true;
        if (type.StartsWith("turn/", StringComparison.Ordinal) && c.Version > 4)
            c.UnknownTurn = true;
    }

    private static void Apply(Cursor c, byte[] line, int size, bool truncated)
    {
        if (size == 0 || c.Child)
            return;
        int skip = size >= 3 && line[0] == 239 && line[1] == 187 && line[2] == 191 ? 3 : 0;
        if (skip != 0)
        {
            size -= skip;
            Buffer.BlockCopy(line, skip, line, 0, size);
        }
        string first = Encoding.UTF8.GetString(line, 0, Math.Min(size, 160));
        if (!truncated && size <= 160 && string.IsNullOrWhiteSpace(first))
            return;
        string leading = LeadingType.Match(first).Groups[1].Value;
        if (c.Header && leading != "" && !Tracked(leading))
        {
            Extra(c, leading);
            return;
        }

        // Oversized message and tool bodies are deliberately skipped. Never
        // scan arbitrary nested payload text looking for a lifecycle event.
        if (truncated)
        {
            if (!c.Header || leading == "turn/start" || leading == "turn/end" || leading == "")
                throw new InvalidDataException("Unrecognized long session record.");
            return;
        }
        var row = Project<Metadata>(line, size);
        if (row == null || string.IsNullOrEmpty(row.Type))
            throw new InvalidDataException("Missing event type.");
        if (!c.Header)
        {
            if (row.Type != "session" || row.Version != c.Version || row.Depth == null || row.Depth < 0)
                throw new InvalidDataException("Session header does not match the selected generation.");
            c.Header = true;
            c.Child = row.Depth > 0;
            return;
        }
        if (row.Type == "session")
            throw new InvalidDataException("Unexpected duplicate header.");
        if (!Tracked(row.Type))
        {
            Extra(c, row.Type);
            return;
        }
        if (row.Type == "session/title")
        {
            string title = Project<Detail>(line, size)?.Data?.Title;
            if (!string.IsNullOrWhiteSpace(title))
            {
                var label = Spaces.Replace(title, " ").Trim();
                c.Title = label.Substring(0, Math.Min(label.Length, 128));
            }
            return;
        }
        if (row.Type == "turn/start")
        {
            c.UnknownTurn = false;
            c.Since = c.Changed = Timestamp(row.Time ?? row.Timestamp);
            c.Step = 0;
            c.State = "进行中";
            c.Stage = "开始任务";
            return;
        }
        if (c.State != "进行中" && c.State != "等待回应")
        {
            if (c.State == null)
                c.ExtraEvents = true;
            return;
        }

        c.Changed = Timestamp(row.Time ?? row.Timestamp);
        switch (row.Type)
        {
            case "step/start":
                c.Step = Math.Max(0, Project<Detail>(line, size)?.Data?.Step ?? 0);
                c.Stage = "处理请求";
                break;
            case "request/header": c.Stage = "请求模型"; break;
            case "assistant/message": c.Stage = "生成回复"; break;
            case "tool/call": c.Stage = "调用工具"; break;
            case "tool/result": c.Stage = "处理结果"; break;
            case "approval/asked": c.State = "等待回应"; c.Stage = "等待批准"; break;
            case "approval/decided": c.State = "进行中"; c.Stage = "继续处理"; break;
            case "turn/end":
                c.UnknownTurn = false;
                c.Stage = null;
                c.Since = DateTime.MinValue;
                switch (Project<Detail>(line, size)?.Data?.Reason?.Kind)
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
}
