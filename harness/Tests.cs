using System;
using System.IO;
using System.Text;
using System.Linq;
using ZstdSharp;

internal static class HarnessTests
{
    private static byte[] Frame(string text)
    {
        using (var bytes = new MemoryStream())
        {
            using (var z = new CompressionStream(bytes))
            {
                var plain = Encoding.UTF8.GetBytes(text + "\n");
                z.Write(plain, 0, plain.Length);
            }
            return bytes.ToArray();
        }
    }

    private static void Append(string file, byte[] data)
    {
        using (var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.Read))
            stream.Write(data, 0, data.Length);
    }

    private static void Expect(bool ok, string message)
    {
        if (!ok)
            throw new InvalidDataException(message);
    }

    internal static void Run()
    {
        string home = Path.Combine(Path.GetTempPath(), "shuangling-" + Guid.NewGuid().ToString("N"));
        var before = Environment.GetEnvironmentVariable("DSH_HOME");
        string Folder(string id) => Directory.CreateDirectory(Path.Combine(home, "sessions", "example", id)).FullName;
        const string filename = "session.v4.jsonl.zstd";
        const string header = "{\"type\":\"session\",\"version\":4,\"delegationDepth\":0}";
        var at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 65000;
        int seq = 0;
        string Event(string type, string data = "{}") =>
            "{\"type\":\"" + type + "\",\"seq\":" + (++seq) + ",\"time\":" + at + ",\"data\":" + data + "}";
        try
        {
            Environment.SetEnvironmentVariable("DSH_HOME", home);
            var feed = new TaskFeed();
            Expect(feed.Current() == null, "missing sessions");
            var log = Path.Combine(Folder("main"), filename);
            Append(log, Frame(header + "\n" + Event("turn/start") + "\n" + Event("step/start", "{\"turn\":1,\"step\":1}")));
            Append(log, Frame(Event("session/title", "{\"title\":\"检查示例\"}") + "\n" +
                Event("user/message", "{\"text\":\"" + new string('x', 90000) + "\"}")));
            var first = feed.Current().Single();
            Expect(first.Step == 1 && first.Title == "检查示例" && first.Active, "multi-frame title and step");
            at += 62000;
            var part = Frame(Event("step/start", "{\"turn\":1,\"step\":4}"));
            Append(log, part.Take(part.Length / 2).ToArray());
            Expect(feed.Current().Single().Step == 1, "partial write");
            Append(log, part.Skip(part.Length / 2).ToArray());
            Append(log, Frame(Event("tool/call")));
            var next = feed.Current().Single();
            Expect(next.Since == first.Since && next.Step == 4 && next.Stage == "调用工具", "appended frame");
            Append(log, Frame(Event("approval/asked")));
            Expect(feed.Current().Single().State == "等待回应", "approval");
            Append(log, Frame(Event("approval/decided")));
            Expect(feed.Current().Single().State == "进行中", "resume");
            var child = Path.Combine(Folder("child"), filename);
            Append(child, Frame(header.Replace(":0}", ":1}") + "\n" + Event("turn/start")));
            var other = Path.Combine(Folder("other"), filename);
            Append(other, Frame(header + "\n" + Event("turn/start")));
            Expect(feed.Current().Length == 2, "parallel main sessions only");
            Directory.CreateDirectory(Path.Combine(home, "storages"));
            File.WriteAllText(Path.Combine(home, "storages", "workspace.json"), "{\"global\":{\"archivedSessionIds\":[\"other\"]}}");
            Expect(feed.Current().Length == 1, "archive filtering");
            foreach (var pair in new[] { "completed 已完成", "error 失败", "aborted 已中断", "interrupted 已中断" })
            {
                var parts = pair.Split(' ');
                Append(log, Frame(Event("turn/start") + "\n" + Event("turn/end", "{\"reason\":{\"kind\":\"" + parts[0] + "\"}}")));
                Expect(feed.Current().Single().State == parts[1], "turn outcome " + parts[0]);
            }
            at -= 60000;
            Append(log, Frame(Event("turn/start") + "\n" + Event("turn/end", "{\"reason\":{\"kind\":\"completed\"}}")));
            Expect(feed.Current().Length == 0, "expired completion");
            Expect(Usage.Snapshot() == null, "missing balance");
            var yesterday = DateTimeOffset.Now.AddDays(-1);
            var day = yesterday.ToString("yyyy-MM-dd");
            string data = "{\"date\":\"" + day + "\",\"lastBalance\":1.5,\"todayUsage\":1,\"accounting\":{" +
                "\"active\":\"sample\",\"books\":{\"sample\":{\"currency\":\"CNY\",\"days\":{\"" + day + "\":{\"lastAt\":" +
                yesterday.ToUnixTimeMilliseconds() + ",\"lastUnits\":150000000}}}}}}";
            File.WriteAllText(Path.Combine(home, ".dshw-usage.json"), data);
            Expect(Usage.Snapshot()?.Today == false && !Usage.Read().Contains("今日已用"), "dated balance");
            File.WriteAllText(Path.Combine(home, ".dshw-usage.json"), "{\"accounting\":{\"version\":999}}");
            Expect(Usage.Snapshot() == null, "unknown ledger must not display an amount");

            // v5+ are synthetic upgrade scenarios, not assumed future product schemas.
            at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 5000;
            Append(log, Frame(Event("turn/start")));
            Expect(feed.Current().Single().Step == 0, "legacy active turn");
            var later = Path.Combine(Folder("main"), "session.v5.jsonl");
            var v5 = "{ \"delegationDepth\": 0, \"version\": 5, \"extra\": true, \"type\": \"session\" }\r\n";
            var rows = v5 +
                "{\"data\":{}, \"timestamp\":\"" + DateTime.UtcNow.AddSeconds(-5).ToString("O") + "\",\"type\":\"turn/start\"}\n" +
                "{\"data\":{\"title\":\"升级验证\"},\"type\":\"session/title\"}\n" +
                "{\"data\":{\"nested\":{\"step\":99},\"step\":7},\"type\":\"step/start\",\"time\":" + (at / 1000) + "}\n" +
                "{\"data\":{\"type\":\"turn/end\"},\"type\":\"user/message\"}\n";
            File.WriteAllText(later, rows, new UTF8Encoding(true));
            File.SetLastWriteTimeUtc(later, DateTime.UtcNow.AddHours(-6));
            File.WriteAllText(Path.Combine(Folder("main"), "session.v99.jsonl.tmp"), "unfinished");
            var migrated = feed.Current().Single();
            Expect(migrated.Title == "升级验证" && migrated.Step == 7 && migrated.Active, "newer generation, BOM, reordered fields and timestamps");
            File.AppendAllText(later, Event("approval/asked") + "\n");
            Expect(feed.Current().Single().State == "等待回应", "plain append");
            File.AppendAllText(later, Event("turn/end", "{\"reason\":{\"extra\":1,\"kind\":\"completed\"}}") + "\n");
            Expect(feed.Current().Single().State == "已完成", "no duplicate old active turn");

            var newest = Path.Combine(Folder("main"), "session.v10.jsonl.zstd");
            File.WriteAllBytes(newest, Frame(header + "\n" + Event("turn/start")));
            Expect(feed.Current().Length == 0 && feed.Incompatible == 1 && feed.Notice != null, "mismatched version isolated");
            var v10 = header.Replace(":4,", ":10,");
            File.WriteAllBytes(newest, Frame(v10 + "\n" + Event("new-lifecycle/begin")));
            Expect(feed.Current().Length == 0 && feed.Incompatible == 1, "unknown lifecycle");
            Append(newest, Frame(Event("turn/start") + "\n" + Event("step/start", "{\"step\":12}")));
            Expect(feed.Current().Single().Step == 12 && feed.Notice == null, "corrected generation resumes without restart");
            Append(newest, Frame(Event("turn/new-outcome")));
            Expect(feed.Current().Length == 0 && feed.Notice != null, "unknown outcome cannot leave stale active turn");
            Append(newest, Frame(Event("turn/end", "{\"reason\":{\"kind\":\"aborted\"}}")));
            Expect(feed.Current().Single().State == "已中断" && feed.Notice == null, "recognized outcome restores display");
            File.WriteAllText(Path.Combine(Folder("different"), "session.v12.jsonl.gz"), "unsupported");
            Expect(feed.Current().Single().State == "已中断" && feed.Incompatible == 1, "unreadable file cannot hide readable tasks");
            var fresh = new TaskFeed();
            File.WriteAllBytes(Path.Combine(Folder("different"), "session.v13.jsonl.zstd"),
                Frame(header.Replace(":4,", ":13,") + "\n" + Event("turn/start") + "\n" + Event("approval/asked")));
            Expect(fresh.Current().Length == 2 && fresh.Notice == null, "cold start after migration");
            var index = Path.Combine(home, "storages", "workspace.json");
            File.WriteAllText(index, "{\"global\":{\"unknownArchiveList\":[]}}");
            Expect(fresh.Current() == null && fresh.Notice != null, "unknown archive schema hides titles");
            File.WriteAllText(index, "{\"global\":{\"archivedSessionIds\":[\"other\",\"different\"]}}");
            Expect(fresh.Current().Single().State == "已中断" && fresh.Notice == null, "recovery with new archive index");
        }
        finally
        {
            Environment.SetEnvironmentVariable("DSH_HOME", before);
            if (Directory.Exists(home))
                Directory.Delete(home, true);
        }
    }
}
