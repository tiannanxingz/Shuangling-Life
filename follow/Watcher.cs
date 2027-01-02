using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

[assembly: System.Reflection.AssemblyVersion("4.2.0.0")]
[assembly: System.Reflection.AssemblyTitle("霜翎 · 应用跟随")]
[assembly: System.Reflection.AssemblyProduct("霜翎 · 应用跟随")]

internal enum Transition { None, Open, Close }

internal sealed class FollowState
{
    private bool active;
    private int missing;

    // A manual pet exit is respected until the next window-open transition.
    // Brief visibility changes during a host reload should not restart the pet.
    internal Transition Next(bool enabled, bool? visible)
    {
        if (!enabled)
        {
            active = false;
            missing = 0;
            return Transition.None;
        }
        if (visible == null) return Transition.None;
        if (visible == true)
        {
            missing = 0;
            if (active) return Transition.None;
            active = true;
            return Transition.Open;
        }
        if (!active || ++missing < 3) return Transition.None;
        active = false;
        missing = 0;
        return Transition.Close;
    }
}

internal static class Watcher
{
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle, out Bounds bounds);
    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { internal int Left, Top, Right, Bottom; }
    private static readonly int Session = Process.GetCurrentProcess().SessionId;

    private static bool HasWindow(string name)
    {
        bool found = false;
        foreach (var process in Process.GetProcessesByName(name))
        using (process)
        {
            try
            {
                if (found || process.SessionId != Session) continue;
                var window = process.MainWindowHandle;
                if (window == IntPtr.Zero || !IsWindowVisible(window)) continue;
                if (name == "Codex" && process.MainModule.FileName.EndsWith(@"\resources\codex.exe", StringComparison.OrdinalIgnoreCase))
                    continue;
                found = IsIconic(window) || (GetWindowRect(window, out var bounds) &&
                    bounds.Right - bounds.Left > 200 && bounds.Bottom - bounds.Top > 150);
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
        return found;
    }

    private static bool? Visible(bool harness)
    {
        try { return harness ? HasWindow("DeepSeek Harness") : HasWindow("ChatGPT") || HasWindow("Codex"); }
        catch (Exception) { return null; }
    }

    private static void Poll(FollowState state, bool harness, string path)
    {
        if (path == null) { state.Next(false, null); return; }
        var action = state.Next(true, Visible(harness));
        if (action == Transition.Open)
        {
            if (!FollowLink.Valid(path, harness)) return;
            using (var pet = Process.Start(new ProcessStartInfo(path, "--followed") {
                UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)
            })) { }
        }
        else if (action == Transition.Close)
        {
            if (EventWaitHandle.TryOpenExisting(FollowLink.CloseEvent(harness), out var stop))
                using (stop) stop.Set();
        }
    }

    static int Main(string[] args)
    {
        if (args.Length != 1) return 2;
        try
        {
            if (args[0] == "--pair")
            {
                var dir = AppDomain.CurrentDomain.BaseDirectory;
                FollowLink.Set(Path.Combine(dir, FollowLink.FileName(false)), Path.Combine(dir, FollowLink.FileName(true)));
                return 0;
            }
            if (args[0] == "--off") { FollowLink.Set(null, null); return 0; }
            if (args[0] == "--detect") return (Visible(false) == true ? 1 : 0) + (Visible(true) == true ? 2 : 0);
            if (args[0] != "--watch") return 2;
            using (var mutex = new Mutex(true, FollowLink.WatchMutex, out bool first))
            {
                if (!first) return 0;
                var chat = new FollowState();
                var harness = new FollowState();
                while (true)
                {
                    var a = FollowLink.Target(false);
                    var b = FollowLink.Target(true);
                    if (a == null && b == null) break;
                    try { Poll(chat, false, a); } catch (Exception) { }
                    try { Poll(harness, true, b); } catch (Exception) { }
                    Thread.Sleep(1200);
                }
            }
            return 0;
        }
        catch (Exception) { return 3; }
    }
}
