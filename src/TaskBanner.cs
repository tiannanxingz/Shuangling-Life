using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Threading.Tasks;

internal sealed class TaskBanner : Border
{
    readonly TaskFeed source = new TaskFeed();
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    readonly TextBlock title = Ui.Txt("", 12, "#F6F3FF");
    readonly TextBlock counter = Ui.Txt("", 11, "#D7C8FF", true);
    readonly TextBlock status = Ui.Txt("", 11, "#3B2760", true);
    readonly Border badge;
    readonly StackPanel rows = new StackPanel();
    readonly ToolTip details;
    TaskFeed.Item[] items;
    int tick, selected, seconds, generation;
    bool busy;
    string color, notice;

    public TaskBanner()
    {
        var line = new DockPanel();
        badge = Ui.Box(status, "#D6C9FF", 8);
        badge.Padding = new Thickness(8, 3, 8, 3);
        badge.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(badge, Dock.Right);
        line.Children.Add(badge);
        counter.Margin = new Thickness(0, 0, 8, 0);
        line.Children.Add(counter);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.TextWrapping = TextWrapping.NoWrap;
        title.HorizontalAlignment = HorizontalAlignment.Stretch;
        line.Children.Add(title);
        Background = Ui.Brush("#F72F2944");
        CornerRadius = new CornerRadius(15);
        Padding = new Thickness(13, 5, 6, 5);
        MaxWidth = 306;
        HorizontalAlignment = HorizontalAlignment.Center;
        Child = line;
        Visibility = Visibility.Collapsed;

        var panel = Ui.Box(rows, "#FF302A45", 12);
        panel.Padding = new Thickness(14, 10, 14, 10);
        details = new ToolTip
        {
            Content = panel, Padding = new Thickness(0), BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent, Placement = PlacementMode.Top,
            VerticalOffset = 5, MaxWidth = 350, HasDropShadow = false
        };
        ToolTipService.SetInitialShowDelay(this, 220);
        ToolTipService.SetShowDuration(this, 60000);
        ToolTipOpening += (s, e) => PopulateDetails();
        details.Opened += (s, e) => PopulateDetails();
        timer.Tick += (s, e) =>
        {
            Advance();
            if (++tick % 2 == 0)
                Poll();
        };
    }

    internal void Advance()
    {
        if (!IsMouseOver && ++seconds >= 7)
        {
            seconds = 0;
            selected++;
        }
        RenderLine();
    }

    internal event Action<TaskFeed.Item[]> Sampled;
    public void Watch(bool on)
    {
        generation++;
        if (!on)
        {
            timer.Stop();
            details.IsOpen = false;
            ToolTip = null;
            rows.Children.Clear();
            items = null;
            notice = null;
            Visibility = Visibility.Collapsed;
            title.Text = status.Text = counter.Text = "";
            return;
        }
        timer.Start();
        Poll();
    }

    async void Poll()
    {
        if (busy)
            return;
        int request = generation;
        busy = true;
        TaskFeed.Item[] data = null;
        try { data = await Task.Run(() => source.Current()); }
        catch (Exception) { }
        finally { busy = false; }
        if (timer.IsEnabled && request == generation)
        {
            notice = source.Notice;
            Display(data);
            Sampled?.Invoke(data);
        }
    }

    internal void Display(params TaskFeed.Item[] data)
    {
        if (data == null || items == null || items.Length != data.Length ||
            !items.Select(x => x.Since).SequenceEqual(data.Select(x => x.Since)))
            selected = seconds = 0;
        items = data;
        RenderLine();
    }

    void RenderLine()
    {
        int active = items == null ? 0 : items.Count(t => t.Active);
        selected = active < 2 ? 0 : selected % active;
        counter.Visibility = active < 2 ? Visibility.Collapsed : Visibility.Visible;
        counter.Text = active < 2 ? "" : (selected + 1) + "/" + active;
        var current = items == null || items.Length == 0 ? null : items[selected];
        var now = DateTime.UtcNow;
        title.Text = current == null ? Edition.Label : Edition.Tag + current.Title;
        var state = current == null ? (items == null ? "暂未连接" : "等待新任务") : current.State;
        if (notice != null)
        {
            if (current == null)
                state = "记录异常";
            else
                title.Text = "⚠  " + title.Text;
        }
        if (current != null && current.Active)
        {
            if (state == "进行中" && current.Step > 0)
                state = "第 " + current.Step + " 步";
            else if (state == "进行中" && current.Stage == "调用工具")
                state = "调用工具";
            string elapsed = current.Elapsed(now);
            if (elapsed.Length != 0)
                state += "  " + elapsed;
        }
        status.Text = state;
        string fill = notice != null ? "#FFDABD" : current == null ? "#E0DAF4" : current.State == "已完成" ? "#ADF2D2" :
            current.State == "进行中" ? "#D8CBFF" : "#FFDABD";
        if (color != fill)
            badge.Background = Ui.Brush(color = fill);
        ToolTip = details;
        if (details.IsOpen)
            PopulateDetails();
        Visibility = Visibility.Visible;
    }

    void AddText(string text, int size, string ink, bool bold = false, int gap = 0)
    {
        var label = Ui.Txt(text, size, ink, bold);
        label.HorizontalAlignment = HorizontalAlignment.Left;
        label.TextWrapping = TextWrapping.Wrap;
        label.MaxWidth = 310;
        label.Margin = new Thickness(0, gap, 0, 0);
        rows.Children.Add(label);
    }

    void PopulateDetails()
    {
        rows.Children.Clear();
        var now = DateTime.UtcNow;
        if (notice != null)
            AddText(notice, 12, "#FFDABD");
        if (items == null || items.Length == 0)
        {
            if (notice == null)
                AddText(items == null ? Edition.Check : Edition.Ready, 12, "#FBF9FF");
            return;
        }
        int active = items.Count(t => t.Active);
        if (active > 0)
            AddText(Edition.Tag + "当前任务  ·  " + active + " 项", 11, "#CCB9FF", true);
        for (int index = 0; index < items.Length; index++)
        {
            if (index == active)
                AddText("最近结束", 11, "#CCB9FF", true, active == 0 ? 0 : 12);
            var item = items[index];
            AddText(item.Title, 13, "#FCFAFF", true, 9);
            string info = item.State;
            if (item.Active)
            {
                if (item.Step > 0)
                    info += "  ·  第 " + item.Step + " 步";
                if (item.State == "进行中" && !string.IsNullOrEmpty(item.Stage))
                    info += "  ·  " + item.Stage;
                var elapsed = item.Elapsed(now);
                if (elapsed != "")
                    info += "  ·  已用时 " + elapsed;
            }
            info += "  ·  " + item.Changed.ToLocalTime().ToString("HH:mm:ss") + " 更新";
            AddText(info, 11, "#D7CCF5", false, 3);
        }
    }
}
