using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows;
using System.Threading;
using System.Threading.Tasks;

static class Actions
{
    public static string[] Name = "· 早餐 吃饭 奶茶 早安 咖啡 午睡 晚安 睡觉 加班 上班 工作 下班 阅读 记录 检查 思考 完成任务 打招呼 比心 害羞 生气 委屈 开心 玩游戏 跳舞 追蝴蝶 飞行 冰雪魔法 抱玩偶 待机".Split(' ');
    public static int[][] Tabs = {
  new[]{4,1,2,3,5,6,7,8}, new[]{10,11,13,16,14,15,17,12,9}, new[]{18,19,20,21,22,23,24,25,26,27,28,29}};
    public static readonly int[] Order = { 4, 1, 10, 11, 13, 16, 14, 15, 17, 2, 6, 5, 3, 9, 12, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 7, 8 };
    public static readonly int[] Thumb = { 0, 96, 48, 48, 120, 72, 72, 48, 48, 48, 0, 24, 120, 48, 48, 48, 72, 120, 72, 120, 48, 72, 48, 72, 48, 24, 120, 24, 72, 72, 0 };
    public static int Tab(int id)
    {
        return Array.FindIndex(Tabs, t => Array.IndexOf(t, id) >= 0);
    }
    public static int[] Plan(int minutes)
    {
        if (minutes < 420 || minutes >= 1380)
            return new[] { 8, 8, 8, 8 };
        if (minutes < 470)
            return new[] { 4, 1, 5, 18, 30 };
        if (minutes < 540)
            return new[] { 10, 1, 5, 16, 30 };
        if (minutes < 720)
            return new[] { 11, 13, 14, 15, 16, 17, 30, 11, 11, 5 };
        if (minutes < 770)
            return new[] { 2, 3, 5, 30, 2 };
        if (minutes < 840)
            return new[] { 6, 6, 6, 13, 30 };
        if (minutes < 1080)
            return new[] { 11, 14, 16, 15, 3, 5, 11, 13, 17, 30, 30 };
        if (minutes < 1140)
            return new[] { 12, 2, 3, 18, 30 };
        if (minutes < 1350)
            return new[] { 24, 25, 26, 27, 28, 29, 19, 20, 23, 13, 30, 30 };
        return new[] { 7, 8, 7, 29 };
    }
    // Pairs of frame index and the time in seconds used to reach that pose.
    public static readonly double[][] Paths ={
  null,
  new double[]{0,.32,24,.26,48,.26,72,.25,96,.21,120,.26,120,.36,96,.22,72,.20,48,.25,24,.25,0,.30},
  new double[]{0,.40,24,.42,48,.34,48,.12,72,.34,72,.39,96,.43},
  new double[]{0,.3,24,.44,48,.43,72,.46,72,.22,48,.38,24,.51,0,.46},
  new double[]{0,.32,24,.32,48,.29,72,.32,96,.24,120,.37,120,.43,96,.38,72,.18,48,.27,24,.26,0,.28},
  new double[]{0,.45,24,.53,48,.42,72,.43,72,.36,48,.36,24,.44,0,.53},
  new double[]{0,.35,24,.58,48,.43,72,.90,72,.48,53,.85,72,.91,48,.74,24,.45,0,.58},
  new double[]{0,.2,24,.38,48,.23,48,.38,72,.28,72,.67,48,.3,24,.23,0,.4},
  new double[]{0,.23,24,.65,48,.78,72,.77,48,.75,24,.72,0,.82},
  new double[]{0,.35,24,.38,48,.34,48,.44,72,.24,72,.3,48,.21,24,.31,0,.37},
  new double[]{24,.23,48,.25,72,.23,96,.25},
  new double[]{24,.19,0,.17,24,.15,48,.16,72,.14,96,.13,120,.28,96,.22,72,.11,48,.13,24,.14,0,.14},
  new double[]{0,.31,24,.29,48,.22,72,.38,96,.23,120,.22,120,.72,96,.21,72,.22,48,.26,24,.31,0,.26},
  new double[]{0,.36,24,.66,48,.32,72,.42,72,.21,48,.39,24,.34,0,.55},
  new double[]{0,.28,24,.40,48,.37,22,.19,48,.25,72,.41,48,.39,24,.27,0,.4},
  new double[]{0,.25,24,.46,48,.41,48,.4,72,.29,48,.29,24,.47,0,.46},
  new double[]{0,.42,24,.32,48,.48,72,.52,72,.43,48,.56,24,.53,0,.35},
  new double[]{0,.28,24,.26,48,.15,72,.12,96,.11,120,.14,96,.17,72,.11,48,.15,24,.17,0,.3},
  new double[]{0,.18,24,.18,48,.23,72,.20,48,.17,72,.21,96,.22},
  new double[]{0,.23,24,.28,48,.27,72,.25,96,.20,120,.22,120,.69,96,.29,72,.23,48,.25,24,.28,0,.23},
  new double[]{0,.35,24,.39,48,.32,72,.33,72,.4,48,.31,24,.37,0,.40},
  new double[]{0,.27,24,.27,48,.28,72,.32,72,.45,48,.29,24,.34,0,.31},
  new double[]{0,.42,24,.43,48,.52,72,.49,72,.55,48,.51,24,.48,0,.45},
  new double[]{0,.22,24,.24,48,.25,72,.19,48,.18,72,.16,96,.31},
  new double[]{0,.11,24,.32,48,.29,72,.32,48,.2,72,.2,96,.34},
  new double[]{24,.45,48,.42,72,.45,96,.42},
  new double[]{0,.24,24,.28,48,.36,72,.38,96,.28,120,.36,120,.45,96,.38,72,.35,48,.38,24,.36,0,.35},
  new double[]{24,.13,48,.17,72,.14,96,.14,120,.14,96,.15,72,.14,48,.16,24,.16,0,.13},
  new double[]{0,.30,24,.38,48,.4,72,.56,72,.4,48,.56,24,.37,0,.31},
  new double[]{0,.27,24,.34,48,.25,72,.4,72,.71,48,.38,24,.23,0,.43},
  new double[]{0,.65,24,.94,48,.15,72,.12,72,.065,48,.10,24,.12,0,1.03}
 };
    public static double Length(int id)
    {
        double n = 0;
        var p = Paths[id];
        for (int j = 1; j < p.Length; j += 2)
            n += p[j];
        return n;
    }
    public static BitmapSource Decode(byte[] bytes, int small = 0, int length = -1)
    {
        var b = new BitmapImage();
        using (var ms = new MemoryStream(bytes, 0, length < 0 ? bytes.Length : length, false))
        {
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.StreamSource = ms;
            if (small > 0)
                b.DecodePixelHeight = small;
            b.EndInit();
            b.Freeze();
        }
        return b;
    }
    public static Stream Data(int id)
    {
        var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("a" + id.ToString("00"));
        if (s == null)
            throw new FileNotFoundException(id.ToString());
        return s;
    }
    // The animation coordinates stay at 288 x 320 DIP. Source density is
    // independent of the window size, task banner and hit testing.
    internal const int FrameWidth = 432, FrameHeight = 480;
    public static int[][] LoadPixels(int id, CancellationToken ct, int stride = 1)
    {
        using (var reader = new BinaryReader(Data(id)))
        {
            int n = reader.ReadInt32();
            var pack = new int[(n - 1) / stride + 1][];
            var offsets = new long[pack.Length];
            var lengths = new int[pack.Length];
            for (int i = 0; i < n; i++)
            {
                int bytes = reader.ReadInt32();
                if (i % stride == 0)
                {
                    offsets[i / stride] = reader.BaseStream.Position;
                    lengths[i / stride] = bytes;
                }
                reader.BaseStream.Seek(bytes, SeekOrigin.Current);
            }
            // Separate resource readers keep the decoders independent. Bound
            // concurrency so animation and input retain CPU time on small PCs.
            int lanes = Math.Min(3, Math.Max(1, Environment.ProcessorCount / 3));
            Parallel.For(0, lanes, new ParallelOptions { CancellationToken = ct }, lane =>
            {
                // Reuse compressed bytes per lane. Decode fully materializes the
                // pixels before the stream is closed or the buffer is reused.
                var encoded = new byte[0];
                using (var input = new BinaryReader(Data(id)))
                    for (int j = lane; j < pack.Length; j += lanes)
                    {
                        ct.ThrowIfCancellationRequested();
                        input.BaseStream.Position = offsets[j];
                        int size = lengths[j];
                        if (encoded.Length < size) encoded = new byte[Math.Max(size, 256 * 1024)];
                        if (input.Read(encoded, 0, size) != size) throw new EndOfStreamException();
                        var b = Decode(encoded, 0, size);
                        if (b.PixelWidth != FrameWidth || b.PixelHeight != FrameHeight)
                            throw new InvalidDataException("Unexpected frame dimensions");
                        var format = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0);
                        pack[j] = new int[FrameWidth * FrameHeight];
                        format.CopyPixels(pack[j], FrameWidth * 4, 0);
                    }
            });
            return pack;
        }
    }
    static Dictionary<int, BitmapSource> thumbs = new Dictionary<int, BitmapSource>();
    public static BitmapSource Preview(int id)
    {
        if (thumbs.ContainsKey(id))
            return thumbs[id];
#if VOICE_ONLY
        using (var frame = Data(id))
        using (var reader = new BinaryReader(frame))
            return thumbs[id] = Decode(reader.ReadBytes((int)frame.Length), 240);
#else
        using (var r = new BinaryReader(Data(id)))
        {
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++)
            {
                int len = r.ReadInt32();
                if (i == Thumb[id])
                    return thumbs[id] = Decode(r.ReadBytes(len), 240);
                r.BaseStream.Seek(len, SeekOrigin.Current);
            }
        }
        return null;
#endif
    }
}
