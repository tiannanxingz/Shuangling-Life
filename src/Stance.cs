using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

internal static class Stance
{
    const int W = MotionClip.Width, H = MotionClip.Height;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static uint Blend(uint x, uint y, uint f)
    {
        if (x == y) return x;
        const uint mask = 0x00ff00ff;
        uint r = 256 - f;
        uint rb = (x & mask) * r + (y & mask) * f + 0x00800080;
        uint ag = ((x >> 8) & mask) * r + ((y >> 8) & mask) * f + 0x00800080;
        return (rb >> 8 & mask) | (ag & 0xff00ff00);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Read(int[] pixels, int x, int y)
    {
        if ((uint)x >= (W - 1) * 256 || (uint)y >= (H - 1) * 256) return 0;
        int k = (y >> 8) * W + (x >> 8);
        uint wx = (uint)(x & 255), wy = (uint)(y & 255);
        uint a = (uint)pixels[k], b = (uint)pixels[k+1];
        uint c = (uint)pixels[k+W], d = (uint)pixels[k+W+1];
        if ((a | b | c | d) == 0) return 0;
        uint top = Blend(a, b, wx);
        if (wy == 0) return (int)top;
        return (int)Blend(top, Blend(c, d, wx), wy);
    }

    // Look up first, then change the position of the hands and transfer
    // the weight. Keep the two facial expressions concurrent only briefly.
    internal static void Transfer(int[] a, int[] b, int[] result, double eyes, double progress)
    {
        for (int y = 0; y < H; y++)
        {
            double row = y / MotionClip.Density;
            double arms = Choreography.Ease((row - eyes - 12) / 56);
            double legs = Choreography.Ease((row - eyes - 72) / 72);
            double centre = .385 + .128 * arms + .117 * legs;
            double width = .23 + .13 * arms;
            double f = Choreography.Ease((progress - centre) / width + .5);
            int offset = y * W;
            if (f <= 0 || f >= 1) Array.Copy(f <= 0 ? a : b, offset, result, offset, W);
            else
            {
                uint weight = (uint)Math.Round(256 * f);
                for (int i = offset; i < offset + W; i++) result[i] = (int)Blend((uint)a[i], (uint)b[i], weight);
            }
        }
    }

    // Project the change in stance onto head, trunk and legs. The head is rigid;
    // most of the change in reach is taken up below the hips. Both feet stay put.
    internal static void Place(int[] pixels, int[] target, Choreography.Anchor from, Choreography.Anchor to)
    {
        const double factor = MotionClip.Density;
        const double floor = 302 * factor;
        from.X *= factor; from.Y *= factor;
        to.X *= factor; to.Y *= factor;
        double dy = from.Y - to.Y, dx = from.X - to.X;
        if (Math.Abs(dy) + Math.Abs(dx) + Math.Abs(from.Radius - to.Radius) < .001) { Array.Copy(pixels,target,pixels.Length); return; }
        double chin = to.Y + Math.Min(24 * factor, .2 * (floor - to.Y));
        double hip = chin + .49 * (floor - chin);
        double thigh = hip + .51 * (floor - hip);
        double span = Math.Min(.7, Math.Max(.3, .49 + dy * .002 / factor));
        double hipWeight = .49 + .29 * span;
        for (int y = 0; y < H; y++)
        {
            double w = y <= chin ? 1 :
                y <= hip ? 1 - (1 - hipWeight) * (y - chin) / (hip - chin) :
                y <= thigh ? hipWeight - (hipWeight - .32) * (y - hip) / (thigh - hip) :
                y < floor ? .32 * (floor - y) / (floor - thigh) : 0;
            double scale = (from.Radius / to.Radius - 1) * (1 - Choreography.Ease((y - chin) / (65 * factor)));
            int sy = (int)Math.Round(256 * (y + dy * w + (y - to.Y) * scale));
            int sx = (int)Math.Round(65536 * (dx * w - scale * to.X));
            int stride = (int)Math.Round(65536 * (1 + scale));
            for (int x = 0, k = y * W; x < W; x++, k++, sx += stride)
                target[k] = Read(pixels, sx >> 8, sy);
        }
    }
}

// Three independent damped joints. The attachment weights vanish at the
// roots, face, hands and ground. No changes to the sprite files are needed.
internal sealed class Appendages
{
    const int W = MotionClip.Width;
    struct PointWeight
    {
        internal int Index, X, Y;
    }
    struct Joint
    {
        internal double Angle, Speed;
        internal void Integrate(double target, double frequency, double dt)
        {
            while (dt > 0)
            {
                double h = Math.Min(.008, dt);
                Speed += ((target - Angle) * frequency * frequency - 1.54 * frequency * Speed) * h;
                Angle += Speed * h;
                dt -= h;
            }
        }
    }
    static PointWeight[][] Weights(int lower)
    {
        var points = new[] { new List<PointWeight>(), new List<PointWeight>(), new List<PointWeight>() };
        for (int py = MotionClip.Pixel(66 + lower); py < MotionClip.Pixel(288); py++)
            for (int px = MotionClip.Pixel(20); px < MotionClip.Pixel(268); px++)
            {
                double x = px / MotionClip.Density, y = py / MotionClip.Density;
                int side = x < 144 ? -1 : 1;
                double distance = Math.Abs(x - 144);
                if (distance < 48) continue;
                int zone = y < 149 + lower ? 0 : y < 208 + lower / 2 ? 1 : 2;
                if (zone == 2 && side < 0) continue;
                int rootX = 144 + side * (zone == 2 ? 37 : 50);
                int rootY = zone == 0 ? 91 + lower : zone == 1 ? 161 + lower : 221 + lower / 2;
                double top = zone == 0 ? 66 + lower : zone == 1 ? 149 + lower : 208 + lower / 2;
                double bottom = zone == 0 ? 149 + lower : zone == 1 ? 208 + lower / 2 : 288;
                double w = Choreography.Ease((distance - 48) / 36) * Choreography.Ease((y - top) / 16) *
                    Choreography.Ease((bottom - y) / 17);
                if (w < .005) continue;
                if (zone == 1) w *= side;
                points[zone].Add(new PointWeight { Index = py * W + px,
                    X = (int)Math.Round(256 * (py - rootY * MotionClip.Density) * w), Y = (int)Math.Round(256 * (rootX * MotionClip.Density - px) * w) });
            }
        return new[] { points[0].ToArray(), points[1].ToArray(), points[2].ToArray() };
    }
    static readonly PointWeight[][] standing = Weights(0), sitting = Weights(27);
    PointWeight[][] weights;
    readonly int[] result = new int[W * MotionClip.Height];
    readonly Joint[] joints = new Joint[3];
    double phase, age;
    internal bool Active { get { return weights != null; } }
    internal void Begin(int id)
    {
        age = 0;
        // Large props and outstretched arms already have authored follow-through.
        weights = id == 11 || id == 12 ? sitting :
            id == 30 || id == 19 || id == 20 || id == 16 || id == 13 || id == 14 || id == 15 ||
            id == 29 || id == 7 || id == 5 || id == 3 || id == 28 ? standing : null;
    }
    internal void Advance(double dt, double lean)
    {
        if (!Active) return;
        age += dt;
        phase += dt;
        double impulse = Math.Max(-1, Math.Min(1, lean));
        joints[0].Integrate(.031 * Math.Sin(2.17 * phase) + impulse * .033, 12, dt);
        joints[1].Integrate(.053 * Math.Sin(1.72 * phase + .4) - impulse * .068, 8, dt);
        joints[2].Integrate(.094 * Math.Sin(1.41 * phase - .7) - impulse * .061, 5.5, dt);
    }
    internal int[] Apply(int[] pixels)
    {
        Array.Copy(pixels, result, result.Length);
        double gain = Choreography.Ease(age / .34);
        for (int j = 0; j < 3; j++)
        {
            double angle = joints[j].Angle * gain;
            foreach (var p in weights[j])
            {
                int k = p.Index;
                int sx = ((k % W) << 8) + (int)(p.X * angle);
                int sy = ((k / W) << 8) + (int)(p.Y * angle);
                result[k] = Stance.Read(pixels, sx, sy);
            }
        }
        return result;
    }
}
