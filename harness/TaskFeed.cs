using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using ZstdSharp;

// A compressed session contains consecutive independent Zstandard frames. Keep an
// offset only at a clean frame boundary. A partial append is retried on the next poll.
internal sealed partial class TaskFeed
{
    private sealed class Cursor
    {
        internal long Position;
        internal DateTime Written, Changed, Since;
        internal bool Header, Child, ExtraEvents, UnknownTurn;
        internal int Version;
        internal int Step;
        internal string Title, State, Stage;
        internal Cursor Copy() { return (Cursor)MemberwiseClone(); }
    }

    private readonly Dictionary<string, Cursor> tails = new Dictionary<string, Cursor>(StringComparer.OrdinalIgnoreCase);
    private static readonly Regex Generation = new Regex(
        @"^session\.v(?<number>[1-9][0-9]{0,8})\.(?<format>jsonl(?:\.[a-z0-9]+)?|[a-z0-9]+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly HashSet<string> retry = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal int Readable { get; private set; }
    internal int WithTurns { get; private set; }
    internal int Incompatible { get; private set; }

    private static int Version(FileInfo file)
    {
        var m = Generation.Match(file.Name);
        if (!m.Success)
            return 0;
        switch (file.Extension)
        {
            case ".bak":
            case ".tmp":
            case ".old":
            case ".partial": return 0;
        }
        return int.Parse(m.Groups["number"].Value);
    }

    // Migrations can leave older copies in place. Do not resurrect an old
    // active turn if the newer file has an unknown layout or is still partial.
    private static FileInfo Newest(DirectoryInfo folder)
    {
        return folder.EnumerateFiles("session.v*").Where(HarnessRuntime.Local)
            .Where(f => Version(f) > 0).OrderByDescending(Version)
            .ThenByDescending(f => f.LastWriteTimeUtc)
            .ThenByDescending(f => f.Name.EndsWith(".zstd", StringComparison.Ordinal))
            .FirstOrDefault();
    }

    private static void Decode(Stream stream, Cursor next)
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
                Apply(next, line, used, truncated);
                used = 0;
                truncated = false;
                i = newline + 1;
            }
        }
        if (used != 0)
            throw new EndOfStreamException();
    }

    private Cursor Read(FileInfo file)
    {
        var path = file.FullName;
        tails.TryGetValue(path, out var prev);
        bool retrying = retry.Contains(path);
        if (prev != null && !retrying && prev.Position == file.Length && prev.Written == file.LastWriteTimeUtc)
            return prev;
        try
        {
            bool zstd = file.Name.EndsWith(".jsonl.zstd", StringComparison.Ordinal);
            if (!zstd && !file.Name.EndsWith(".jsonl", StringComparison.Ordinal))
                return null;
            using (var input = file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long end = input.Length;
                bool append = !retrying && prev != null && prev.Position < end;
                var next = append ? prev.Copy() : new Cursor { Version = Version(file) };
                if (end - next.Position > 64L * 1024 * 1024)
                    return null;
                input.Position = next.Position;
                if (zstd)
                {
                    using (var stream = new DecompressionStream(input, checkEndOfStream: true))
                        Decode(stream, next);
                }
                else
                    Decode(input, next);
                if (end != input.Length)
                    return prev;
                if (!next.Header)
                    return null;
                next.Position = end;
                next.Written = file.LastWriteTimeUtc;
                retry.Remove(path);
                return tails[path] = next;
            }
        }
        catch (Exception)
        {
            // Permit one partial append. Retry from a clean header when the
            // writer replaces a file or a second poll still cannot decode it.
            return retry.Add(path) && prev != null && prev.Position < file.Length ? prev : null;
        }
    }

    private static HashSet<string> Archived(string root)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dir = new DirectoryInfo(Path.Combine(root, "storages"));
        if (!HarnessRuntime.Local(dir))
            return result;
        string path = Path.Combine(dir.FullName, "workspace.json");
        if (!File.Exists(path))
            return result;
        var index = HarnessRuntime.Json(path);
        if (index == null || !index.TryGetValue("global", out object settings) ||
            !(settings is Dictionary<string, object> global) || !global.TryGetValue("archivedSessionIds", out object ids)
            || !(ids is System.Collections.IList list))
            throw new InvalidDataException("Unknown archive index.");
        foreach (var id in list)
        {
            if (!(id is string))
                throw new InvalidDataException("Unknown archive identifier.");
            result.Add((string)id);
        }
        return result;
    }

    internal Item[] Current()
    {
        string home = HarnessRuntime.Home();
        var sessions = new DirectoryInfo(Path.Combine(home, "sessions"));
        Readable = WithTurns = Incompatible = 0;
        Notice = null;
        if (!HarnessRuntime.Local(sessions))
            return null;
        HashSet<string> archived;
        try { archived = Archived(home); }
        catch (Exception)
        {
            Notice = "暂时读不到 Harness 归档列表。已暂停显示标题，稍后自动重试。";
            return null;
        }
        var files = new List<FileInfo>();
        foreach (var workspace in sessions.EnumerateDirectories().Where(HarnessRuntime.Local))
        {
            foreach (var folder in workspace.EnumerateDirectories().Where(HarnessRuntime.Local))
            {
                if (archived.Contains(folder.Name))
                    continue;
                var file = Newest(folder);
                if (file != null)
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
            if (c == null || c.UnknownTurn || (!c.Child && c.Version > 4 && c.ExtraEvents && c.State == null))
            {
                Incompatible++;
                continue;
            }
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
        retry.IntersectWith(keep);
        if (Incompatible > 0)
            Notice = Incompatible + " 个会话暂时无法读取。记录可能尚未写完，或 Harness 格式已改变。霜翎会自动重试。";
        if (files.Count != 0 && Readable == 0)
            return null;
        return results.OrderByDescending(i => i.Active).ThenByDescending(i => i.Since)
                      .ThenByDescending(i => i.Changed).Take(8).ToArray();
    }

    internal static void Verify()
    {
        HarnessTests.Run();
    }
}
