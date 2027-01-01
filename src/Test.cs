using System;
using System.Windows;
using System.IO;
using System.Windows.Media;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
static class Test
{
    public static void Run()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var h = new Hero(true);
        h.ShowActivated = false;
        h.Topmost = false;
        h.Home();
        h.Loaded += async (s, e) =>
        {
            try
            {
                using (var w = new StreamWriter("qa/smoke.txt", false))
                {
                    w.AutoFlush = true;
                    h.TryLook();
                    CompositionTarget.Rendering += h.Tick;
                    h.Play(27);
                    await Task.Delay(600);
                    if (h.id != 27)
                        throw new Exception("initial play failed");
                    var sw = Stopwatch.StartNew();
                    int a = h.frames, b = h.changes;
                    await Task.Delay(3100);
                    w.WriteLine("Flight: " + (h.frames - a) + " callbacks " + (h.changes - b) + " pose changes in " + sw.ElapsedMilliseconds + " ms");
                    h.Play(11);
                    await Task.Delay(400);
                    var now = DateTime.UtcNow;
                    var one = new TaskFeed.Item { Title = "整理本周的项目进度", State = "进行中", Stage = "处理结果", Since = now.AddMinutes(-3), Changed = now };
                    var two = new TaskFeed.Item { Title = "检查桌面伙伴的动作和显示效果", State = "等待回应", Since = now.AddMinutes(-8), Changed = now };
#if HARNESS
                    one.Step = 4;
                    two.Step = 2;
#endif
                    h.taskLine.Display(one, two);
                    h.Say(Edition.Example, 1);
                    await Task.Delay(540);
                    for (int test = 0; test < 2; test++)
                    {
                        var snap = new RenderTargetBitmap((int)Math.Ceiling(h.Width * 2), (int)Math.Ceiling(h.Height * 2), 192, 192, PixelFormats.Pbgra32);
                        snap.Render(h);
                        var png = new PngBitmapEncoder();
                        png.Frames.Add(BitmapFrame.Create(snap));
                        using (var file = File.Create("qa/banner" + test + ".png"))
                            png.Save(file);
                        await Task.Delay(720);
                    }
                    h.Resize(0);
                    h.taskLine.Display(one, two);
                    for (int i = 0; i < 7; i++)
                        h.taskLine.Advance();
                    var tooltip = (System.Windows.Controls.ToolTip)h.taskLine.ToolTip;
                    tooltip.PlacementTarget = h.taskLine;
                    tooltip.IsOpen = true;
                    await Task.Delay(240);
                    if (tooltip.ActualHeight < 90 || h.taskLine.ActualWidth > h.Width)
                        throw new Exception("task list layout");
                    w.WriteLine("task list " + tooltip.ActualWidth + " x " + tooltip.ActualHeight);
                    var detail = (FrameworkElement)tooltip.Content;
                    var bitmap = new RenderTargetBitmap((int)Math.Ceiling(detail.ActualWidth*2), (int)Math.Ceiling(detail.ActualHeight*2), 192, 192, PixelFormats.Pbgra32);
                    bitmap.Render(detail);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using (var file = File.Create("qa/preview-tasks.png"))
                        encoder.Save(file);
                    tooltip.IsOpen = false;
                    h.Resize(1);
                    h.taskLine.Display(new TaskFeed.Item { Title = "示例", State = "已完成" });
                    h.taskLine.Display();
                    if (h.taskLine.Visibility != Visibility.Visible)
                        throw new Exception("idle status");
                    h.taskLine.Watch(false);
                    if (h.taskLine.Visibility != Visibility.Collapsed)
                        throw new Exception("privacy");
                    var g = new Gallery(h);
                    g.ShowActivated = false;
                    g.Topmost = false;
                    g.Owner = h;
                    g.Show();
                    for (int j = 0; j <= 2; j++)
                    {
                        g.Page(j);
                        await Task.Delay(160);
                        w.WriteLine(g.ActualWidth + " x " + g.ActualHeight);
                        var img = new RenderTargetBitmap((int)Math.Ceiling(g.ActualWidth), (int)Math.Ceiling(g.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                        img.Render(g);
                        var enc = new PngBitmapEncoder();
                        enc.Frames.Add(BitmapFrame.Create(img));
                        using (var st = File.Create("qa/actual" + j + ".png"))
                            enc.Save(st);
                    }
                    g.Close();
                    h.Play(7);
                    h.Play(6);
                    h.Play(22);
                    h.Play(17);
                    await Task.Delay(840);
                    w.WriteLine("last selected 17 = " + h.id);
                    if (h.id != 17)
                        throw new Exception();
                    h.Pause();
                    int stable = h.changes;
                    await Task.Delay(190);
                    if (stable != h.changes)
                        throw new Exception("pause");
                    h.Pause();
                    h.Mode(2);
                    await Task.Delay(400);
                    w.WriteLine("playlist = " + h.id);
                    h.Resize(3);
                    h.Resize(0);
                    h.Resize(1);
                    h.Mode(0);
                    await Task.Delay(400);
                    w.WriteLine("auto = " + h.id);
                    w.WriteLine("OK");
                }
            }
            catch (Exception ex) { File.WriteAllText("qa/test-error.txt", ex.ToString()); Environment.Exit(1); }
            finally { h.Close(); }
        };
        app.Run(h);
    }
}
