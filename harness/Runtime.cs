using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal static class HarnessRuntime
{
    internal static void Initialize()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
        {
            string name = new AssemblyName(args.Name).Name;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("lib." + name + ".dll"))
            {
                if (stream == null)
                    return null;
                using (var reader = new BinaryReader(stream))
                    return Assembly.Load(reader.ReadBytes((int)stream.Length));
            }
        };
    }

    internal static string Home()
    {
        var path = Environment.GetEnvironmentVariable("DSH_HOME");
        if (string.IsNullOrWhiteSpace(path))
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dsh");
        if (!Path.IsPathRooted(path) || path.StartsWith(@"\\", StringComparison.Ordinal))
            throw new IOException("Expected a local Harness home.");
        return Path.GetFullPath(path);
    }

    internal static bool Local(FileSystemInfo file)
    {
        return file.Exists && (file.Attributes & FileAttributes.ReparsePoint) == 0;
    }

    internal static Dictionary<string, object> Json(string path)
    {
        var file = new FileInfo(path);
        if (!Local(file) || file.Length > 4 * 1024 * 1024)
            return null;
        using (var f = file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(f))
            return new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(r.ReadToEnd());
    }

    // Never record titles, balances, account IDs or local paths in the test report.
    internal static int Check()
    {
        Directory.CreateDirectory("qa");
        var feed = new TaskFeed();
        var items = feed.Current();
        var balance = Usage.Snapshot();
        File.WriteAllText("qa/harness-check.txt",
            "sessions=" + feed.Readable + " main-with-turns=" + feed.WithTurns + " active-or-recent=" + (items == null ? -1 : items.Length) +
            " unreadable=" + feed.Incompatible + " cached-balance=" + (balance == null ? "unavailable" : balance.Today ? "today" : "older"));
        return feed.Incompatible > 0 ? 2 : items == null ? 1 : 0;
    }
}
