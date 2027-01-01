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
        }
        finally
        {
            Environment.SetEnvironmentVariable("DSH_HOME", before);
            if (Directory.Exists(home))
                Directory.Delete(home, true);
        }
    }
}
