using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
#if VOICE_ONLY
[assembly: AssemblyTitle("霜翎 · 语音设置")]
[assembly: AssemblyProduct("霜翎 · 语音设置")]
[assembly: AssemblyVersion("3.3.0.0")]
#endif

// The same editor is used in the pet and in the small, offline settings app.
// No speech engine is initialized. The editor never opens a conversation or a microphone.
internal sealed class VoiceWindow : Window
{
    readonly VoiceStore store;
    readonly VoiceSettings draft;
    readonly Border surface;
    readonly TextBox line;
    readonly CheckBox include;
    readonly Slider volume, speed;
    readonly int[] positions = new int[VoiceCues.Groups.Length];
    int group;
    bool loading;
    VoiceCue Cue => VoiceCues.Groups[group][positions[group]];
    internal T Part<T>(string name) where T : FrameworkElement => (T)surface.FindName(name);

    internal VoiceWindow(string path, Rect screen)
    {
        Title = "霜翎 · 语音设置";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("VoiceWindow.xaml"))
            surface = (Border)XamlReader.Load(xaml);
        double scale = Math.Min(1, Math.Min(screen.Width / 502, screen.Height / 650));
        surface.LayoutTransform = new ScaleTransform(scale, scale);
        Content = surface;
        Loaded += (s, e) =>
        {
            Left = screen.Left + Math.Max(0, (screen.Width - ActualWidth) * .5);
            Top = screen.Top + Math.Max(0, (screen.Height - ActualHeight) * .5);
        };
        store = new VoiceStore(path);
        try { draft = store.Load(); }
        catch (Exception)
        {
            draft = new VoiceSettings();
            Part<Button>("SaveButton").IsEnabled = false;
            Error("无法读取已保存的语音设置。已打开只读预览，原文件会保留。");
        }
        line = Part<TextBox>("Line");
        include = Part<CheckBox>("Include");
        volume = Part<Slider>("Volume");
        speed = Part<Slider>("Speed");
        Part<Grid>("Header").MouseLeftButtonDown += (s, e) =>
        {
            if (!Part<Button>("CloseButton").IsMouseOver && e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        };
        Part<Button>("CloseButton").Click += (s, e) => Close();
        Part<Button>("CancelButton").Click += (s, e) => Close();
        Part<Button>("SaveButton").Click += (s, e) => Commit();
        Part<Button>("Previous").Click += (s, e) => Move(-1);
        Part<Button>("Next").Click += (s, e) => Move(1);
        Part<Button>("Restore").Click += (s, e) => line.Text = Cue.Text;
        Part<Button>("ResetLevels").Click += (s, e) =>
        {
            var defaults = new VoiceSettings();
            volume.Value = defaults.Volume;
            speed.Value = defaults.Speed;
        };
        line.TextChanged += (s, e) =>
        {
            if (loading) return;
            draft.Set(Cue, line.Text);
            SyncLabels();
        };
        include.Checked += InclusionChanged;
        include.Unchecked += InclusionChanged;
        volume.Value = draft.Volume;
        speed.Value = draft.Speed;
        volume.ValueChanged += (s, e) => UpdateLevels();
        speed.ValueChanged += (s, e) => UpdateLevels();
        UpdateLevels();
        for (int i = 0; i < positions.Length; i++)
        {
            int tab = i;
            Part<RadioButton>("Tab" + i).Checked += (s, e) => { group = tab; Refresh(); };
        }
        Part<RadioButton>("Tab0").IsChecked = true;
        PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) Commit();
            else if (e.Key == Key.PageDown || e.Key == Key.PageUp) Move(e.Key == Key.PageDown ? 1 : -1);
            else return;
            e.Handled = true;
        };
    }

    void InclusionChanged(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        if (include.IsChecked == true) draft.Skipped.Remove(Cue.Key);
        else if (!draft.Skipped.Contains(Cue.Key)) draft.Skipped.Add(Cue.Key);
        SyncLabels();
    }

    void Move(int direction)
    {
        var count = VoiceCues.Groups[group].Length;
        positions[group] = (positions[group] + count + direction) % count;
        Refresh();
    }

    void Refresh()
    {
        loading = true;
        Part<Image>("Pose").Source = Actions.Preview(Cue.Pose);
        Part<TextBlock>("Scene").Text = Cue.Name;
        Part<TextBlock>("Number").Text = (positions[group] + 1) + " / " + VoiceCues.Groups[group].Length;
        line.Text = draft.Line(Cue);
        line.IsUndoEnabled = false;
        line.IsUndoEnabled = true;
        include.IsChecked = !draft.Skipped.Contains(Cue.Key);
        loading = false;
        SyncLabels();
    }

    void SyncLabels()
    {
        Part<TextBlock>("Count").Text = line.Text.Length + " / " + line.MaxLength;
        Part<Button>("Restore").IsEnabled = line.Text != Cue.Text;
        int selected = VoiceCues.Groups.Sum(tab => tab.Count(c => !draft.Skipped.Contains(c.Key)));
        Part<TextBlock>("Selected").Text = "已选 " + selected + " / " + VoiceCues.Groups.Sum(tab => tab.Length) + " 句";
    }

    void UpdateLevels()
    {
        draft.Volume = (int)Math.Round(volume.Value);
        draft.Speed = (int)Math.Round(speed.Value);
        Part<TextBlock>("VolumeLabel").Text = draft.Volume + "%";
        Part<TextBlock>("SpeedLabel").Text = (draft.Speed / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + "×";
    }

    void Error(string message)
    {
        var notice = Part<TextBlock>("Feedback");
        notice.Text = message;
        notice.Visibility = Visibility.Visible;
    }

    internal bool SaveDraft()
    {
        if (!Part<Button>("SaveButton").IsEnabled) return false;
        if (!draft.Valid())
        {
            for (int g = 0; g < positions.Length; g++)
            {
                int i = Array.FindIndex(VoiceCues.Groups[g], c => string.IsNullOrWhiteSpace(draft.Line(c)) || draft.Line(c).Any(char.IsControl));
                if (i < 0) continue;
                positions[g] = i;
                Part<RadioButton>("Tab" + g).IsChecked = true;
                Refresh();
                line.Focus();
                break;
            }
            Error("台词不能为空。可点“恢复原句”，再关闭这句的配音开关。");
            return false;
        }
        try
        {
            if (store.Save(draft)) return true;
            Error("设置已在其他窗口更改。请重新打开窗口，避免覆盖新内容。");
        }
        catch (Exception) { Error("保存失败，请检查文件是否可写，再试一次。"); }
        return false;
    }

    void Commit()
    {
        if (SaveDraft()) Close();
    }
}

#if VOICE_ONLY
internal static class VoiceEntry
{
    [STAThread]
    public static int Main()
    {
        try
        {
            var app = new Application();
            return app.Run(new VoiceWindow(VoiceStore.DefaultPath, SystemParameters.WorkArea));
        }
        catch (Exception)
        {
            MessageBox.Show("语音设置窗口未能打开，请检查程序文件是否完整。", "霜翎", MessageBoxButton.OK, MessageBoxImage.Warning);
            return 1;
        }
    }
}
#endif
