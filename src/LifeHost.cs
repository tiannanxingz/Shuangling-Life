using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using System.IO;
using Forms = System.Windows.Forms;

partial class Hero
{
    internal sealed class Bookmark
    {
        public int Pose;
        public double Time, Elapsed, Deadline;
        public DateTime Stamp;
    }

    internal Companion life;
    internal LifeWindow panel;
    internal TaskRhythm tasks = new TaskRhythm();
    readonly HeadStroke stroke = new HeadStroke();
    readonly DispatcherTimer beat = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer click = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Forms.SystemInformation.DoubleClickTime) };
    bool doubleClick, reacting, saved = true;
    int pendingResume;
    Bookmark beforeTouch, beforeWork;
    WorkState focus;
    double nextTouch, nextSave, quotaUntil;
    string reply;
    Point lastClick;

    void StartLife()
    {
        var name = Edition.Harness ? "companion-harness.json" : "companion-chatgpt.json";
        life = new Companion(DateTime.UtcNow, Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "Shuangling", name));
        taskLine.Sampled += FollowTasks;
        beat.Tick += (s, e) =>
        {
            life.Advance(DateTime.UtcNow, id, paused || !IsVisible);
            if (real.Elapsed.TotalSeconds >= nextSave) StoreLife();
            RenderLife();
        };
        beat.Start();
        StoreLife();
    }
    void StoreLife()
    {
        if (life == null || testing) return;
        saved = life.Save();
        nextSave = real.Elapsed.TotalSeconds + 60;
    }
    void StopLife()
    {
        beat.Stop();
        click.Stop();
        taskLine.Sampled -= FollowTasks;
        StoreLife();
    }
    void WireTouch()
    {
        click.Tick += (s, e) => { click.Stop(); if (IsVisible) Quota(); };
        MouseLeftButtonDown += (s, e) =>
        {
            if (e.ChangedButton != MouseButton.Left) return;
            pointer = PointToScreen(e.GetPosition(this));
            var d = pointer - lastClick;
            var zone = Forms.SystemInformation.DoubleClickSize;
            doubleClick = click.IsEnabled && (e.ClickCount == 2 ||
                (Math.Abs(d.X) <= zone.Width && Math.Abs(d.Y) <= zone.Height));
            click.Stop();
            stroke.Reset();
            moving = false;
            down = true;
            CaptureMouse();
        };
        MouseLeftButtonUp += (s, e) =>
        {
            if (!down) return;
            down = false;
            ReleaseMouseCapture();
            if (moving) { moving = false; KeepVisible(); Save(); }
            else if (doubleClick) OpenLife();
            else { lastClick = pointer; click.Start(); }
        };
        MouseLeave += (s, e) => stroke.Reset();
        MouseMove += (s, e) =>
        {
            if (down || paused || testing || e.LeftButton != MouseButtonState.Released ||
                e.RightButton != MouseButtonState.Released || click.IsEnabled || life == null || id <= 0) return;
            var p = e.GetPosition(this);
            double k = sizes[pref.Size];
            double x = 160 + (p.X - Width * .5) / k - shift.X;
            double y = 396 + (p.Y - Height) / k - shift.Y;
            var head = bridge?.Head ?? Choreography.Anchor.For(id, poseFrame);
            if (stroke.Track(x, y, 16 + head.X, 43 + head.Y, real.Elapsed.TotalSeconds)) Interact(Touch.Pet);
        };
    }
    public void OpenLife()
    {
        if (life == null) return;
        click.Stop();
        if (voice != null) { voice.Activate(); return; }
        if (gallery != null && gallery.IsVisible) gallery.Close();
        if (panel != null) { panel.Activate(); return; }
        var area = Monitor();
        panel = new LifeWindow(area, Interact) { Owner = this };
        panel.Closed += (s, e) => panel = null;
        RenderLife();
        panel.Place(area, Left, Top, Width, Height);
        panel.Show();
        panel.Activate();
    }
    void RenderLife()
    {
        if (panel == null || life == null) return;
        int pose = id == 0 ? 18 : id;
        string line = paused ? "动作已暂停，在动作册里点「继续」就好。" :
            reacting ? reply : focus == WorkState.Waiting ? "等你回应的时候，我先在这里想一想。" : life.Thought(pose);
        panel.Draw(life, pose, line, paused, saved, focus, figure.Source, real.Elapsed.TotalSeconds >= nextTouch);
        if (!paused && Stage != null)
            panel.Part<System.Windows.Controls.TextBlock>("Activity").Text = Stage;
    }
    Bookmark Remember()
    {
        pendingResume = desired;
        if (id <= 0 || desired != id) return null;
        return new Bookmark { Pose = id, Time = t, Elapsed = elapsed, Deadline = deadline, Stamp = DateTime.UtcNow };
    }
    void ResetActivity()
    {
        StopWalk();
        focus = WorkState.Free;
        beforeTouch = beforeWork = null;
        reacting = false;
    }
    int Automatic()
    {
        if (focus == WorkState.Waiting) return 16;
        if (focus == WorkState.Busy)
            return id == 11 ? random.Next(14, 16) : 11;
        return life == null ? 30 : life.Decide(id);
    }
    void Resume(Bookmark mark)
    {
        if (mark != null && (pref.Mode != 0 || (DateTime.UtcNow - mark.Stamp).TotalMinutes < 15))
            Select(mark.Pose, false, mark);
        else Select(pref.Mode == 1 ? pref.Last : pref.Mode == 2 ? (pendingResume > 0 ? pendingResume : 4) : Automatic(), false);
    }
    internal void Interact(Touch kind)
    {
        double now = real.Elapsed.TotalSeconds;
        if (paused || life == null || now < nextTouch) return;
        life.Advance(DateTime.UtcNow, id);
        int pose = life.Interact(kind, out string line);
        nextTouch = now + 2.3;
        if (trip != null) { StopWalk(); beforeTouch = null; }
        else if (!reacting) beforeTouch = Remember();
        React(pose, line, kind == Touch.Pet);
        StoreLife();
        RenderLife();
    }
    void React(int pose, string line, bool stroke = false)
    {
        reacting = true;
        reply = line;
        if (!requesting && real.Elapsed.TotalSeconds >= quotaUntil) Say(line, 3.3);
        Select(pose, false, null, stroke);
    }
    internal void FollowTasks(TaskFeed.Item[] sample)
    {
        bool success = tasks.Observe(sample);
        if (paused || pref.Mode != 0 || !IsVisible && !testing) return;
        SyncFocus(success);
    }
    void SyncFocus(bool success)
    {
        if (tasks.State == focus || pref.Mode != 0 || paused) return;
        var last = focus;
        focus = tasks.State;
        if (focus == WorkState.Free)
        {
            var back = beforeWork;
            beforeWork = null;
            if (success)
            {
                beforeTouch = back;
                React(17, "完成啦！送你一朵小雪花。");
            }
            else if (reacting) beforeTouch = back;
            else Resume(back);
        }
        else
        {
            if (trip != null) { StopWalk(); beforeWork = null; }
            else if (last == WorkState.Free) beforeWork = reacting ? beforeTouch : Remember();
            if (reacting) beforeTouch = null;
            else Select(focus == WorkState.Waiting ? 16 : 11, false);
        }
        RenderLife();
    }
    void StepActivity()
    {
        if (desired != id) return;
        if (reacting)
        {
            if (t < Actions.Length(id) * Math.Ceiling(3.6 / Actions.Length(id))) return;
            reacting = false;
            var mark = beforeTouch;
            beforeTouch = null;
            Resume(mark);
            return;
        }
        if (trip != null) { StepWalk(); return; }
        if (pref.Roam && pref.Mode == 0 && focus == WorkState.Free && real.Elapsed.TotalSeconds >= nextTrip && StartWalk()) return;
        // A greeting, sign-off or goodnight finishes at the peak pose.
        // Going through the reverse half would open the laptop or eyes again.
        bool oneShot = pref.Mode == 0 && (id == 4 || id == 7 || id == 12);
        if (pref.Mode == 1 || (oneShot ? t < deadline * .5 : pref.Mode == 2 ? t < deadline : elapsed < deadline)) return;
        int next = pref.Mode == 0 ? Automatic() : Actions.Order[(Array.IndexOf(Actions.Order, id) + 1) % Actions.Order.Length];
        if (pref.Roam && pref.Mode == 0 && id != 7 && next != id && (next == 6 || next == 8) && StartWalk(next)) return;
        if (next == id) elapsed = 0; // Keep long breathing and sleep loops continuous.
        else Select(next, false);
    }
}
