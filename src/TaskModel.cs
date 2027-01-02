using System;

internal sealed partial class TaskFeed
{
    internal string Notice { get; private set; }
    internal sealed class Item
    {
        public string Title;
        public string State;
        public DateTime Changed;
        public DateTime Since;
        public string Stage;
        public int Step { get; set; }
        public string Elapsed(DateTime now)
        {
            if (!Active || Since == DateTime.MinValue || Since > now)
                return "";
            var d = now - Since;
            return d.TotalHours < 1 ? d.ToString(@"mm\:ss") : (int)d.TotalHours + d.ToString(@"\:mm\:ss");
        }
        public bool Active
        {
            get
            {
                return State == "进行中" || State == "等待回应";
            }
        }
    }
}

internal static class Edition
{
#if HARNESS
    public static readonly bool Harness = true;
    public const string Label = "DeepSeek Harness";
    public const string Product = "霜翎 · Harness";
    public const string Version = "3.3.0.0";
    public const string PrefsFile = "harness.json";
    public const string Instance = "ShuanglingHarness";
    public const string Wake = "ShuanglingHarnessShow";
    public const string Quota = "Harness 余额记录";
    public const string Hint = "单击看余额记录";
    public const string NoQuota = "暂时读不到 Harness 的本地余额记录。";
    public const string Check = "等待本机 Harness 写入会话记录。";
    public const string Ready = "正在监测本机 Harness 会话，等待新任务。";
    public const string Tag = "Harness · ";
    public const string Example = "Harness  ·  示例余额记录\n上次余额 ¥18.60  ·  当日使用 ¥1.40";
#else
    public static readonly bool Harness = false;
    public const string Label = "Codex";
    public const string Product = "霜翎 · 桌面伙伴";
    public const string Version = "3.3.0.0";
    public const string PrefsFile = "life.json";
    public const string Instance = "ShuanglingLife29";
    public const string Wake = "ShuanglingLifeShow29";
    public const string Quota = "Codex 额度";
    public const string Hint = "单击查额度";
    public const string NoQuota = "暂时查不到额度，请检查 Codex 登录和网络。";
    public const string Check = "暂时读不到本机 Codex 的任务记录。";
    public const string Ready = "已连接本机 Codex，等待下一项任务。";
    public const string Tag = "";
    public const string Example = "Codex  ·  剩余额度\n示例数据  ·  每周余 80%";
#endif
}
