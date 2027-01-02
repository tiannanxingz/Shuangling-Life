using System;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Frames are already premultiplied. Keep one compact CPU copy per pose, never
// one WPF texture per pose. All decoding and motion analysis run off the UI thread.
internal sealed class MotionClip
{
    public const int Width = Actions.FrameWidth, Height = Actions.FrameHeight;
    internal const double Density = Width / 288.0;
    internal static int Pixel(double position) { return (int)Math.Round(position * Density); }
    internal static double LookFrame(double direction, int count) { return direction * count / 16.0; }
    internal readonly int[][] Pixels;
    internal readonly double[] Travel;
    readonly double[] start, end, time, velocity;
    readonly double length;

    internal MotionClip(int id, CancellationToken token)
    {
        Pixels = Actions.LoadPixels(id, token);
        if (id == 31) return; // Circular set of gaze directions, not a time sequence.
        var p = Actions.Paths[id];
        length = Actions.Length(id);
        Travel = new double[Pixels.Length];
        for (int i = 1; i < Pixels.Length; ++i)
        {
            token.ThrowIfCancellationRequested();
            Travel[i] = Distance(Pixels[i - 1], Pixels[i]);
        }
        // The amount of visible change is uneven in a strip, particularly at
        // original pose boundaries. Allocate more time to the longer steps.
        double mean = 0;
        foreach (double d in Travel) mean += d;
        mean = Math.Max(.001, mean / (Travel.Length - 1));
        for (int i = 1; i < Travel.Length; i++)
            Travel[i] = Travel[i - 1] + .9 * Travel[i] + .1 * mean;

        int n = p.Length / 2;
        start = new double[n];
        end = new double[n];
        time = new double[n];
        velocity = new double[n];
        double total = 0, travel = 0;
        for (int j = 0; j < n; ++j)
        {
            start[j] = j == 0 ? 0 : end[j - 1];
            end[j] = Travel[(int)p[2 * j]];
            travel += Math.Abs(end[j] - start[j]);
        }
        for (int j = 0; j < n; ++j)
        {
            double dt = p[2 * j + 1];
            double speed = Math.Abs(end[j] - start[j]) / dt;
            // Retain the authored rhythm, especially the jump and the blink.
            double factor = speed == 0 ? .32 : id == 17 || id == 30 ? 1 :
                Math.Min(1.55, Math.Max(.68, Math.Pow(speed * length / travel, .48)));
            total += time[j] = dt * factor;
        }
        for (int j = 0; j < n; ++j) time[j] *= length / total;
        // Cubic interpolation with shared velocities. Only come to rest for
        // intentional holds or reversals, not at every intermediate drawing.
        for (int j = 0; j < n; ++j)
        {
            int prev = (j + n - 1) % n;
            double a = (end[prev] - start[prev]) / time[prev];
            double b = (end[j] - start[j]) / time[j];
            velocity[j] = a * b <= 0 ? 0 : 2 * a * b / (a + b);
        }
    }

    static double Distance(int[] a, int[] b)
    {
        long diff = 0;
        for (int y = 0; y < Height; y += 2)
            for (int k = y * Width; k < (y + 1) * Width; k += 2)
            {
                int x = a[k], z = b[k];
                if (x == z) continue;
                diff += Math.Abs((x & 255) - (z & 255)) + Math.Abs(((x >> 8) & 255) - ((z >> 8) & 255))
                    + Math.Abs(((x >> 16) & 255) - ((z >> 16) & 255)) + Math.Abs((x >>> 24) - (z >>> 24));
            }
        return diff / (double)(Width * Height);
    }

    internal double Position(double seconds)
    {
        double t = seconds % length;
        int j = 0;
        while (j < time.Length - 1 && t > time[j]) t -= time[j++];
        double u = Math.Min(1, t / time[j]);
        double d = start[j] + (end[j] - start[j]) * u * u * (3 - 2 * u)
            + time[j] * u * (1 - u) * ((1 - u) * velocity[j] - u * velocity[(j + 1) % time.Length]);
        int ix = Array.BinarySearch(Travel, d);
        if (ix >= 0) return ix;
        int next = ~ix;
        if (next == 0) return 0;
        if (next == Travel.Length) return next - 1;
        return next - 1 + (d - Travel[next - 1]) / (Travel[next] - Travel[next - 1]);
    }
}

// Keep the measured playback speed while damping irregular callback intervals.
// Cap the debt after a stall so restoring the window cannot cause a fast-forward.
internal sealed class MotionClock
{
    double interval, debt;
    public void Reset() { interval = debt = 0; }
    public double Advance(double dt)
    {
        if (dt <= 0) return 0;
        if (interval == 0) interval = Math.Min(dt, .034);
        double bounded = Math.Min(dt, interval * 2.25);
        interval += (bounded - interval) * .18;
        debt = Math.Min(debt + dt, .075);
        double step = Math.Min(debt, Math.Min(.034, interval + Math.Max(0, debt - interval) * .12));
        debt -= step;
        return step;
    }
}

// Pick a stable view when the pointer straddles two directions and travel
// across the wraparound seam along the shortest path, even on a wide turn.
internal sealed class GazeTrack
{
    double current = -1, target;
    static double Arc(double a, double b) { return (b - a + 24) % 16 - 8; }
    public void Reset() { current = -1; }
    public double Aim(double direction, double dt)
    {
        if (current < 0) current = target = Math.Round(direction) % 16;
        if (Math.Abs(Arc(target, direction)) > .59) target = Math.Round(direction) % 16;
        double dx = Arc(current, target);
        double step = Math.Min(26 * dt, Math.Abs(dx) * (1 - Math.Exp(-dt * 32)));
        current = Math.Abs(dx) < .007 ? target : (current + Math.Sign(dx) * step + 16) % 16;
        return current;
    }
}

internal sealed class MotionSurface
{
    const int W = MotionClip.Width, H = MotionClip.Height;
    Int32Rect bounds;
    int[] compact;
    readonly int[] scratch = new int[W * H];
    internal WriteableBitmap Image { get; private set; }
    internal MotionSurface(bool small = false) { SetCompact(small); }

    // Use a true area average at small physical sizes. Keep Current at full
    // resolution even while paused or in a transition so resizing is reversible.
    internal void SetCompact(bool small)
    {
        if (Image != null && (compact != null) == small) return;
        int w = small ? W / 2 : W, h = small ? H / 2 : H;
        compact = small ? new int[w * h] : null;
        bounds = new Int32Rect(0, 0, w, h);
        Image = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
        if (Current != null) Flush();
    }
    internal static void Downsample(int[] source, int[] output)
    {
        const uint mask = 0x00ff00ff;
        int j = 0;
        for (int y = 0; y < H; y += 2)
            for (int i = y * W; i < (y + 1) * W; i += 2)
            {
                uint a = (uint)source[i], b = (uint)source[i+1];
                uint c = (uint)source[i+W], d = (uint)source[i+W+1];
                if ((a | b | c | d) == 0) { output[j++] = 0; continue; }
                uint rb = (a & mask) + (b & mask) + (c & mask) + (d & mask) + 0x00020002;
                uint ag = ((a >> 8) & mask) + ((b >> 8) & mask) + ((c >> 8) & mask) + ((d >> 8) & mask) + 0x00020002;
                output[j++] = (int)(((rb >> 2) & mask) | (((ag >> 2) & mask) << 8));
            }
    }
    void Flush()
    {
        if (compact != null) Downsample(Current, compact);
        Image.WritePixels(bounds, compact ?? Current, bounds.Width * 4, 0);
    }
    int[] lastA, lastB;
    int weight = -1;

    // Interpolate the adjacent samples with a single alpha-correct pass.
    // Independently fading two WPF Image layers would fade opaque areas too.
    internal static void Mix(int[] a, int[] b, int[] dst, int w)
    {
        const uint mask = 0x00ff00ff, half = 0x00800080;
        uint v = (uint)w, u = 256 - v;
        unchecked
        {
            for (int i = 0; i < dst.Length; i++)
            {
                uint x = (uint)a[i], y = (uint)b[i];
                if (x == y) { dst[i] = (int)x; continue; }
                uint rb = (x & mask) * u + (y & mask) * v + half;
                uint ag = ((x >> 8) & mask) * u + ((y >> 8) & mask) * v + half;
                dst[i] = (int)(((rb >> 8) & mask) | (ag & 0xff00ff00));
            }
        }
    }
    internal int[] Current { get; private set; }
    internal void ShowFrame(int[] frame)
    {
        lastA = lastB = null;
        Current = frame;
        Flush();
    }

    internal static int[] Sample(int[][] pixels, double pos, int[] temp)
    {
        int q = (int)Math.Round(pos * 256);
        int i = (q >> 8) % pixels.Length, w = q & 255;
        if (w == 0) return pixels[i];
        Mix(pixels[i], pixels[(i + 1) % pixels.Length], temp, w);
        return temp;
    }
    internal bool Present(MotionClip clip, double position, Appendages body = null)
    {
        int n = clip.Pixels.Length;
        int q = (int)Math.Round(position * 256);
        int i = (q >> 8) % n, w = q & 255;
        int[] a = clip.Pixels[i], b = clip.Pixels[(i + 1) % n];
        bool animate = body != null && body.Active;
        if (!animate && a == lastA && b == lastB && w == weight) return false;
        if (w != 0) Mix(a, b, scratch, w);
        Current = w == 0 ? a : scratch;
        if (animate) Current = body.Apply(Current);
        Flush();
        weight = w;
        lastA = animate ? null : a;
        lastB = b;
        return true;
    }
}
