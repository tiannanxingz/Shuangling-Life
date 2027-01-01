using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

internal sealed class TaskBanner : Border
{
    readonly TaskFeed source = new TaskFeed();
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
    readonly TextBlock title = Ui.Txt("", 12, "#F6F3FF");
    readonly TextBlock status = Ui.Txt("", 11, "#3B2760", true);
    readonly Border badge;
    bool busy;
    public TaskBanner()
    {
        var line = new DockPanel();
        badge = Ui.Box(status, "#D6C9FF", 8);
        badge.Padding = new Thickness(8, 3, 8, 3);
        badge.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(badge, Dock.Right);
        line.Children.Add(badge);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.TextWrapping = TextWrapping.NoWrap;
        title.HorizontalAlignment = HorizontalAlignment.Stretch;
        line.Children.Add(title);
        Background = Ui.Brush("#F32F2944");
        CornerRadius = new CornerRadius(15);
        Padding = new Thickness(13, 5, 6, 5);
        MaxWidth = 306;
        HorizontalAlignment = HorizontalAlignment.Center;
        Child = line;
        Visibility = Visibility.Collapsed;
        timer.Tick += (s, e) => Poll();
    }

    public void Watch(bool on)
    {
        if (!on)
        {
            timer.Stop();
            Display(null);
            return;
        }
        timer.Start();
        Poll();
    }

    async void Poll()
    {
        if (busy)
            return;
        busy = true;
        try
        {
            var item = await Task.Run(() => source.Current());
            if (timer.IsEnabled)
                Display(item);
        }
        catch (Exception) { Display(null); }
        finally { busy = false; }
    }

    internal void Display(TaskFeed.Item item)
    {
        if (item == null)
        {
            Visibility = Visibility.Collapsed;
            title.Text = "";
            title.ToolTip = null;
            return;
        }
        if (title.Text != item.Title)
            title.ToolTip = title.Text = item.Title;
        if (status.Text != item.State)
        {
            status.Text = item.State;
            badge.Background = Ui.Brush(item.State == "已完成" ? "#ADF2D2" : item.Active ? "#D8CBFF" : "#FFCEBB");
        }
        Visibility = Visibility.Visible;
    }
}
