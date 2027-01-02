using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

internal static class VoiceTests
{
    // The standalone utility only needs one original frame from each sequence.
    static void Pack()
    {
        Directory.CreateDirectory("bin/voice");
        foreach (int id in Actions.Order)
        {
            var n = id.ToString("00");
            using (var r = new BinaryReader(File.OpenRead("store/" + n + ".seq")))
            {
                int count = r.ReadInt32();
                if (Actions.Thumb[id] >= count) throw new InvalidDataException("Missing pose");
                for (int i = 0; i < Actions.Thumb[id]; i++)
                {
                    int size = r.ReadInt32();
                    r.BaseStream.Seek(size, SeekOrigin.Current);
                }
                File.WriteAllBytes("bin/voice/" + n + ".png", r.ReadBytes(r.ReadInt32()));
            }
        }
    }

    static void Check(bool condition, string test)
    {
        if (!condition) throw new InvalidDataException(test);
    }

    static void Click(VoiceWindow window, string name)
    {
        window.Part<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    static void Render(VoiceWindow w, string name)
    {
        var panel = (FrameworkElement)w.Content;
        // Keep the offscreen export at native resolution; WPF otherwise
        // rasterizes the full shadow layer at the desktop's display scale.
        panel.Effect = null;
        panel.Measure(new Size(1200, 1200));
        panel.Arrange(new Rect(panel.DesiredSize));
        panel.UpdateLayout();
        int width = (int)Math.Ceiling(panel.DesiredSize.Width);
        int height = (int)Math.Ceiling(panel.DesiredSize.Height);
        var pixels = new RenderTargetBitmap(width * 2, height * 2, 192, 192, PixelFormats.Pbgra32);
        pixels.Render(panel);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(pixels));
        using (var stream = File.Create("qa/" + name + ".png"))
            png.Save(stream);
        Check(height <= 650, "voice window size");
        Console.WriteLine(name + " " + width + "x" + height);
    }

    static void Test(string path)
    {
        var screen = new Rect(0, 0, 1280, 720);
        var window = new VoiceWindow(path, screen);
        var line = window.Part<TextBox>("Line");
        var include = window.Part<CheckBox>("Include");
        var slider = window.Part<Slider>("Volume");
        var speed = window.Part<Slider>("Speed");
        Check(line.Text == VoiceCues.ActionLines[4], "initial line");
        Render(window, "voice");
        int total = 0;
        for (int g = 0; g < VoiceCues.Groups.Length; g++)
        {
            window.Part<RadioButton>("Tab" + g).IsChecked = true;
            foreach (var cue in VoiceCues.Groups[g])
            {
                Check(line.Text == cue.Text && window.Part<Image>("Pose").Source != null, "cue " + cue.Key);
                total++;
                Click(window, "Next");
            }
        }
        Check(total == 33 && !File.Exists(path), "no auto save");
        Click(window, "Next");
        Click(window, "Next");
        Check(window.Part<TextBlock>("Scene").Text == "任务完成", "task selection");
        line.Text = "已经做好啦，记得休息一下。";
        include.IsChecked = false;
        slider.Value = 42;
        speed.Value = 115;
        Render(window, "voice-task");
        Click(window, "Previous");
        Click(window, "Next");
        Check(line.Text == "已经做好啦，记得休息一下。" && include.IsChecked == false, "unsaved draft");
        Check(window.SaveDraft(), "local save");
        var saved = new VoiceStore(path).Load();
        Check(saved.Volume == 42 && saved.Speed == 115 && saved.Skipped.Contains("task.completed")
            && saved.Lines["task.completed"] == line.Text, "local read");
        var next = new VoiceWindow(path, screen);
        next.Part<RadioButton>("Tab3").IsChecked = true;
        Click(next, "Previous");
        Click(next, "Previous");
        Check(next.Part<TextBox>("Line").Text == line.Text && next.Part<CheckBox>("Include").IsChecked == false, "reopen editor");
        Click(next, "Restore");
        Click(next, "ResetLevels");
        Check(next.SaveDraft(), "replace save");
        saved = new VoiceStore(path).Load();
        Check(saved.Volume == 65 && saved.Speed == 100 && saved.Lines.Count == 0, "restore settings");
        Check(!window.SaveDraft(), "concurrent change");
        next.Part<TextBox>("Line").Text = " ";
        Check(!next.SaveDraft(), "blank text");
        Check(new VoiceStore(path).Load().Lines.Count == 0, "persisted draft intact");
        File.WriteAllText(path, "bad file");
        var broken = new VoiceWindow(path, screen);
        Check(!broken.SaveDraft() && File.ReadAllText(path) == "bad file", "don't overwrite damaged settings");
        Console.WriteLine(total + " cues, persistence, reset, conflict and invalid inputs passed");
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--pack") { Pack(); return 0; }
            Directory.CreateDirectory("qa");
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            try { Test(path); }
            finally { if (File.Exists(path)) File.Delete(path); }
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
