using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

internal static class Usage
{
    internal sealed class Record
    {
        public string Currency;
        public decimal Balance, Used;
        public DateTime At;
        public bool Today { get { return At.Date == DateTime.Today; } }
    }

    // The optional Whale Widget ledger is a local snapshot, not a daily quota.
    // Only display a balance paired with its observation timestamp and currency.
    internal static Record Snapshot()
    {
        try
        {
            var ledger = HarnessRuntime.Json(Path.Combine(HarnessRuntime.Home(), ".dshw-usage.json"));
            if (ledger == null || ledger["lastBalance"] == null || ledger["todayUsage"] == null)
                return null;
            var meta = (Dictionary<string, object>)ledger["accounting"];
            var books = (Dictionary<string, object>)meta["books"];
            var book = (Dictionary<string, object>)books[(string)meta["active"]];
            string currency = (string)book["currency"];
            if (currency != "CNY" && currency != "USD")
                return null;
            var days = (Dictionary<string, object>)book["days"];
            var day = (Dictionary<string, object>)days[(string)ledger["date"]];
            DateTime at = DateTimeOffset.FromUnixTimeMilliseconds(Convert.ToInt64(day["lastAt"])).LocalDateTime;
            decimal amount = Convert.ToDecimal(ledger["lastBalance"], CultureInfo.InvariantCulture);
            if (at > DateTime.Now.AddMinutes(2) || at.ToString("yyyy-MM-dd") != (string)ledger["date"]
                || Math.Abs(amount - Convert.ToDecimal(day["lastUnits"]) / 100000000m) > 0.00000001m)
                return null;
            return new Record { Currency = currency == "CNY" ? "¥" : "$", At = at, Balance = amount,
                Used = Convert.ToDecimal(ledger["todayUsage"], CultureInfo.InvariantCulture) };
        }
        catch (Exception) { return null; }
    }

    public static string Read()
    {
        var data = Snapshot();
        if (data == null)
        {
            if (File.Exists(Path.Combine(HarnessRuntime.Home(), ".dshw-usage.json")))
                return "Harness  ·  暂无法核实余额\n本地账本可能正在更新或格式已改变";
            return "Harness  ·  暂无余额记录\n需要小鲸鱼组件的本地账本";
        }
        var at = data.At.ToString(data.Today ? "HH:mm" : "yyyy/MM/dd HH:mm");
        return "Harness  ·  " + at + " 记录\n上次余额 " + data.Currency + data.Balance.ToString("0.00##") +
            (data.Today ? "  ·  今日已用 " + data.Currency + data.Used.ToString("0.00##") : "\n今日暂无新记录");
    }
}
