using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;

// A single per-user login entry watches whichever desktop editions the user enabled.
// Only the two known pet binaries are eligible targets, never arbitrary commands.
internal static class FollowLink
{
    internal const string WatchMutex = @"Local\ShuanglingFollow";
    private const string Config = @"Software\Shuangling\Follow";
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string LoginName = "ShuanglingFollow";

    internal static string Host(bool harness) => harness ? "DeepSeek Harness" : "ChatGPT";
    internal static string CloseEvent(bool harness) => @"Local\ShuanglingHostClosed-" + Host(harness);
    internal static string FileName(bool harness) => harness ? "Shuangling-Harness.exe" : "Shuangling-Life.exe";

    internal static string Target(bool harness)
    {
        using (var settings = Registry.CurrentUser.OpenSubKey(Config))
            return settings?.GetValue(Host(harness)) as string;
    }

    internal static bool Valid(string path, bool harness)
    {
        if (string.IsNullOrEmpty(path) || path.StartsWith(@"\\", StringComparison.Ordinal) ||
            !Path.IsPathRooted(path) || !File.Exists(path))
            return false;
        var info = FileVersionInfo.GetVersionInfo(path);
        return info.OriginalFilename == FileName(harness) &&
            info.ProductName == (harness ? "霜翎 · Harness" : "霜翎 · 桌面伙伴") &&
            (info.FileMajorPart > 3 || (info.FileMajorPart == 3 && info.FileMinorPart >= 3));
    }

    private static string InstallWatcher()
    {
        var self = Assembly.GetExecutingAssembly();
        byte[] contents;
        using (var stream = self.GetManifestResourceStream("follow.exe"))
        {
            if (stream == null)
                contents = File.ReadAllBytes(self.Location);
            else
                using (var reader = new BinaryReader(stream))
                    contents = reader.ReadBytes((int)stream.Length);
        }
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Shuangling", "Follow", self.GetName().Version.ToString());
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "Shuangling-Follow.exe");
        if (!File.Exists(path))
        {
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, contents);
                File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        if (!System.Linq.Enumerable.SequenceEqual(contents, File.ReadAllBytes(path)))
            throw new IOException("The installed watcher has different contents.");
        return path;
    }

    internal static void Set(string chat, string harness)
    {
        if ((chat != null && !Valid(chat, false)) || (harness != null && !Valid(harness, true)))
            throw new InvalidDataException("Check companion paths or versions.");
        string helper = chat == null && harness == null ? null : InstallWatcher();
        using (var settings = Registry.CurrentUser.CreateSubKey(Config))
        using (var run = Registry.CurrentUser.CreateSubKey(Run))
        {
            Write(settings, Host(false), chat);
            Write(settings, Host(true), harness);
            Write(run, LoginName, helper == null ? null : "\"" + helper + "\" --watch");
        }
        if (helper != null)
        {
            using (var p = Process.Start(new ProcessStartInfo(helper, "--watch") {
                WorkingDirectory = Path.GetDirectoryName(helper), UseShellExecute = false,
                CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden
            })) { }
        }
    }

    private static void Write(RegistryKey key, string name, string value)
    {
        if (value == null) key.DeleteValue(name, false);
        else key.SetValue(name, value, RegistryValueKind.String);
    }
}
