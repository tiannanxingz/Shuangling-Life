using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using System.Threading.Tasks;

// Compiled into the test program only. Do not start the desktop apps, subscribe to
// live sessions, query usage, or touch the user's settings.
partial class Hero
{
    public async Task Exercise()
    {
        await CheckTransitions();
        life = new Companion(DateTime.UtcNow);
        pref.Mode = 0;
        tasks = new TaskRhythm();
        nextTouch = 0;
        Select(13, false);
        await LoadedPose(13);
        t = .789; elapsed = 4;
        var busy = LifeTests.Item("进行中", 3);
        FollowTasks(new[] { busy });
        await LoadedPose(11);
        t = .36;
        Interact(Touch.Pet);
        await LoadedPose(desired);
        t = 12;
        StepActivity();
        await LoadedPose(11);
        LifeTests.Check(t == .36, "resume work at same frame");
        FollowTasks(new[] { LifeTests.Item("等待回应", 4) });
        await LoadedPose(16);
        FollowTasks(new[] { LifeTests.Item("已完成", 5) });
        await LoadedPose(17);
        t = 15;
        StepActivity();
        await LoadedPose(13);
        LifeTests.Check(t == .789 && elapsed == 4, "resume reading after task");
        Play(27);
        await LoadedPose(27);
        FollowTasks(new[] { busy });
        LifeTests.Check(desired == 27, "manual loop");
        t = .4;
        nextTouch = 0;
        Interact(Touch.Feed);
        await LoadedPose(desired);
        t = 12;
        StepActivity();
        await LoadedPose(27);
        LifeTests.Check(pref.Mode == 1 && t == .4, "manual resume");
        Mode(2);
        await LoadedPose(4);
        nextTouch = 0;
        Interact(Touch.Play);
        await LoadedPose(desired);
        t = 15;
        StepActivity();
        await LoadedPose(4);
        LifeTests.Check(pref.Mode == 2, "playlist resume");
        Pause();
        var bond = life.Data.Bond;
        nextTouch = 0;
        Interact(Touch.Feed);
        LifeTests.Check(life.Data.Bond == bond && desired == 4, "pause");
    }
    async Task LoadedPose(int target)
    {
        var watch = Stopwatch.StartNew();
        while (id != target && watch.ElapsedMilliseconds < 4000) await Task.Delay(10);
        LifeTests.Check(id == target && desired == target, "load " + target + " got " + id + "/" + desired);
    }
}
static class LifeTests
{
    internal static void Check(bool condition, string what)
    {
        if (!condition) throw new Exception(what);
    }
    static DateTime At(int hour, int minute = 0)
    {
        return new DateTime(2026, 11, 17, hour, minute, 0, DateTimeKind.Local).ToUniversalTime();
    }
    internal static TaskFeed.Item Item(string state, int seconds)
    {
        return new TaskFeed.Item { State = state, Changed = At(10).AddSeconds(seconds) };
    }
    static void Model()
    {
        var c = new Companion(At(7));
        Check(c.Decide(8) == 4, "wake");
        c.Begin(4);
        Check(c.Decide(4) == 1, "breakfast");
        c.Begin(1);
        c.Advance(At(12), 11);
        Check(c.Decide(11) == 2, "lunch");
        c.Begin(2);
        c.Advance(At(13), 2);
        Check(c.Decide(2) == 6, "nap");
        c.Begin(6);
        c.Advance(At(22, 50), 11);
        Check(c.Decide(11) == 7, "good night");
        c.Begin(7);
        Check(c.Decide(7) == 8, "sleep");
        var bond = c.Data.Bond;
        c.Advance(At(7).AddDays(50), 0, true);
        Check(c.Data.Bond == bond && c.Data.Energy > 70 && c.Data.Sleepiness < 40, "safe offline");
        c.Data.Fullness = 38;
        c.Interact(Touch.Feed, out _);
        Check(c.Data.Fullness > 38 && c.Data.Bond > bond, "feed");
        c.Data.Fullness = 100;
        Check(c.Interact(Touch.Feed, out _) == 19 && c.Data.Fullness == 100, "full");
        c.Data.Energy = 32;
        Check(c.Interact(Touch.Play, out _) == 29, "rest");
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, "{bad");
            c = new Companion(At(10), path);
            c.Data.Bond = 91;
            Check(c.Save() && c.Save(), "atomic save");
            var copy = new Companion(At(11), path);
            Check(copy.Data.Bond == 91 && copy.Data.Updated == At(11).Ticks, "restore");
        }
        finally { File.Delete(path); }
        c = new Companion(At(0), null, new Random(10));
        int pose = 8;
        for (int i = 0; i < 1440; i++)
        {
            c.Advance(At(0).AddMinutes(i), pose);
            pose = c.Decide(pose);
            Check(pose > 0 && pose <= 30 && pose != 17, "day cycle");
            c.Begin(pose);
        }
        var h = new HeadStroke();
        Check(!h.Move(11, 134, 182, 0) && !h.Move(11, 174, 184, .3) &&
            h.Move(11, 136, 181, .6) && !h.Move(11, 172, 186, .7), "stroke");
        Check(!h.Move(8, 85, 122, 10) && !h.Move(8, 130, 120, 10.3) && !h.Move(8, 85, 120, 10.6), "miss");
        var r = new TaskRhythm();
        var ended = Item("已完成", 1);
        var busy = Item("进行中", 2);
        var wait = Item("等待回应", 3);
        Check(!r.Observe(new[] { ended }), "no old celebrations");
        Check(!r.Observe(new[] { busy, wait }) && r.State == WorkState.Busy, "parallel");
        Check(!r.Observe(new[] { wait, Item("已完成", 4) }) && r.State == WorkState.Waiting, "last waiting");
        Check(!r.Observe(null) && r.State == WorkState.Waiting, "single read miss");
        Check(r.Observe(new[] { Item("已完成", 5) }) && !r.Observe(new[] { Item("已完成", 5) }), "once");
        r.Observe(new[] { busy });
        Check(!r.Observe(new[] { Item("已中断", 6) }), "no celebration on abort");
    }
    static void Render()
    {
        var screen = new Rect(0, 0, 1440, 900);
        var c = new Companion(At(15, 20));
        c.Data.Bond = 56;
        c.Data.Fullness = 76;
        c.Interact(Touch.Pet, out _);
        int clicks = 0;
        var w = new LifeWindow(screen, x => clicks++);
        w.Draw(c, 19, c.Thought(19), false, true, WorkState.Free, null, true);
        w.Place(screen, 1200, 620, 200, 250);
        var root = (Border)w.Content;
        root.Arrange(new Rect(root.DesiredSize));
        root.UpdateLayout();
        Check(w.Left >= 0 && w.Top >= 0 && w.Top + root.ActualHeight <= screen.Height, "screen bounds");
        Directory.CreateDirectory("qa");
        var bmp = new RenderTargetBitmap((int)root.DesiredSize.Width * 2, (int)root.DesiredSize.Height * 2, 192, 192, PixelFormats.Pbgra32);
        bmp.Render(root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var f = File.Create("qa/life.png")) enc.Save(f);
        foreach (var name in new[] { "Feed", "Play", "Pet" })
            w.Part<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(clicks == 3, "buttons");
        for (int i = 1; i <= 30; i++)
        {
            w.Draw(c, i, c.Thought(i), false, true, WorkState.Free, null, true);
            root.Measure(new Size(1000, 1000));
            Check(root.DesiredSize.Width <= 430 && root.DesiredSize.Height <= 610, "bounds " + i);
        }
        w.Close();
    }
    [STAThread]
    public static int Main()
    {
        try
        {
            MotionTests.Run();
            ChoreographyTests.Run();
            Model();
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Render();
            var hero = new Hero(true);
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(hero.Dispatcher));
            var test = hero.Exercise();
            var pump = new DispatcherFrame();
            test.ContinueWith(_ => hero.Dispatcher.BeginInvoke(new Action(() => pump.Continue = false)));
            Dispatcher.PushFrame(pump);
            test.GetAwaiter().GetResult();
            app.Shutdown();
            Console.WriteLine("Daily rhythm, self-care, interaction, persistence, task transitions, animation resume and status UI passed.");
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex.GetType().Name + " " + ex.Message + " " + ex.StackTrace); return 1; }
    }
}
