using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using static Ui;
static class Ui
{
    public static string Purple = "#67539C", Dark = "#2F2845", Muted = "#756B88", Light = "#F1EDF9", Active = "#E8DFFC";
    public static Brush Brush(string code)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(code);
        b.Freeze();
        return b;
    }
    public static TextBlock Txt(string text, double size = 13, string color = "#2F2845", bool bold = false)
    {
        return new TextBlock { Text = text, FontFamily = new FontFamily("Microsoft YaHei UI"), FontSize = size, Foreground = Brush(color), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
    }
    public static Border Box(UIElement content, string color, int radius = 12)
    {
        return new Border { Background = Brush(color), CornerRadius = new CornerRadius(radius), Child = content };
    }
    public static Border Link(UIElement child, Action click, string bg = "#00000000", int radius = 10)
    {
        var hit = Box(child, bg, radius);
        hit.Cursor = Cursors.Hand;
        hit.Focusable = true;
        hit.MouseEnter += (s, e) => { hit.Opacity = .73; };
        hit.MouseLeave += (s, e) => { hit.Opacity = 1; };
        hit.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
        hit.KeyDown += (s, e) => { if (e.Key == Key.Return || e.Key == Key.Space) { e.Handled = true; click(); } };
        if (child is TextBlock)
            System.Windows.Automation.AutomationProperties.SetName(hit, ((TextBlock)child).Text);
        return hit;
    }
    public static UIElement Mark(string icon, Action click, string tip)
    {
        var t = Txt(icon, 15, Purple);
        t.FontFamily = new FontFamily("Segoe MDL2 Assets");
        var cell = Link(t, click, Light, 12);
        cell.Width = 34;
        cell.Height = 34;
        cell.Margin = new Thickness(6, 0, 0, 0);
        cell.ToolTip = tip;
        System.Windows.Automation.AutomationProperties.SetName(cell, tip);
        return cell;
    }
}
class Gallery : Window
{
    readonly Hero pet; int page;
    StackPanel root;
    TextBlock status;
    UniformGrid board;
    Border[] tabs = new Border[3], modes = new Border[3];
    Dictionary<int, Border> cards = new Dictionary<int, Border>();
    bool settings;
    public Gallery(Hero h)
    {
        pet = h;
        page = Math.Max(0, Actions.Tab(pet.desired));
        Title = "霜翎 · 动作册";
        ShowInTaskbar = false;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = null;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        root = new StackPanel { Width = 384, Margin = new Thickness(18, 16, 18, 13) };
        Border frame = Box(root, "#FDFBFF", 23);
        frame.Margin = new Thickness(16);
        frame.BorderThickness = new Thickness(1);
        frame.BorderBrush = Brush("#E2DCED");
        frame.Effect = new DropShadowEffect { BlurRadius = 21, ShadowDepth = 4, Opacity = .22, Color = Color.FromRgb(45, 32, 70) };
        var work = h.Monitor();
        double k = Math.Min(1, Math.Min(work.Height / 640, work.Width / 460));
        frame.LayoutTransform = new ScaleTransform(k, k);
        Content = frame;
        var head = new DockPanel { Height = 48, LastChildFill = false };
        var logo = new Image { Source = Actions.Preview(29), Height = 50, Width = 45, Stretch = Stretch.Uniform };
        head.Children.Add(logo);
        var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) };
#if HARNESS
        var main = Txt(Edition.Product, 16, Dark, true);
#else
        var main = Txt("霜翎", 19, Dark, true);
#endif
        main.HorizontalAlignment = HorizontalAlignment.Left;
        title.Children.Add(main);
        status = Txt("", 11.5, Muted);
        status.HorizontalAlignment = HorizontalAlignment.Left;
        title.Children.Add(status);
        head.Children.Add(title);
        head.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == head || e.OriginalSource == logo || e.OriginalSource == main || e.OriginalSource == status) DragMove(); };
        Action<UIElement> right = x => { DockPanel.SetDock(x, Dock.Right); head.Children.Add(x); };
        right(Mark("\uE711", Close, "收起动作册"));
        right(Mark("\uE713", ToggleSettings, "偏好设置"));
        right(Mark("\uE767", pet.OpenVoice, "语音设置"));
        right(Mark("\uE9D9", () => { pet.Quota(); }, "查看 " + Edition.Quota));
        root.Children.Add(head);
        var bar = new UniformGrid { Rows = 1, Columns = 3, Height = 36, Margin = new Thickness(0, 15, 0, 9) };
        for (int i = 0; i < 3; i++)
        {
            int k2 = i;
            var b = Link(Txt(new[] { "日常   08", "工作   09", "互动   12" }[i], 13, Purple, true), () => Page(k2));
            tabs[i] = b;
            bar.Children.Add(b);
        }
        root.Children.Add(bar);
        board = new UniformGrid { Rows = 3, Columns = 4, Margin = new Thickness(-3, 0, -3, 0), Height = 324 };
        root.Children.Add(board);
        var modesRow = new UniformGrid { Rows = 1, Columns = 3, Height = 39, Margin = new Thickness(0, 11, 0, 8) };
        for (int i = 0; i < 3; i++)
        {
            int j = i;
            var b = Link(Txt(new[] { "自动作息", "单套循环", "顺序播放" }[i], 12.5, Dark, true), () => { pet.Mode(j); if (j != 1) Page(Math.Max(0, Actions.Tab(pet.desired))); });
            modes[i] = b;
            b.Margin = new Thickness(2);
            modesRow.Children.Add(b);
        }
        root.Children.Add(modesRow);
        var row = new DockPanel { Height = 35, LastChildFill = false };
        var hint = Txt(Edition.Hint + "   ·   双击看状态", 11, Muted);
        row.Children.Add(hint);
        var quit = Link(Txt("退出", 12, Muted), () => pet.Close());
        quit.Width = 46;
        DockPanel.SetDock(quit, Dock.Right);
        row.Children.Add(quit);
        var pause = Link(Txt(pet.paused ? "继续" : "暂停", 12, Purple, true), () => { pet.Pause(); });
        pause.Width = 52;
        pause.Name = "PauseButton";
        DockPanel.SetDock(pause, Dock.Right);
        row.Children.Add(pause);
        var life = Link(Txt("生命状态", 12, Purple, true), () => pet.OpenLife());
        life.Width = 74;
        DockPanel.SetDock(life, Dock.Right);
        row.Children.Add(life);
        pauseText = (TextBlock)pause.Child;
        root.Children.Add(row);
        Page(page);
        Loaded += (s, e) => Position();
        KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); else if (e.Key == Key.Right) Page((page + 1) % 3); else if (e.Key == Key.Left) Page((page + 2) % 3); };
        Deactivated += (s, e) => { if (IsVisible && !pet.testing) Close(); };
    }
    TextBlock pauseText;
    void Position()
    {
        var area = pet.Monitor();
        double x = pet.Left + pet.Width * .16 - ActualWidth;
        if (x < area.Left)
            x = pet.Left + pet.Width * .84;
        Left = Math.Max(area.Left, Math.Min(area.Right - ActualWidth, x));
        Top = Math.Max(area.Top, Math.Min(pet.Top + pet.Height - ActualHeight, area.Bottom - ActualHeight));
    }
    public void Page(int p)
    {
        settings = false;
        page = p;
        DrawPage();
    }
    internal void ToggleSettings()
    {
        settings = !settings;
        DrawPage();
    }
    void DrawPage()
    {
        board.Children.Clear();
        cards.Clear();
        bool big = page == 2 || settings;
        board.Height = big ? 324 : page == 1 ? 324 : 216;
        board.Rows = settings ? 1 : page == 0 ? 2 : 3;
        board.Columns = settings ? 1 : 4;
        if (settings)
        {
            var lines = new StackPanel { Margin = new Thickness(7, 4, 7, 2) };
            Action<string, string[], int, Action<int>> options = (label, opts, idx, apply) =>
            {
                var line = new DockPanel { Height = 40 };
                var text = Txt(label, 13, Dark, true);
                text.Width = 91;
                text.TextAlignment = TextAlignment.Left;
                line.Children.Add(text);
                var choices = new UniformGrid { Rows = 1, Columns = opts.Length };
                for (int i = 0; i < opts.Length; i++)
                {
                    int n = i;
                    var opt = Link(Txt(opts[i], 12, idx == i ? "#FFFFFF" : Muted), () => { apply(n); pet.Save(); DrawPage(); }, idx == i ? Purple : Light);
                    opt.Margin = new Thickness(2, 3, 2, 3);
                    choices.Children.Add(opt);
                }
                line.Children.Add(choices);
                lines.Children.Add(line);
            };
            options("角色大小", new[] { "小", "中", "大", "超大" }, pet.pref.Size, n => pet.Resize(n));
            options("播放速度", new[] { "0.75×", "1.0×", "1.2×", "1.45×" }, pet.pref.Rate, n => pet.pref.Rate = n);
            options("窗口置顶", new[] { "关闭", "开启" }, pet.pref.Top ? 1 : 0, n => pet.Topmost = pet.pref.Top = n == 1);
            options("魔法与飘雪", new[] { "关闭", "开启" }, pet.pref.Effects ? 1 : 0, n => pet.pref.Effects = n == 1);
            options("待机时转头", new[] { "关闭", "开启" }, pet.pref.Gaze ? 1 : 0, n => pet.pref.Gaze = n == 1);
            options("自主走动", new[] { "关闭", "开启" }, pet.pref.Roam ? 1 : 0, n => pet.Roaming(n == 1));
            options("任务标题", new[] { "隐藏", "显示" }, pet.pref.ShowTask ? 1 : 0, n => { pet.pref.ShowTask = n == 1; pet.MonitorTasks(); });
            var detail = Txt("4.3   ·   空闲时可散步，接到任务就停下来。", 11, Muted);
            detail.LineHeight = 22;
            detail.Margin = new Thickness(0, 4, 0, 0);
            lines.Children.Add(detail);
            board.Children.Add(lines);
        }
        else
        {
            foreach (int id in Actions.Tabs[page])
            {
                var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var figure = new Image { Source = Actions.Preview(id), Height = 70, Width = 84, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(figure, BitmapScalingMode.HighQuality);
                column.Children.Add(figure);
                column.Children.Add(Txt(Actions.Name[id], 12, Dark));
                var cell = Link(column, () => pet.Play(id), "#F5F2F9", 13);
                cell.Margin = new Thickness(3);
                cell.BorderThickness = new Thickness(1.5);
                System.Windows.Automation.AutomationProperties.SetName(cell, Actions.Name[id]);
                board.Children.Add(cell);
                cards[id] = cell;
            }
            if (page == 1)
            {
                foreach (int n in new[] { 30, 5, 6 })
                {
                    var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    column.Children.Add(new Image { Source = Actions.Preview(n), Width = 82, Height = 62 });
                    RenderOptions.SetBitmapScalingMode(column.Children[0], BitmapScalingMode.HighQuality);
                    column.Children.Add(Txt(n == 30 ? "安静待机" : n == 5 ? "咖啡小休" : "午休", 11, Muted));
                    var cell = Link(column, () => pet.Play(n), "#F2F4FA", 13);
                    cell.Margin = new Thickness(3);
                    cell.BorderThickness = new Thickness(1.5);
                    cards[n] = cell;
                    board.Children.Add(cell);
                }
            }
        }
        Refresh();
        if (IsLoaded)
        {
            SizeToContent = SizeToContent.WidthAndHeight;
            UpdateLayout();
            Dispatcher.BeginInvoke(new Action(Position));
        }
    }
    public void Refresh()
    {
        int id = pet.desired;
        pauseText.Text = pet.paused ? "继续" : "暂停";
        status.Text = (pet.paused ? "已暂停" : id != pet.id ? "切换中" : pet.Stage ?? "正在播放") + "   ·   " + Actions.Name[id];
        for (int k = 0; k < 3; k++)
        {
            if (tabs[k] != null)
                tabs[k].Background = Brush(!settings && page == k ? Active : "#00000000");
            if (modes[k] != null)
            {
                bool active = k == pet.pref.Mode;
                modes[k].Background = Brush(active ? Purple : Light);
                ((TextBlock)modes[k].Child).Foreground = Brush(active ? "#FFFFFF" : Dark);
            }
        }
        foreach (var kv in cards)
        {
            bool chosen = kv.Key == id;
            kv.Value.Background = Brush(chosen ? Active : "#F5F2F9");
            kv.Value.BorderBrush = Brush(chosen ? "#937BC9" : "#00000000");
        }
    }
}
