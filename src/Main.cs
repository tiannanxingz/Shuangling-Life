using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Linq;
using System.Windows.Threading;
using System.Collections.Generic;
[assembly: AssemblyTitle(Edition.Product)]
[assembly: AssemblyVersion(Edition.Version)]
[assembly: AssemblyProduct(Edition.Product)]
class Program
{
    static void Shot(Window g, string path)
    {
        var element = (FrameworkElement)g.Content;
        ((Border)element).Margin = new Thickness(0);
        element.Measure(new Size(2000, 2000));
        element.Arrange(new Rect(element.DesiredSize));
        element.UpdateLayout();
        var b = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        b.Render(element);
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(b));
        using (var stream = File.Create(path))
            e.Save(stream);
    }
    public static void Audit()
    {
        TaskFeed.Verify();
        var h = new Hero(true);
        h.desired = h.id = 4;
        h.TryLook();
        var g = new Gallery(h);
        for (int tab = 0; tab < 3; tab++)
        {
            g.Page(tab);
            Shot(g, "qa/gallery" + tab + ".png");
        }
        g.ToggleSettings();
        Shot(g, "qa/preferences.png");
        using (var report = new StreamWriter("qa/test.txt"))
        {
            int total = 0;
            foreach (int id in Actions.Order.Concat(new[] { 30 }))
            {
                var start = Stopwatch.StartNew();
                var clip = new MotionClip(id, CancellationToken.None);
                int count = clip.Pixels.Length;
                total += count;
                var diff = new HashSet<int>();
                double length = Actions.Length(id);
                for (double t = 0; t < length; t += 1.0 / 60)
                {
                    int pos = (int)Math.Round(clip.Position(t));
                    diff.Add(pos);
                    if (clip.Pixels[pos].Length != MotionClip.Width * MotionClip.Height)
                        throw new Exception("size");
                }
                report.WriteLine("{0} {1} {2} distinct indices at 60Hz={3}, loop {4:F2}s, decode {5}ms", id, Actions.Name[id], count, diff.Count, length, start.ElapsedMilliseconds);
            }
            for (int min = 0; min < 1440; min++)
                if (!Actions.Plan(min).All(i => i > 0 && i <= 30))
                    throw new Exception("Schedule");
            report.WriteLine("OK " + total + " frames");
        }
    }
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
#if HARNESS
            HarnessRuntime.Initialize();
            if (args.Length == 1 && args[0] == "--harness-check")
                return HarnessRuntime.Check();
#endif
            if (args.Length == 1 && args[0] == "--test")
            {
                Directory.CreateDirectory("qa");
                Audit();
                return 0;
            }
            if (args.Length == 1 && (args[0] == "--task-test" || args[0] == "--tasks-test"))
            {
                var feed = new TaskFeed();
                var items = feed.Current();
                var item = items == null ? null : items.FirstOrDefault();
                Directory.CreateDirectory("qa");
                string result = items == null ? "offline" : item == null ? "idle" : item.State + " / length " + item.Title.Length;
                if (args[0] == "--tasks-test" && item != null)
                    result = string.Join("\n", items.Select(t => t.State + " / length " + t.Title.Length + " / " + t.Elapsed(DateTime.UtcNow) + " / " + t.Stage));
                File.WriteAllText("qa/task-test.txt", result);
                return 0;
            }
            if (args.Length == 1 && args[0] == "--quota-test")
            {
                return Usage.Read().Length > 0 ? 0 : 1;
            }
            if (args.Length == 1 && args[0] == "--smoke")
            {
                Directory.CreateDirectory("qa");
                Test.Run();
                return 0;
            }
            bool showLife = args.Length == 1 && args[0] == "--life";
            bool first;
            bool followed = args.Length == 1 && args[0] == "--followed";
            using (var guard = new Mutex(true, @"Local\" + Edition.Instance, out first))
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + Edition.Wake))
            using (var life = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + Edition.Wake + "Status"))
            using (var close = new EventWaitHandle(false, EventResetMode.AutoReset, FollowLink.CloseEvent(Edition.Harness)))
            using (var resume = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + Edition.Wake + "Follow"))
            {
                if (!first)
                {
                    if (followed) resume.Set();
                    else if (showLife) life.Set();
                    else wake.Set();
                    return 0;
                }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var hero = new Hero();
                var handle = ThreadPool.RegisterWaitForSingleObject(wake, (a, b) => hero.Dispatcher.BeginInvoke(new Action(() => { hero.Home(); hero.OpenMenu(); })), null, -1, false);
                var stop = ThreadPool.RegisterWaitForSingleObject(close, (a, b) => hero.Dispatcher.BeginInvoke(new Action(hero.HostClosed)), null, -1, false);
                var restart = ThreadPool.RegisterWaitForSingleObject(resume, (a, b) => hero.Dispatcher.BeginInvoke(new Action(hero.HostOpened)), null, -1, false);
                var status = ThreadPool.RegisterWaitForSingleObject(life, (a, b) => hero.Dispatcher.BeginInvoke(new Action(() => { hero.ShowPet(); hero.OpenLife(); })), null, -1, false);
                if (showLife) hero.Loaded += (s, e) => hero.OpenLife();
                app.Run(hero);
                status.Unregister(null);
                handle.Unregister(null);
                stop.Unregister(null);
                restart.Unregister(null);
            }
            return 0;
        }
        catch (Exception ex)
        {
            if (args.Length > 0)
            {
                Directory.CreateDirectory("qa");
                File.WriteAllText("qa/failure.log", ex.ToString());
            }
            else
                MessageBox.Show("未能启动霜翎。\n" + ex.Message, "霜翎", MessageBoxButton.OK, MessageBoxImage.Information);
            return 1;
        }
    }
}
