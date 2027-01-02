using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class VoiceCue
{
    public readonly string Key, Name, Text;
    public readonly int Pose;
    public VoiceCue(string key, string name, string text, int pose)
    {
        Key = key; Name = name; Text = text; Pose = pose;
    }
}

internal static class VoiceCues
{
    internal static readonly string[] ActionLines = { "", "吃一点再出门。", "先吃饭，别让它凉了。", "少冰，三分甜。", "早安。窗外已经亮了。", "咖啡还热着。", "我只眯一小会儿。", "晚安，月亮交给我。", "轻一点……", "这页看完就休息。", "走吧，别迟到。", "我在这里陪你。", "今天就到这里。", "别急，还有下一页。", "这一条，我记下了。", "让我再核对一遍。", "稍等，我在想。", "好了。做得漂亮。", "嗯，我在。", "只给你看一眼。", "别一直看着我。", "哼。", "让我抱一会儿尾巴。", "有这么好笑吗？", "再来一局。", "跟得上吗？", "嘘，它停下来了。", "往高处去。", "接住这片雪。", "它和我有点像。", "我就在这里。" };
    public static readonly VoiceCue[][] Groups = Actions.Tabs
        .Select(tab => tab.Select(id => new VoiceCue("action." + id.ToString("00"), Actions.Name[id], ActionLines[id], id)).ToArray())
        .Concat(new[] { new[] {
            new VoiceCue("task.started", "开始任务", "我来看看，从哪里开始呢？", 13),
            new VoiceCue("task.waiting", "等待确认", "这一步，想听听你的意见。", 18),
            new VoiceCue("task.completed", "任务完成", "做好啦。要一起看看吗？", 17),
            new VoiceCue("task.failed", "任务出错", "遇到一点小麻烦，我们一起看看。", 15)
        } }).ToArray();
}

// A draft describes future playback. Saving a draft never enables audio.
internal sealed class VoiceSettings
{
    public int Version = 1;
    public int Volume = 65;
    public int Speed = 100;
    public Dictionary<string, string> Lines = new Dictionary<string, string>();
    public List<string> Skipped = new List<string>();

    internal string Line(VoiceCue cue)
    {
        return Lines.TryGetValue(cue.Key, out var custom) ? custom : cue.Text;
    }

    internal void Set(VoiceCue cue, string text)
    {
        if (text == cue.Text)
            Lines.Remove(cue.Key);
        else
            Lines[cue.Key] = text;
    }

    internal bool Valid()
    {
        return Version == 1 && Volume >= 0 && Volume <= 100 && Speed >= 75 && Speed <= 125 &&
            Lines != null && Skipped != null &&
            Lines.Values.All(s => !string.IsNullOrWhiteSpace(s) && s.Length <= 36 && !s.Any(char.IsControl));
    }
}

internal sealed class VoiceStore
{
    internal static readonly string DefaultPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shuangling", "voice.json");
    private readonly string file;
    private readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = 65536 };
    private string original;

    internal VoiceStore(string path) { file = path; }

    private string ReadText()
    {
        if (!File.Exists(file)) return null;
        if (new FileInfo(file).Length > 65536) throw new InvalidDataException();
        return File.ReadAllText(file, Encoding.UTF8);
    }

    internal VoiceSettings Load()
    {
        original = ReadText();
        if (original == null) return new VoiceSettings();
        var data = serializer.Deserialize<VoiceSettings>(original);
        if (data == null || !data.Valid()) throw new InvalidDataException();
        return data;
    }

    internal bool Save(VoiceSettings draft)
    {
        if (!draft.Valid()) throw new InvalidDataException();
        var text = serializer.Serialize(draft);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        // The standalone editor and both pet editions share one voice draft.
        using (var gate = new FileStream(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write,
            FileShare.None, 4096, FileOptions.DeleteOnClose))
        {
            if (original != ReadText()) return false;
            var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (original == null) File.Move(temp, file);
                else File.Replace(temp, file, null);
                original = text;
                return true;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
