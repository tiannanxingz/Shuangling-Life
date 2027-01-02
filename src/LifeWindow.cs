using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

internal sealed class LifeWindow : Window
{
    readonly Border surface;
    readonly TextBlock[] values = new TextBlock[5];
    readonly Border[] fills = new Border[5];
    readonly Button[] buttons = new Button[3];
    internal Image Portrait { get; private set; }
    internal T Part<T>(string name) where T : FrameworkElement => (T)surface.FindName(name);

    internal LifeWindow(Rect area, Action<Touch> interact)
    {
        Title = "霜翎 · 生命状态";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("LifeWindow.xaml"))
            surface = (Border)XamlReader.Load(xaml);
        double scale = Math.Min(1, Math.Min(area.Width / 430, area.Height / 610));
        surface.LayoutTransform = new ScaleTransform(scale, scale);
        Content = surface;
        Portrait = Part<Image>("Portrait");
        Part<Grid>("Header").MouseLeftButtonDown += (s, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        };
        KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        Part<Button>("Dismiss").Click += (s, e) => Close();
        foreach (Touch kind in Enum.GetValues(typeof(Touch)))
        {
            var button = buttons[(int)kind] = Part<Button>(kind.ToString());
            button.Click += (s, e) => interact(kind);
        }
        Meter(0, "精力", "#6C68DC", "M10,0 L2,10 H8 L6,18 L16,7 H10 Z", "精力低时会选择打盹或安静地玩。");
        Meter(1, "饱腹", "#DC9050", "M0,6 H18 Q16,16 9,16 Q2,16 0,6 Z M4,2 H14 V4 H4 Z", "她会自己吃饭，也可以给她投喂。");
        Meter(2, "困意", "#688DD9", "M11,0 A9,9 0 1 0 18,14 A10,10 0 0 1 11,0 Z", "数值越高越想睡觉，休息时会降低。");
        Meter(3, "好奇", "#3BAD9A", "M7,0 Q8,7 14,9 Q8,10 7,18 Q6,10 0,9 Q6,7 7,0 Z M16,0 L19,3 L16,6 L13,3 Z", "想探索时会追蝴蝶、跳舞或飞行。");
        Meter(4, "熟悉", "#DC72A1", "M10,17 C8,15 0,10 0,5 C0,0 7,-2 10,3 C13,-2 20,0 20,5 C20,10 12,15 10,17 Z", "一起相处和互动会更熟悉，离开时不会减少。");
    }
    void Meter(int i, string title, string color, string shape, string tip)
    {
        var row = new DockPanel { Height = 36, ToolTip = tip, Background = Brushes.Transparent };
        row.Children.Add(new System.Windows.Shapes.Path { Fill = Ui.Brush(color), Data = Geometry.Parse(shape),
            Width = 16, Height = 16, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center });
        var label = Ui.Txt(title, 13, "#544D6A");
        label.Width = 58;
        label.TextAlignment = TextAlignment.Center;
        row.Children.Add(label);
        var value = values[i] = Ui.Txt("", 13, "#504764", true);
        value.Width = 52;
        value.TextAlignment = TextAlignment.Right;
        value.FontFamily = new FontFamily("Segoe UI");
        DockPanel.SetDock(value, Dock.Right);
        row.Children.Add(value);
        var fill = fills[i] = Ui.Box(null, color, 4);
        fill.HorizontalAlignment = HorizontalAlignment.Left;
        var track = Ui.Box(fill, "#F0EEF7", 4);
        track.Width = 192;
        track.Height = 8;
        row.Children.Add(track);
        Part<StackPanel>("Vitals").Children.Add(row);
    }

    internal void Place(Rect area, double x, double y, double width, double height)
    {
        surface.Measure(new Size(1000, 1000));
        double w = surface.DesiredSize.Width, h = surface.DesiredSize.Height;
        double left = x + width - 16;
        if (left + w > area.Right) left = x - w + 16;
        Left = Math.Max(area.Left, Math.Min(area.Right - w, left));
        Top = Math.Max(area.Top, Math.Min(area.Bottom - h, y + height - h + 16));
    }

    internal void Draw(Companion life, int pose, string line, bool paused, bool saved, WorkState focus,
        ImageSource portrait, bool ready)
    {
        var s = life.Data;
        double[] stats = { s.Energy, s.Fullness, s.Sleepiness, s.Curiosity, s.Bond };
        for (int i = 0; i < stats.Length; i++)
        {
            double n = Math.Round(stats[i]);
            values[i].Text = n + "%";
            fills[i].Width = n * 1.92;
        }
        Portrait.Source = portrait ?? Actions.Preview(pose);
        Part<TextBlock>("Time").Text = life.Period + "  ·  " + life.Now.ToString("HH:mm") + "  ·  " + (Edition.Harness ? "Harness" : "ChatGPT");
        Part<TextBlock>("Mood").Text = life.Mood(pose);
        Part<TextBlock>("Activity").Text = paused ? "已暂停" : focus == WorkState.Waiting && pose == 16 ? "等待回应" : Actions.Name[pose];
        Part<TextBlock>("Thought").Text = line;
        foreach (var b in buttons) b.IsEnabled = ready && !paused;
        Part<TextBlock>("Foot").Text = !saved ? "暂时无法保存，稍后会再试" :
            paused ? "右键打开动作册，继续播放后就能互动" :
            "在霜翎头顶轻轻来回划动，也能摸摸她";
    }
}
