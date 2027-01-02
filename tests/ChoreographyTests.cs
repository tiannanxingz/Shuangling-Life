using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

partial class Hero
{
    void FinishGesture()
    {
        if (bridge == null) return;
        var expected = MotionSurface.Sample(clip.Pixels, clip.Position(t), new int[MotionClip.Width * MotionClip.Height]);
        double initial = t;
        AdvanceBridge(bridge.Length + .01);
        LifeTests.Check(bridge == null && t == initial && surface.Current.SequenceEqual(expected),
            "gesture arrives at the exact playback frame");
    }
    internal async Task CheckTransitions()
    {
        life = new Companion(DateTime.UtcNow);
        Play(11);
        await LoadedPose(11);
        FinishGesture();
        var a = surface.Current;
        Play(15);
        await LoadedPose(15);
        LifeTests.Check(bridge != null && bridge.Label == "合上电脑" && surface.Current == a, "desktop handoff");
        AdvanceBridge(.37);
        var held = (int[])surface.Current.Clone();
        Pause();
        foreach (int size in new[] { 0, 1, 2, 3, 0, 1 })
        {
            Resize(size);
            UpdateDensity(1);
            LifeTests.Check(surface.Image.PixelWidth == (size == 0 ? 216 : 432), "size-aware detail");
            UpdateDensity(1.5);
            LifeTests.Check(surface.Image.PixelWidth == 432, "DPI-aware detail");
            LifeTests.Check(held.SequenceEqual(surface.Current), "resize preserves transition frame");
        }
        AdvanceBridge(.2);
        LifeTests.Check(held.SequenceEqual(surface.Current), "pause during handoff");
        Pause();
        Play(8);
        await LoadedPose(8);
        LifeTests.Check(held.SequenceEqual(surface.Current), "redirect during handoff");
        FinishGesture();
        Play(7);
        Play(8);
        Play(11);
        await LoadedPose(11);
        FinishGesture();
        LifeTests.Check(id == desired && id == 11, "latest request wins");
        nextTouch = 0;
        t = .515;
        Interact(Touch.Pet);
        await LoadedPose(desired);
        LifeTests.Check(Stage == "抬头", "acknowledge stroke");
        FinishGesture();
        t = 15;
        StepActivity();
        await LoadedPose(11);
        LifeTests.Check(Stage == "打开电脑", "open laptop when returning");
        FinishGesture();
        LifeTests.Check(t == .515 && pref.Mode == 1, "bookmark preserved");
        pref.Mode = 0;
        trip = new Outing(20, 0, 520, 200, 0);
        FollowTasks(new[] { LifeTests.Item("进行中", 55) });
        LifeTests.Check(trip == null && desired == 11, "new task cancels walk");
        pref.Mode = 1;
        ResetActivity();
        Play(6);
        await LoadedPose(6);
        FinishGesture();
        Play(7);
        await LoadedPose(7);
        FinishGesture();
        Play(8);
        await LoadedPose(8);
        LifeTests.Check(Stage == "蜷起尾巴", "settle before sleep");
        FinishGesture();
        Play(4);
        await LoadedPose(4);
        LifeTests.Check(Stage == "慢慢坐起", "sit up before waking");
        FinishGesture();
        Console.WriteLine("Work, bedtime, touch, interruption, pause, return and roaming passed.");
    }
}
static class ChoreographyTests
{
    internal static void Run()
    {
        LifeTests.Check(!new Prefs().Roam, "stay put by default");
        foreach (double x in new double[] { -1660, -1200, -751, -332 })
            foreach (int nap in new[] { 0, 6, 8 })
            {
                var walk = new Outing(x, -1660, -332, 275, nap);
                for (int leg = 0; leg < 3; leg++)
                {
                    walk.Leg = leg;
                    for (int k = 0; k <= 120; k++)
                    {
                        var pos = walk.Position(walk.Duration*k/120);
                        LifeTests.Check(pos >= -1660 && pos <= -332 && Math.Abs(pos - x) <= 275, "monitor bounds");
                    }
                }
                LifeTests.Check(walk.Position(walk.Duration) == x, "round trip");
            }
        for (int i = 1; i <= 30; i++)
            for (int j = 1; j <= 30; j++)
            {
                var plan = Choreography.Plan(i, j, false, false);
                foreach(var cue in plan)
                    LifeTests.Check(cue.Start % 3 == 0 && cue.End % 3 == 0 && cue.Seconds > 0, "cue bounds");
                LifeTests.Check(Choreography.Plan(i,j,false,true).Count == 0, "no stacked interruption");
            }
        int[] ids = { 11,15,11,19,30,7,8,4,6,8 };
        int[] a = null;
        var body = new Appendages();
        for (int k = 0; k < ids.Length; k++)
        {
            int id = ids[k];
            var frames = Actions.LoadPixels(id, CancellationToken.None, 24);
            int[] b = frames[0];
            body.Begin(id);
            if (body.Active)
            {
                for (int i = 0; i < 40; ++i) body.Advance(.016, .3);
                var moving = body.Apply(b);
                LifeTests.Check(!moving.SequenceEqual(b), "secondary motion");
                for (int y = MotionClip.Pixel(65); y <= MotionClip.Pixel(140); y++)
                    for (int x = MotionClip.Pixel(105); x < MotionClip.Pixel(180); x++)
                        LifeTests.Check(moving[y*MotionClip.Width+x] == b[y*MotionClip.Width+x], "face stays still");
            }
            if (k > 0)
            {
                int prev = ids[k - 1];
                var transition = new Choreography(Choreography.Plan(prev,id,id == 19,false), CancellationToken.None);
                transition.Connect(a,Choreography.Anchor.For(prev,0),id,b,0);
                LifeTests.Check(transition.Draw(0).SequenceEqual(a), "first");
                for (int step = 1; step <= 48; step++)
                {
                    int[] pixels = transition.Draw(transition.Length * step / 48);
                    int filled = 0;
                    for (int i = 0; i < pixels.Length; i+=7)
                    {
                        int rgb = pixels[i], alpha = rgb >>> 24;
                        if (alpha > 240) filled++;
                        if ((rgb & 255) > alpha || ((rgb>>8)&255) > alpha || ((rgb>>16)&255) > alpha)
                            throw new Exception("invalid premultiplied color");
                    }
                    LifeTests.Check(filled > 1200, "no transparent flash");
                }
                LifeTests.Check(transition.Draw(transition.Length + .01).SequenceEqual(b), "last");
            }
            a = b;
        }
    }
}
