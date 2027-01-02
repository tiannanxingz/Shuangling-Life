using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Forms = System.Windows.Forms;
using System.Windows.Interop;

public class Prefs
{
    public int Size = 1, Rate = 1, Mode = 0, Last = 18;
    public bool Roam = false;
    public bool Top = true, Effects = true, Gaze = true, ShowTask = true;
    public double X = -30000, Y = -30000;
    static readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shuangling", Edition.PrefsFile);
    public static Prefs Read()
    {
        try
        {
            var p = new JavaScriptSerializer().Deserialize<Prefs>(File.ReadAllText(file));
            if (p != null && p.Size >= 0 && p.Size <= 3 && p.Mode >= 0 && p.Mode <= 2 && p.Rate >= 0 && p.Rate <= 3 && p.Last > 0 && p.Last <= 30)
                return p;
        }
        catch { }
        return new Prefs();
    }
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, new JavaScriptSerializer().Serialize(this));
        }
        catch { }
    }
}

partial class Hero : Window
{
    public static readonly double[] sizes = { .56, .76, .94, 1.15 };
    public static readonly double[] rates = { .75, 1, 1.2, 1.45 };
    public Prefs pref;
    public int id, desired;
    public bool paused;
    public bool testing;
    public int frames, changes;
    public Stopwatch real = Stopwatch.StartNew();
    static readonly Random random = new Random();
    double t, elapsed, previous = -1, deadline, toastUntil;
    bool moving, down, requesting;
    readonly GazeTrack gaze = new GazeTrack();
    readonly MotionClock motionClock = new MotionClock();
    int requestId;
    readonly Image figure = new Image();
    readonly Appendages joints = new Appendages();
    Choreography bridge;
    double bridgeTime, startX, startY, startBreath, endX, endY, poseFrame;
    internal string Stage { get { return bridge?.Label; } }
    SpriteFX fx = new SpriteFX();
    TranslateTransform shift = new TranslateTransform();
    public readonly TaskBanner taskLine = new TaskBanner();
    Grid portrait; StackPanel messages;
    Border toast;
    TextBlock label;
    MotionClip clip, looks;
    MotionSurface surface;
    readonly ScaleTransform breath = new ScaleTransform(1, 1, 144, 302);
    double breathingTime;
    Gallery gallery;
    VoiceWindow voice;
    bool closingWithHost;
    System.Windows.Point pointer;
    Forms.NotifyIcon tray;
    CancellationTokenSource cancel = new CancellationTokenSource();
    public Hero(bool demo = false)
    {
        testing = demo;
        pref = demo ? new Prefs() : Prefs.Read();
        Title = Edition.Product;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        Topmost = pref.Top;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Background = null;
        var canvas = new Canvas { Width = 320, Height = 396 };
        figure.Width = 288;
        figure.Height = 320;
        figure.Stretch = Stretch.Fill;
        figure.RenderTransform = new TransformGroup { Children = { breath, shift } };
        RenderOptions.SetBitmapScalingMode(figure, BitmapScalingMode.HighQuality);
        canvas.Children.Add(figure);
        Canvas.SetLeft(figure, 16);
        Canvas.SetTop(figure, 76);
        fx.Width = 320;
        fx.Height = 396;
        fx.IsHitTestVisible = false;
        canvas.Children.Add(fx);
        var layer = new Grid();
        layer.Children.Add(new Viewbox { Child = canvas, Stretch = Stretch.Uniform });
        var host = new Grid { Margin = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
        portrait = layer;
        layer.VerticalAlignment = VerticalAlignment.Bottom;
        host.Children.Add(layer);
        Content = host;
        label = Ui.Txt("", 12, "#FBF9FF");
        label.TextAlignment = TextAlignment.Center;
        label.LineHeight = 20;
        label.TextWrapping = TextWrapping.Wrap;
        toast = new Border { CornerRadius = new CornerRadius(14), Background = Ui.Brush("#F139314F"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Padding = new Thickness(12, 7, 12, 7), Child = label, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        messages = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center };
        messages.Children.Add(taskLine);
        toast.Margin = new Thickness(0, 4, 0, 0);
        messages.Children.Add(toast);
        host.Children.Add(messages);
        DpiChanged += (s, e) => UpdateDensity(e.NewDpi.DpiScaleX);
        Dimensions();
        var area = SystemParameters.WorkArea;
        Left = pref.X;
        Top = pref.Y;
        if (Left < SystemParameters.VirtualScreenLeft - Width / 2 || Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - Width / 2 || Top < SystemParameters.VirtualScreenTop - Height / 3 || Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - Height * .72)
            Home();
        MouseRightButtonUp += (s, e) => { OpenMenu(); e.Handled = true; };
        WireTouch();
        MouseMove += (s, e) =>
        {
            if (!down || e.LeftButton != MouseButtonState.Pressed)
                return;
            var p = PointToScreen(e.GetPosition(this));
            var delta = p - pointer;
            if (!moving && delta.Length < 5)
                return;
            StopWalk();
            moving = true;
            var dv = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(delta);
            Left += dv.X;
            Top += dv.Y;
            pointer = p;
        };
        LostMouseCapture += (s, e) => down = false;
        MouseWheel += (s, e) => { Resize(Math.Max(0, Math.Min(3, pref.Size + (e.Delta > 0 ? 1 : -1)))); };
        Loaded += (s, e) =>
        {
            if (testing)
                return;
            InitTray();
            KeepVisible();
            TryLook();
            StartLife();
            MonitorTasks();
            CompositionTarget.Rendering += Tick;
            IsVisibleChanged += (s2, e2) => { if (!IsVisible) { StopWalk(); panel?.Close(); click.Stop(); } MonitorTasks(); CompositionTarget.Rendering -= Tick; if (IsVisible) { previous = -1; CompositionTarget.Rendering += Tick; } };
            int start = pref.Mode == 1 ? pref.Last : pref.Mode == 2 ? 4 : life.Period == "深夜" ? 8 : 18;
            Select(start, false);
            Say("霜翎 4.3  ·  双击看状态  ·  " + Edition.Hint, 7);
        };
        Closed += (s, e) => { StopLife(); taskLine.Watch(false); CompositionTarget.Rendering -= Tick; cancel.Cancel(); if (tray != null) { tray.Visible = false; tray.Dispose(); } Save(); };
    }
    public void InitTray()
    {
        var m = new Forms.ContextMenuStrip();
        m.Items.Add("霜翎  ·  动作册", null, (s, e) => OpenMenu());
        m.Items.Add("生命状态  ·  双击霜翎", null, (s, e) => { ShowPet(); OpenLife(); });
        m.Items.Add("语音设置", null, (s, e) => { ShowPet(); OpenVoice(); });
        m.Items.Add("查看 " + Edition.Quota, null, (s, e) => { ShowPet(); Quota(); });
        m.Items.Add("出去走走", null, (s, e) => {
            ShowPet();
            if (!StartWalk()) Say("等空闲时，切到自动作息再一起散步吧。", 3);
        });
        m.Items.Add("暂停 / 继续", null, (s, e) => Pause());
        m.Items.Add("移回主屏", null, (s, e) => { Home(); ShowPet(); Save(); });
        m.Items.Add("隐藏 / 显示", null, (s, e) => { if (IsVisible) Hide(); else ShowPet(); });
        var follow = new Forms.ToolStripMenuItem("跟随 " + FollowLink.Host(Edition.Harness) + " 启停");
        m.Opening += (s, e) => follow.Checked = FollowLink.Target(Edition.Harness) != null;
        follow.Click += (s, e) => ToggleFollow(!follow.Checked);
        m.Items.Add(follow);
        m.Items.Add("退出霜翎", null, (s, e) => Close());
        tray = new Forms.NotifyIcon { Text = Edition.Product + "  ·  右键打开动作册", Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location), ContextMenuStrip = m, Visible = true };
        tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) OpenMenu(); };
    }
    private void ToggleFollow(bool enabled)
    {
        try
        {
            string target = enabled ? Assembly.GetExecutingAssembly().Location : null;
            var chat = Edition.Harness ? FollowLink.Target(false) : target;
            var harness = Edition.Harness ? target : FollowLink.Target(true);
            FollowLink.Set(chat, harness);
            ShowPet();
            Say(enabled ? "已开启跟随，下次登录后仍会生效。" : "已关闭此版本的跟随。", 4);
        }
        catch (Exception) { ShowPet(); Say("无法更改跟随设置，请检查程序路径。", 5); }
    }
    public void HostClosed()
    {
        if (FollowLink.Target(Edition.Harness) == null)
            return;
        if (voice == null) { Close(); return; }
        // Do not discard an unfinished script when the host disappears.
        voice.Owner = null;
        closingWithHost = true;
        Hide();
    }
    public void HostOpened()
    {
        if (!closingWithHost) return;
        closingWithHost = false;
        ShowPet();
        if (voice != null) voice.Owner = this;
    }
    public void Home()
    {
        StopWalk();
        var w = SystemParameters.WorkArea;
        Left = w.Right - Width - 18;
        Top = w.Bottom - Height - 9;
    }
    public void ShowPet()
    {
        if (!IsVisible)
            Show();
        KeepVisible();
    }
    public Rect Monitor()
    {
        if (!IsLoaded)
            return SystemParameters.WorkArea;
        var m = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
        var area = Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
        return new Rect(m.Transform(new Point(area.Left, area.Top)), m.Transform(new Point(area.Right, area.Bottom)));
    }
    public void KeepVisible()
    {
        Rect a = Monitor();
        Left = Math.Max(a.Left, Math.Min(Left, a.Right - Width));
        Top = Math.Max(a.Top, Math.Min(Top, a.Bottom - Height));
    }
    public void MonitorTasks()
    {
        if (!pref.ShowTask || !IsVisible)
        {
            tasks = new TaskRhythm();
            SyncFocus(false);
        }
        taskLine.Watch(!testing && pref.ShowTask && IsVisible);
    }
    bool CompactAt(double dpi) { return sizes[pref.Size] * dpi < .72; }
    void UpdateDensity(double dpi)
    {
        if (surface == null) return;
        surface.SetCompact(CompactAt(dpi));
        figure.Source = surface.Image;
    }
    void Dimensions()
    {
        double k = sizes[pref.Size];
        UpdateDensity(VisualTreeHelper.GetDpi(this).DpiScaleX);
        portrait.Width = 320 * k;
        portrait.Height = 396 * k;
        Width = ((Grid)Content).Width = Math.Max(316, portrait.Width);
        Height = ((Grid)Content).Height = portrait.Height + Math.Max(54, 134 - 68 * k);
        PositionCaption();
    }
    private void PositionCaption()
    {
        // Reserve space above the highest point of the animation, including the hop.
        int height = id == 8 ? 180 : id == 6 ? 237 : id == 11 ? 233 : id == 12 ? 230 : id == 24 ? 225 : id == 17 ? 301 : id == 27 ? 280 : 273;
        if (bridge != null) height = Math.Max(276, height);
        messages.Margin = new Thickness(0, 0, 0, (height + 17) * sizes[pref.Size] + 8);
    }
    public void Resize(int size)
    {
        StopWalk();
        double x = Left + Width / 2, y = Top + Height;
        pref.Size = size;
        Dimensions();
        Left = x - Width / 2;
        Top = y - Height;
        KeepVisible();
        Save();
    }
    public void Save()
    {
        if (testing)
            return;
        pref.X = trip == null ? Left : trip.Home;
        pref.Y = Top;
        pref.Save();
    }
    public void Say(string s, double seconds = 2.7)
    {
        label.Text = s;
        toast.Visibility = Visibility.Visible;
        toast.Opacity = 1;
        toastUntil = real.Elapsed.TotalSeconds + seconds;
    }
    public async void Quota()
    {
        if (requesting)
            return;
        requesting = true;
        Say("正在查询 " + Edition.Quota + "…", 18);
        try
        {
            string result = await Task.Run(() => Usage.Read());
            quotaUntil = real.Elapsed.TotalSeconds + 14;
            Say(result, 14);
        }
        catch { Say(Edition.NoQuota, 6); }
        finally { requesting = false; }
    }
    public void OpenVoice()
    {
        if (voice != null) { voice.Activate(); return; }
        if (gallery != null && gallery.IsVisible)
            gallery.Close();
        var area = Monitor();
        panel?.Close();
        voice = new VoiceWindow(VoiceStore.DefaultPath, area);
        voice.Owner = this;
        voice.Closed += (s, e) => { voice = null; if (closingWithHost) Close(); };
        voice.Show();
        voice.Activate();
    }

    public void OpenMenu()
    {
        ShowPet();
        if (voice != null) { voice.Activate(); return; }
        if (gallery != null && gallery.IsVisible)
        {
            gallery.Activate();
            return;
        }
        gallery = new Gallery(this);
        gallery.Owner = this;
        gallery.Show();
        gallery.Activate();
    }
    public void Pause()
    {
        paused = !paused;
        if (!paused)
            previous = -1;
        SyncFocus(false);
        RenderLife();
        Say(paused ? "已暂停" : "继续陪你。", 1.5);
        Refresh();
    }
    public void Play(int n)
    {
        ResetActivity();
        pref.Mode = 1;
        pref.Last = n;
        paused = false;
        Select(n, true);
        Save();
    }
    public void Mode(int n)
    {
        ResetActivity();
        pref.Mode = n;
        if (n == 0) focus = tasks.State;
        paused = false;
        int next = n == 0 ? Automatic() : n == 1 ? (desired > 0 ? desired : 18) : 4;
        if (n == 1)
            pref.Last = next;
        Select(next, false);
        Save();
    }
    public void Refresh()
    {
        if (gallery != null && gallery.IsVisible)
            gallery.Refresh();
    }
    public async void Select(int n, bool talk, Bookmark resume = null, bool stroke = false)
    {
        int key = ++requestId;
        cancel.Cancel();
        cancel.Dispose();
        cancel = new CancellationTokenSource();
        var token = cancel.Token;
        desired = n;
        Refresh();
        try
        {
            var old = id;
            var current = clip;
            var plan = Choreography.Plan(old, n, stroke, bridge != null);
            Choreography path = null;
            var fresh = await Task.Run(() =>
            {
                var loaded = old == n && current != null ? current : new MotionClip(n, token);
                if (old != 0) path = new Choreography(plan, token);
                return loaded;
            }, token);
            if (token.IsCancellationRequested || requestId != key) return;
            // Snapshot at handoff, not when loading began. A newer request can
            // replace a transition even in the middle of a seated gesture.
            var sourceAnchor = bridge?.Head ?? Choreography.Anchor.For(old, poseFrame);
            var outgoing = surface?.Current;
            startX = shift.X;
            startY = shift.Y;
            startBreath = breath.ScaleY;
            bridge = path;
            bridgeTime = 0;
            clip = fresh;
            id = n;
            PositionCaption();
            t = resume?.Time ?? 0;
            elapsed = resume?.Elapsed ?? 0;
            if (resume == null && pref.Mode == 0 && focus == WorkState.Free && !reacting)
                life?.Begin(n);
            previous = -1;
            gaze.Reset();
            surface = new MotionSurface(CompactAt(VisualTreeHelper.GetDpi(this).DpiScaleX));
            poseFrame = clip.Position(t);
            surface.Present(clip, poseFrame);
            joints.Begin(id);
            if (bridge != null)
            {
                bridge.Connect(outgoing, sourceAnchor, n, surface.Current, poseFrame);
                surface.ShowFrame(outgoing);
                var endShift = new TranslateTransform();
                Move(n, t, Actions.Length(n), poseFrame, endShift, fx, false);
                endX = endShift.X;
                endY = endShift.Y;
            }
            figure.Source = surface.Image;
            deadline = pref.Mode == 2 ? Actions.Length(n) * Math.Ceiling(3.5 / Actions.Length(n)) : n == 8 ? 55 : n == 18 ? 4.3 : random.Next(13, 26);
            if (pref.Mode == 0 && (id == 7 || id == 4 || id == 12))
                deadline = Actions.Length(id);
            if (resume != null) deadline = resume.Deadline;
            RenderLife();
            if (talk && !requesting && real.Elapsed.TotalSeconds >= quotaUntil)
                Say(VoiceCues.ActionLines[n]);
            Refresh();
        }
        catch (OperationCanceledException) { }
        catch (Exception) { if (!token.IsCancellationRequested) { StopWalk(); desired = id; Say("这套动作没有加载成功，请重新选择。"); } }
    }
    public void Tick(object sender, EventArgs args)
    {
        double now = real.Elapsed.TotalSeconds;
        if (toast.Visibility == Visibility.Visible)
        {
            if (now >= toastUntil)
                toast.Visibility = Visibility.Collapsed;
            else
                toast.Opacity = Math.Min(1, 4 * (toastUntil - now));
        }
        double dt = previous < 0 ? 0 : Math.Min(.08, now - previous);
        if (previous < 0) motionClock.Reset();
        previous = now;
        if (clip == null || !IsVisible)
            return;
        if (paused) return;
        // Spread the motion after a missed refresh over subsequent frames.
        // Never try to catch up an entire stall in a single presentation.
        double advance = motionClock.Advance(dt);
        if (bridge != null)
        {
            frames++;
            AdvanceBridge(advance * rates[pref.Rate]);
            return;
        }
        t += advance * rates[pref.Rate];
        breathingTime += advance;
        elapsed += dt;
        frames++;
        StepActivity();
        double duration = Actions.Length(id);
        double f = clip.Position(t);
        var source = clip;
        double sample = f;
        if (id == 30 && pref.Gaze && looks != null && !moving)
        {
            Point pos = Mouse.GetPosition(this);
            double x = pos.X - Width * .5, y = pos.Y - (Height - portrait.Height * .5), d = Math.Sqrt(x * x + y * y);
            if (d > portrait.Width * .23 && d < portrait.Width * 2.4)
            {
                double target = (Math.Atan2(x, -y) * 8 / Math.PI + 16) % 16;
                source = looks;
                sample = gaze.Aim(target, advance);
            }
            else
                gaze.Reset();
        }
        poseFrame = f;
        joints.Advance(advance, source == looks ? Math.Sin(sample * Math.PI / 8) : 0);
        if (source == looks) sample = MotionClip.LookFrame(sample, source.Pixels.Length);
        if (surface.Present(source, sample, source == looks ? null : joints)) changes++;
        // Keep the feet grounded during rests. The breath is independent of the
        // clip loop and playback rate, with a longer exhale when asleep.
        bool asleep = id == 6 || id == 8;
        double phase = breathingTime * (asleep ? 1.42 : 1.89);
        double amplitude = asleep ? .009 : id == 27 || id == 25 || id == 17 ? .001 : .0045;
        breath.ScaleY = 1 + amplitude * (Math.Sin(phase) + .13 * Math.Sin(phase * 2));
        Move(id, t, duration, f, shift, fx, pref.Effects);
    }
    void AdvanceBridge(double step)
    {
        if (paused) return;
        string last = bridge.Label;
        bridgeTime += step;
        surface.ShowFrame(bridge.Draw(bridgeTime));
        changes++;
        double progress = bridge.Progress;
        double early = 1 - Choreography.Ease(progress * 2);
        double late = Choreography.Ease(progress * 2 - 1);
        shift.X = startX * early + endX * late;
        shift.Y = startY * early + endY * late;
        breath.ScaleY = 1 + (startBreath - 1) * early;
        if (bridgeTime >= bridge.Length)
        {
            bridge = null;
            PositionCaption();
        }
        if (last != Stage)
        {
            Refresh();
            RenderLife();
        }
    }
    public static void Move(int id, double t, double duration, double f, TranslateTransform shift, SpriteFX fx, bool particles)
    {
        double p = t % duration / duration, angle = p * Math.PI * 2;
        shift.X = 0;
        shift.Y = 0;
        if (id == 17)
        {
            double u = Math.Max(0, Math.Min(1, (t % duration - .63) / .64));
            shift.Y = -43 * 4 * u * (1 - u);
        }
        if (id == 27)
        {
            shift.Y = -20 + 12 * Math.Sin(angle - .85);
            shift.X = 5 * Math.Sin(t * 2.4);
        }
        if (id == 10)
        {
            shift.Y = -4 * Math.Pow(Math.Sin(angle), 2);
            shift.X = 6 * Math.Sin(t * 2.8);
        }
        if (id == 25)
        {
            shift.X = 10 * Math.Sin(angle);
            shift.Y = -3 * Math.Pow(Math.Sin(angle), 2);
        }
        if (id == 23)
            shift.Y = -3 * Math.Pow(Math.Sin(3 * angle), 2);
        if (id == 26)
            shift.Y = -5 * Math.Pow(f / 120, 2);
        fx.Render(particles ? id : 0, t, angle, f, shift.X, shift.Y);
    }
    public void TryLook()
    {
        if (looks == null)
            looks = new MotionClip(31, CancellationToken.None);
    }
}
