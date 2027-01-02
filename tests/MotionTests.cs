using System;
using System.IO;
using System.Threading;

static class MotionTests
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("motion: " + message);
    }
    public static void Run()
    {
        var clock = new MotionClock();
        foreach (double hz in new[] { 30, 60, 120, 144, 200, 240 })
        {
            clock.Reset();
            double total = 0;
            for (int k = 0; k < hz; k++) total += clock.Advance(1 / hz);
            Check(Math.Abs(total - 1) < .0001, "steady playback speed");
        }
        Check(clock.Advance(.05) < .014, "no single-frame catch-up");
        clock.Reset();
        Check(clock.Advance(0) == 0 && clock.Advance(.005) == .005, "unpause");
        var gaze = new GazeTrack();
        gaze.Aim(15, .005);
        double turn = gaze.Aim(.2, .005);
        Check(turn > 15 && turn < 15.2, "short turn across north");
        for (int i = 0; i < 100; ++i) gaze.Aim(.1, .005);
        Check(gaze.Aim(.54, .005) == 0, "stable direction");
        var looks = new MotionClip(31, CancellationToken.None);
        Check(looks.Pixels.Length == 64, "turn samples");
        Check(MotionClip.LookFrame(4, looks.Pixels.Length) == 16, "right gaze");
        var ring = new int[MotionClip.Width * MotionClip.Height];
        MotionSurface.Sample(looks.Pixels, MotionClip.LookFrame(15.875, 64), ring);
        for (int i = 0; i < ring.Length; ++i)
            if (looks.Pixels[0][i] == looks.Pixels[63][i])
                Check(ring[i] == looks.Pixels[0][i], "north seam");
        Check(MotionClip.Width == 432 && MotionClip.Height == 480, "HD assets");
        var raw = new int[MotionClip.Width * MotionClip.Height];
        raw[0] = raw[MotionClip.Width + 1] = -1;
        var compact = new int[raw.Length / 4];
        MotionSurface.Downsample(raw, compact);
        Check((uint)compact[0] == 0x80808080U && compact[1] == 0, "area average incl alpha");
        Console.WriteLine("HD frames, compact alpha filtering and 64-sample turn passed.");
        int[] a = { 0, unchecked((int)0xffffffff), 0x7f150328 };
        int[] b = { unchecked((int)0xffffffff), 0, unchecked((int)0x880a0700) };
        int[] c = new int[3];
        for (int w = 0; w <= 256; ++w)
        {
            MotionSurface.Mix(a, b, c, w);
            for (int j = 0; j < c.Length; j++)
                for (int shift = 0; shift < 32; shift += 8)
                {
                    int from = (a[j] >> shift) & 255, to = (b[j] >> shift) & 255;
                    Check(((c[j] >> shift) & 255) == ((from * (256 - w) + to * w + 128) >> 8), "alpha and color");
                }
        }
        Directory.CreateDirectory("qa");
        using (var log = new StreamWriter("qa/motion-test.csv"))
        {
            log.WriteLine("action,rate,steps,unchanged,peak_step");
            for (int id = 1; id <= 30; id++)
            {
                var clip = new MotionClip(id, CancellationToken.None);
                for (int i = 1; i < clip.Travel.Length; i++)
                    Check(clip.Travel[i] > clip.Travel[i-1], "increasing distance");
                double length = Actions.Length(id);
                Check(clip.Position(0) == 0 && clip.Position(length) == 0, "loop start");
                foreach (int hz in new[] { 60, 200 })
                {
                    int steps = (int)Math.Round(length * hz), held = 0;
                    double max = 0;
                    int[] prev = clip.Pixels[0];
                    var tmp = new int[prev.Length];
                    var swap = new int[prev.Length];
                    for (int step = 1; step <= steps; ++step)
                    {
                        double p = clip.Position(length * step / steps);
                        Check(p >= 0 && p <= clip.Pixels.Length - 1, "sample bounds");
                        int q = (int)Math.Round(p * 256), n = q >> 8;
                        int[] next = clip.Pixels[n];
                        if ((q & 255) != 0)
                        {
                            MotionSurface.Mix(next, clip.Pixels[n + 1], tmp, q & 255);
                            next = tmp;
                            tmp = swap;
                            swap = next;
                        }
                        long diff = 0;
                        for (int k = 0; k < prev.Length; k += 3)
                        {
                            int x = prev[k], y = next[k];
                            if (x == y) continue;
                            for (int shift = 0; shift < 32; shift += 8)
                                diff += Math.Abs(((x >> shift) & 255) - ((y >> shift) & 255));
                        }
                        if (diff == 0) held++;
                        max = Math.Max(max, diff * 3.0 / (4 * prev.Length));
                        prev = next;
                    }
                    log.WriteLine(FormattableString.Invariant($"{id},{hz},{steps},{held},{max:F4}"));
                    Check(held < steps * .32, "too many held frames in " + id);
                    if (hz == 200 && (id == 11 || id == 13 || id == 8))
                        Check(max < .5, "abrupt change in quiet motion " + id);
                }
            }
        }
        Console.WriteLine("Motion clock, gaze, transparency and 30 loops at both 60 and 200 Hz passed.");
    }
}
