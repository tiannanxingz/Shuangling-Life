using System;
using System.Collections.Generic;
using System.Threading;

// Short excerpts of Shuangling's own clips. Only the destination is a real
// activity: the connecting gestures never grant a meal, a nap or a task.
internal sealed class Choreography
{
    internal struct Cue
    {
        internal int Id, Start, End;
        internal double Seconds;
        internal string Label;
        internal Cue(int id, int start, int end, double seconds, string label)
        {
            Id = id; Start = start; End = end; Seconds = seconds; Label = label;
        }
    }

    internal static List<Cue> Plan(int from, int to, bool stroke, bool interrupted)
    {
        var cues = new List<Cue>();
        if (interrupted || from == 0 || from == to) return cues;
        if (from == 11 && to != 12)
        {
            if (stroke) cues.Add(new Cue(11, 96, 120, .19, "抬头"));
            cues.Add(new Cue(12, 0, 72, .48, "合上电脑"));
        }
        if (from == 8 && to != 6)
            cues.Add(new Cue(6, 72, 0, .64, "慢慢坐起"));
        if (to == 11 && from != 12)
            cues.Add(new Cue(12, 72, 0, .41, "打开电脑"));
        if (to == 7 || (to == 8 && from != 6 && from != 7))
        {
            cues.Add(new Cue(4, 48, 120, .52, "伸懒腰"));
            cues.Add(new Cue(4, 120, 48, .43, "放下手臂"));
            if (to == 8) cues.Add(new Cue(7, 0, 72, .6, "抱好月亮"));
        }
        if (to == 8 && from != 6)
            cues.Add(new Cue(6, 48, 72, .54, "蜷起尾巴"));
        if (stroke && from != 11 && from != 6 && from != 8)
            cues.Add(new Cue(30, 24, 72, .29, "轻轻眨眼"));
        return cues;
    }

    // Sparse, read-only clips are shared across transitions. Full motion
    // sequences are still used for the 29 selectable actions and idle.
    const int Stride = 3;
    // Only two recent excerpts stay warm after a transition. The active
    // timeline owns its arrays, so eviction never invalidates a live frame.
    static readonly Dictionary<int,int[][]> bank = new Dictionary<int,int[][]>();
    static readonly List<int> recent = new List<int>(2);
    static int[][] Excerpt(int id, CancellationToken token)
    {
        lock (bank)
        {
            if (bank.TryGetValue(id, out var hit))
            {
                recent.Remove(id);
                recent.Add(id);
                return hit;
            }
        }
        var strip = Actions.LoadPixels(id, token, Stride);
        lock (bank)
        {
            token.ThrowIfCancellationRequested();
            recent.Remove(id);
            if (recent.Count == 2)
            {
                bank.Remove(recent[0]);
                recent.RemoveAt(0);
            }
            recent.Add(id);
            bank[id] = strip;
        }
        return strip;
    }
    readonly Dictionary<int,int[][]> strips = new Dictionary<int,int[][]>();
    readonly List<Cue> cues;
    readonly int[] temp = new int[MotionClip.Width * MotionClip.Height];
    readonly int[] output = new int[MotionClip.Width * MotionClip.Height];
    readonly int[] firstLayer = new int[MotionClip.Width * MotionClip.Height];
    readonly int[] secondLayer = new int[MotionClip.Width * MotionClip.Height];
    readonly List<Beat> timeline = new List<Beat>();
    internal double Length { get; private set; }
    internal string Label { get; private set; }
    internal Anchor Head { get; private set; }
    internal double Progress { get; private set; }

    sealed class Beat
    {
        internal Cue Cue;
        internal double Begin, Duration;
        internal int[] A, B;
        internal Anchor From, To;
    }
    internal Choreography(List<Cue> plan, CancellationToken token)
    {
        cues = plan;
        foreach (var cue in cues)
            if (!strips.ContainsKey(cue.Id)) strips[cue.Id] = Excerpt(cue.Id, token);
    }

    // Foot contact is fixed at y=302. Head centres are measured in the
    // original 288x320 drawings, before the desktop scale and flight offsets.
    internal struct Anchor
    {
        internal double X, Y, Radius;
        internal Anchor(double x, double y, double radius = 75) { X = x; Y = y; Radius = radius; }
        internal static Anchor For(int id, double frame)
        {
            switch (id)
            {
                case 6: return new Anchor(140 - 14 * frame / 72, 147 + 34 * frame / 72);
                case 8: return new Anchor(103, 231);
                case 11: return new Anchor(142, 135, 68);
                case 12: return new Anchor(142, 135, 65);
                case 24: return new Anchor(143, 145, 67);
                case 27: return new Anchor(144, 117, 65);
                case 17: return new Anchor(144, 117, 69);
                case 15: return new Anchor(139, 108, 78);
                case 7: return new Anchor(143 - 24 * frame / 72, 105 + 14 * frame / 72);
                default: return new Anchor(143, 105);
            }
        }
    }
    int[] At(int id, int index) { return strips[id][index / Stride]; }
    void Join(int[] a, Anchor from, int[] b, Anchor to, int id, string label)
    {
        double distance = Math.Sqrt((from.X-to.X)*(from.X-to.X) + (from.Y-to.Y)*(from.Y-to.Y));
        double duration = Math.Min(.58, .17 + distance * .0064);
        timeline.Add(new Beat { A = a, B = b, From = from, To = to, Begin = Length,
            Duration = duration, Cue = new Cue(id, 0, 0, duration, label) });
        Length += duration;
    }
    internal void Connect(int[] previous, Anchor from, int to, int[] next, double frame)
    {
        Head = from;
        foreach (var c in cues)
        {
            var start = Anchor.For(c.Id, c.Start);
            if (!ReferenceEquals(previous, At(c.Id, c.Start)))
                Join(previous, from, At(c.Id, c.Start), start, c.Id, c.Label);
            from = Anchor.For(c.Id, c.End);
            previous = At(c.Id, c.End);
            timeline.Add(new Beat { Cue = c, Begin = Length, Duration = c.Seconds, From = start, To = from });
            Length += c.Seconds;
        }
        var end = Anchor.For(to, frame);
        string finish = from.Y - end.Y > 16 ? "起身" : to == 8 ? "躺好" :
            end.Y - from.Y > 16 ? "坐下" : "换个姿势";
        Join(previous, from, next, end, to, finish);
        Label = timeline[0].Cue.Label;
    }

    internal static double Ease(double x)
    {
        x = Math.Max(0, Math.Min(1, x));
        return x * x * (3 - 2 * x);
    }
    internal int[] Draw(double time)
    {
        Progress = Math.Min(1, Math.Max(0, time / Length));
        int i = 0;
        while (i + 1 < timeline.Count && time >= timeline[i + 1].Begin) ++i;
        var beat = timeline[i];
        double u = Ease((time - beat.Begin) / beat.Duration);
        var c = beat.Cue;
        Label = c.Label;
        Head = new Anchor(beat.From.X + (beat.To.X - beat.From.X) * u, beat.From.Y + (beat.To.Y - beat.From.Y) * u,
            beat.From.Radius + (beat.To.Radius - beat.From.Radius) * u);
        if (beat.A == null)
        {
            double index = (c.Start + (c.End - c.Start) * u) / Stride;
            return MotionSurface.Sample(strips[c.Id], index, temp);
        }
        if (u == 0) return beat.A;
        if (u == 1) return beat.B;
        // Transfer the weight onto the legs before rising, then settle.
        double lift = beat.From.Y - beat.To.Y;
        var raised = Head;
        raised.Y += Math.Min(3, Math.Abs(lift) * .1) * Math.Sin(2*Math.PI*u) * Math.Sign(lift);
        Head = raised;
        // Register both drawings to the same head and feet. Use a single
        // premultiplied layer, so opaque features stay opaque at the join.
        if (u < .84) Stance.Place(beat.A, firstLayer, beat.From, Head);
        if (u > .16) Stance.Place(beat.B, secondLayer, beat.To, Head);
        if (u <= .16) return firstLayer;
        if (u >= .84) return secondLayer;
        Stance.Transfer(firstLayer, secondLayer, output, Head.Y, u);
        return output;
    }
}
