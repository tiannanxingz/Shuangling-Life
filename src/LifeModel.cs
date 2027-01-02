using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

// Only private, numeric state goes to disk. No task or conversation details.
public sealed class LifeData
{
    public double Energy = 82, Fullness = 72, Sleepiness = 18, Curiosity = 65, Bond = 12;
    public long Updated, LastMeal;
    public int Greeting, Nap, Night;
}

internal enum Touch { Pet, Feed, Play }
internal enum WorkState { Free, Busy, Waiting }

internal sealed class TaskRhythm
{
    internal WorkState State { get; private set; }
    DateTime newestEnd;
    int misses;

    // Treat a batch of concurrent tasks as one period of focus.
    internal bool Observe(TaskFeed.Item[] items)
    {
        if (items == null)
        {
            if (++misses >= 3) State = WorkState.Free;
            return false;
        }
        misses = 0;
        var end = items.Where(i => !i.Active).OrderByDescending(i => i.Changed).FirstOrDefault();
        bool fresh = end != null && end.Changed > newestEnd;
        if (fresh) newestEnd = end.Changed;
        var was = State;
        State = items.Any(i => i.State == "进行中") ? WorkState.Busy :
            items.Any(i => i.Active) ? WorkState.Waiting : WorkState.Free;
        return was != WorkState.Free && State == WorkState.Free && fresh && end.State == "已完成";
    }
}

internal sealed class HeadStroke
{
    double start = double.NegativeInfinity, next, origin, far;
    public void Reset() { start = double.NegativeInfinity; }
    public bool Move(int pose, double x, double y, double seconds)
    {
        double cx = pose == 8 ? 105 : pose == 6 ? 126 : 160;
        double cy = pose == 8 ? 254 : pose == 6 || pose == 11 || pose == 12 || pose == 24 ? 181 : 147;
        return Track(x, y, cx, cy, seconds);
    }
    internal bool Track(double x, double y, double cx, double cy, double seconds)
    {
        if (seconds < next || Math.Abs(x - cx) > 64 || Math.Abs(y - cy) > 46)
        {
            Reset();
            return false;
        }
        if (seconds - start > 1.5)
        {
            start = seconds;
            origin = far = x;
            return false;
        }
        // A return stroke, so crossing the pet to reach another window is harmless.
        if (Math.Abs(far - origin) >= 17 && (far - x) * Math.Sign(far - origin) >= 11)
        {
            next = seconds + 7;
            Reset();
            return true;
        }
        if (Math.Abs(x - origin) > Math.Abs(far - origin)) far = x;
        return false;
    }
}

internal sealed class Companion
{
    internal readonly LifeData Data;
    readonly Random rng;
    readonly string file;
    internal DateTime Now { get; private set; }
    DateTime fondUntil, playUntil;
    static double Limit(double x) { return Math.Max(0, Math.Min(100, x)); }
    static int Day(DateTime local) { return local.Year * 1000 + local.DayOfYear; }
    static bool NightTime(DateTime local) { return local.Hour >= 23 || local.Hour < 7; }
    internal string Period
    {
        get
        {
            int h = Now.Hour;
            return NightTime(Now) ? "深夜" : h < 9 ? "清晨" : h < 12 ? "上午" :
                h < 14 ? "午间" : h < 18 ? "午后" : h < 22 ? "傍晚" : "夜晚";
        }
    }

    internal Companion(DateTime utc, string path = null, Random random = null)
    {
        file = path;
        rng = random ?? new Random();
        Now = utc.ToLocalTime();
        if (file != null && File.Exists(file))
        {
            try { Data = new JavaScriptSerializer().Deserialize<LifeData>(File.ReadAllText(file)); }
            catch (Exception) { }
        }
        if (Data == null || new[] { Data.Energy, Data.Fullness, Data.Sleepiness, Data.Curiosity, Data.Bond }
                .Any(x => double.IsNaN(x) || x < 0 || x > 100))
        {
            Data = new LifeData { Updated = utc.Ticks };
            if (NightTime(Now)) { Data.Energy = 48; Data.Sleepiness = 80; }
        }
        Advance(utc, 0, true);
    }

    internal bool Save()
    {
        if (file == null) return true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp = file + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(Data));
            if (File.Exists(file)) File.Replace(tmp, file, null);
            else File.Move(tmp, file);
            return true;
        }
        catch (Exception) { return false; }
    }

    internal void Advance(DateTime utc, int pose, bool away = false)
    {
        Now = utc.ToLocalTime();
        var s = Data;
        long current = utc.Ticks;
        if (s.LastMeal < 0 || s.LastMeal > current) s.LastMeal = 0;
        if (s.Updated <= 0 || s.Updated >= current) { s.Updated = current; return; }
        // Simulate at most a day after a long absence. Sleep and meals continue offline.
        long dt = Math.Min(current - s.Updated, TimeSpan.TicksPerDay);
        if (dt > 2 * TimeSpan.TicksPerMinute) away = true;
        s.Updated = current;
        while (dt > 0)
        {
            long step = Math.Min(dt, TimeSpan.TicksPerMinute);
            dt -= step;
            double hours = step / (double)TimeSpan.TicksPerHour;
            var local = new DateTime(current - dt, DateTimeKind.Utc).ToLocalTime();
            bool sleep = away ? NightTime(local) || s.Energy < 50 : pose == 8 || pose == 6;
            bool play = !away && pose >= 24 && pose <= 28;
            bool work = !away && pose >= 9 && pose <= 16;
            s.Energy = Limit(s.Energy + hours * (sleep ? 16 : play ? -10 : work ? -6 : -3.5));
            s.Sleepiness = Limit(s.Sleepiness + hours * (sleep ? -19 : NightTime(local) ? 12 : 5));
            s.Fullness = Limit(s.Fullness - hours * (sleep ? 2 : 10));
            s.Curiosity = Limit(s.Curiosity + hours * (sleep ? 2 : play ? -25 : 6));
            if (!away && !sleep) s.Bond = Limit(s.Bond + .24 * hours);
            // During a long task, a manual loop or an absence she can care for herself too.
            if (s.Fullness < 22 || (away && s.Fullness < 48 && !sleep)) s.Fullness = 76;
            if (s.Energy < 22 || s.Sleepiness > 95) { s.Energy = Math.Max(54, s.Energy); s.Sleepiness = 40; }
        }
    }

    internal string Mood(int pose)
    {
        if (pose == 6 || pose == 8) return "安心";
        if (pose == 20) return "害羞";
        if (pose == 21) return "气鼓鼓";
        if (pose == 22) return "委屈";
        if (pose == 17 || pose == 23 || Now < playUntil) return "开心";
        if (pose == 19 || Now < fondUntil) return "亲昵";
        if (pose >= 9 && pose <= 16) return "专注";
        if (Data.Sleepiness > 70 || Data.Energy < 36 || pose == 7) return "困倦";
        if (pose == 1 || pose == 2 || pose == 3) return "满足";
        if (Data.Curiosity >= 72 || (pose >= 24 && pose <= 28)) return "好奇";
        return Data.Bond >= 55 ? "自在" : "平静";
    }

    internal string Thought(int pose)
    {
        switch (pose)
        {
            case 1: return "早餐热乎乎的，今天也要好好吃饭。";
            case 2: return "再吃一口，就有力气扇翅膀啦。";
            case 3: return "奶茶里有一颗小冰星，是我偷偷加的。";
            case 4: return "早呀，第一缕阳光落在我的角上了。";
            case 5: return "趁咖啡还热，一起歇一小会儿。";
            case 6: return "借你的桌角眯一会儿，醒了再陪你。";
            case 7: return "把今天的星星收好，明天见。";
            case 8: return "呼……尾巴卷起来，刚好当小枕头。";
            case 10: return "小翅膀收好，今天也来报到啦。";
            case 12: return "收好最后一支笔，去看看晚霞吧。";
            case 11: case 9: return "你忙你的，我把翅膀收好，陪你一起。";
            case 13: return "这页刚好读到一条住在雪山里的龙。";
            case 14: return "等我记下这一笔，再给你看。";
            case 15: return "让我再仔细看一遍，连小角落也看看。";
            case 16: return "嗯……换个角度想，会不会更简单？";
            case 17: return "完成啦！送你一朵不会融化的小雪花。";
            case 18: return "嗨，我在这里！今天也一起过吧。";
            case 19: return "给你比个心，尾巴也悄悄比了一个。";
            case 20: return "角尖有点痒……可以再轻一点。";
            case 21: return "哼，我要抱着尾巴冷静三秒钟。";
            case 22: return "想把脸埋进软软的小翅膀里。";
            case 23: return "今天高兴得连尾巴尖都翘起来了！";
            case 24: return "这局让我先来，好不好？";
            case 25: return "跟着我的尾巴，一、二、三，转圈！";
            case 26: return "看，那只蝴蝶快停在我角上了！";
            case 27: return "想绕着你的桌面，轻轻飞一圈。";
            case 28: return "猜猜看，这次能变出几片雪花？";
            case 29: return "把小玩偶抱紧一点，给你也留个位置。";
        }
        if (Data.Fullness < 40) return "待会儿想吃一块暖暖的小面包。";
        if (Data.Sleepiness > 65) return "眼皮有点重了，想找个舒服的角落。";
        if (Now < fondUntil || Data.Bond > 55) return "听到你在旁边，我就很安心。";
        return Data.Curiosity >= 65 ? "今天有什么新鲜事？我想听你说说。" : "我就在这儿，慢慢陪着你。";
    }

    internal int Interact(Touch kind, out string line)
    {
        var s = Data;
        if (kind == Touch.Feed && s.Fullness >= 96)
        {
            line = "吃饱啦，这一份留到下一餐吧。";
            return 19;
        }
        s.Bond = Limit(s.Bond + (kind == Touch.Pet ? 1.5 : 2));
        if (kind == Touch.Pet)
        {
            fondUntil = Now.AddMinutes(3);
            s.Energy = Limit(s.Energy + 2);
            line = s.Bond < 35 ? "唔……龙角旁边有一点点痒。" : "认得你的手，今天也想靠近一点。";
            return s.Bond < 35 && rng.Next(2) == 0 ? 20 : 19;
        }
        if (kind == Touch.Feed)
        {
            bool treat = s.Fullness > 75;
            s.Fullness = Limit(s.Fullness + (treat ? 12 : 25));
            s.LastMeal = s.Updated;
            s.Energy = Limit(s.Energy + 4);
            line = treat ? "小口喝奶茶，刚刚好！" : "谢谢投喂！翅膀都暖起来了。";
            return treat ? 3 : Now.Hour < 10 && Now.Hour >= 7 ? 1 : 2;
        }
        playUntil = Now.AddMinutes(2);
        if (s.Energy < 38 || s.Sleepiness > 75)
        {
            line = "有点困了，一起抱着玩偶歇会儿吧。";
            s.Energy = Limit(s.Energy + 3);
            return 29;
        }
        s.Energy = Limit(s.Energy - 4);
        s.Curiosity = Limit(s.Curiosity - 14);
        s.Sleepiness = Limit(s.Sleepiness - 6);
        line = "来呀，跟我玩一会儿！";
        return rng.Next(24, 29);
    }

    internal int Decide(int last)
    {
        int minute = Now.Hour * 60 + Now.Minute;
        int day = Day(Now);
        var s = Data;
        if (NightTime(Now)) return 8;
        if (minute < 510 && s.Greeting != day) return 4;
        if (minute >= 1365 && s.Night != day) return 7;
        if (minute >= 1365) return 8;
        bool mealTime = minute < 530 || (minute >= 720 && minute < 790) || (minute >= 1080 && minute < 1170);
        if (s.Fullness < 37 || (mealTime && s.Fullness < 84 && s.Updated - s.LastMeal > 2 * TimeSpan.TicksPerHour))
            return minute < 600 ? 1 : 2;
        if (s.Energy < 34 || s.Sleepiness > 82 || (minute >= 770 && minute < 840 && s.Nap != day)) return 6;
        if (s.Curiosity > 77 && s.Energy > 45 && rng.Next(3) != 0) return rng.Next(24, 29);
        if (Now < fondUntil && last != 29 && rng.Next(3) == 0) return 29;
        if (Now < playUntil && last != 23 && rng.Next(3) == 0) return 23;
        // No pretend task completions, repeated meals or random distress.
        var pool = Actions.Plan(minute).Where(i => i != last && i > 4 && i != 6 && i != 7 &&
            i != 8 && i != 17 && i != 21 && i != 22).ToArray();
        return pool.Length == 0 ? (last == 30 ? 29 : 30) : pool[rng.Next(pool.Length)];
    }

    // Commit care only after the animation loads, never for a cancelled request or a resume.
    internal void Begin(int pose)
    {
        var s = Data;
        if (pose == 4) s.Greeting = Day(Now);
        if (pose == 7) s.Night = Day(Now);
        if (pose == 1 || pose == 2)
        {
            s.Fullness = Limit(s.Fullness + 33);
            s.Energy = Limit(s.Energy + 5);
            s.LastMeal = s.Updated;
        }
        if (pose == 6)
        {
            s.Nap = Day(Now);
            s.Sleepiness = Limit(s.Sleepiness - 40);
            s.Energy = Limit(s.Energy + 24);
        }
        if (pose >= 24 && pose <= 28) s.Curiosity = Limit(s.Curiosity - 8);
    }
}
