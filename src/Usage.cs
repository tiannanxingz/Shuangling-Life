using System;
using System.IO;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Linq;
using System.Web.Script.Serialization;
static class Usage
{
    static string Window(dynamic w)
    {
        if (w == null || w["usedPercent"] == null)
            return "暂无数据";
        int n = (int)w["windowDurationMins"];
        string label = n == 10080 ? "每周" : n % 60 == 0 ? (n / 60) + " 小时" : n + " 分钟";
        double left = Math.Max(0, Math.Min(100, 100 - Convert.ToDouble(w["usedPercent"])));
        return label + "  余 " + left.ToString("0.#") + "%" + (w["resetsAt"] == null ? "" : "  " + new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(Convert.ToDouble(w["resetsAt"])).ToLocalTime().ToString("MM/dd HH:mm") + " 重置");
    }
    public static string Read()
    {
        string exe = null;
        var prefix = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps", "OpenAI.Codex_");
        foreach (var proc in Process.GetProcessesByName("codex").Concat(Process.GetProcessesByName("ChatGPT")))
        {
            using (proc)
            {
                try
                {
                    var main = proc.MainModule.FileName;
                    var path = proc.ProcessName.Equals("codex", StringComparison.OrdinalIgnoreCase) ? main : Path.Combine(Path.GetDirectoryName(main), "resources", "codex.exe");
                    if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && path.EndsWith(@"\app\resources\codex.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                    {
                        exe = path;
                        break;
                    }
                }
                catch { }
            }
        }
        if (exe == null)
        {
            var ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            var info = new ProcessStartInfo(ps, "-NoLogo -NoProfile -NonInteractive -Command \"(Get-AppxPackage -Name OpenAI.Codex).InstallLocation\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (var shell = Process.Start(info))
            {
                if (!shell.WaitForExit(6000))
                {
                    shell.Kill();
                    throw new TimeoutException();
                }
                var dir = shell.StandardOutput.ReadToEnd().Trim();
                if (!dir.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    throw new FileNotFoundException();
                exe = Path.Combine(dir, @"app\resources\codex.exe");
            }
        }
        var si = new ProcessStartInfo(exe, "app-server") { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using (var p = Process.Start(si))
        {
            try
            {
                p.BeginErrorReadLine();
                var task = Task.Run(() =>
                {
                    var json = new JavaScriptSerializer();
                    p.StandardInput.WriteLine(json.Serialize(new
                    {
                        id = 1,
                        method = "initialize",
                        @params = new
                        {
                            clientInfo = new
                            {
                                name = "shuangling",
                                version = "1.0"
                            }
                        }
                    }));
                    while (true)
                    {
                        string line = p.StandardOutput.ReadLine();
                        if (line == null)
                            throw new IOException();
                        dynamic j = json.DeserializeObject(line);
                        if (!j.ContainsKey("id"))
                            continue;
                        if (j.ContainsKey("error"))
                            throw new IOException();
                        if (j["id"] == 1)
                        {
                            p.StandardInput.WriteLine("{\"method\":\"initialized\"}");
                            p.StandardInput.WriteLine("{\"id\":2,\"method\":\"account/rateLimits/read\",\"params\":{}}");
                        }
                        if (j["id"] == 2)
                        {
                            dynamic r = j["result"];
                            dynamic b = r["rateLimits"];
                            if (r.ContainsKey("rateLimitsByLimitId") && r["rateLimitsByLimitId"] != null && r["rateLimitsByLimitId"].ContainsKey("codex"))
                                b = r["rateLimitsByLimitId"]["codex"];
                            return "Codex  ·  剩余额度\n" + (string)Window(b["primary"]) + (b["secondary"] == null ? "" : "\n" + (string)Window(b["secondary"]));
                        }
                    }
                });
                if (!task.Wait(15000))
                    throw new TimeoutException();
                return task.Result;
            }
            finally { p.StandardInput.Close(); if (!p.WaitForExit(500)) p.Kill(); }
        }
    }
}
