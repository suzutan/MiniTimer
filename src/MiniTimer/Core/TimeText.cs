using System;
using System.Globalization;
using System.Text;

namespace MiniTimer.Core;

/// <summary>時間入力の解析。「90」=90分、「1:30」=1分30秒、「1:30:00」=1時間30分、「45s」「2h」「30分」なども可。</summary>
public static class TimeText
{
    public static bool TryParse(string? text, out int seconds)
    {
        seconds = 0;
        if (text is null) return false;
        var s = Normalize(text).Trim();
        if (s.Length == 0) return false;

        if (s.Contains(':'))
        {
            var parts = s.Split(':');
            if (parts.Length is < 2 or > 3) return false;
            var nums = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out nums[i])) return false;
            long total = parts.Length == 2
                ? nums[0] * 60L + nums[1]
                : nums[0] * 3600L + nums[1] * 60L + nums[2];
            if (total > int.MaxValue) return false;
            seconds = (int)total;
            return true;
        }

        double mult = 60; // 単位なしは分
        string lower = s.ToLowerInvariant();
        foreach (var (suffix, m) in new (string, double)[] { ("時間", 3600), ("分", 60), ("秒", 1), ("h", 3600), ("m", 60), ("s", 1) })
        {
            if (lower.EndsWith(suffix, StringComparison.Ordinal))
            {
                mult = m;
                lower = lower[..^suffix.Length].Trim();
                break;
            }
        }
        if (!double.TryParse(lower, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) || v < 0) return false;
        var r = Math.Round(v * mult);
        if (r > int.MaxValue) return false;
        seconds = (int)r;
        return true;
    }

    public static string ToInput(int seconds) => TimerEngine.Format(seconds);

    /// <summary>24時間表記の時刻「22:30」「7:05」「22:30:15」を0時からの秒に変換する。</summary>
    public static bool TryParseClock(string? text, out int secOfDay)
    {
        secOfDay = 0;
        if (text is null) return false;
        var parts = Normalize(text).Trim().Split(':');
        if (parts.Length is < 2 or > 3) return false;
        var n = new int[3];
        for (int i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return false;
        if (n[0] > 23 || n[1] > 59 || n[2] > 59) return false;
        secOfDay = n[0] * 3600 + n[1] * 60 + n[2];
        return true;
    }

    /// <summary>0時からの秒を「22:30」（秒があれば「22:30:15」）にする。</summary>
    public static string ToClock(int secOfDay)
    {
        int h = secOfDay / 3600, m = secOfDay / 60 % 60, s = secOfDay % 60;
        return s == 0 ? $"{h:00}:{m:00}" : $"{h:00}:{m:00}:{s:00}";
    }

    static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (c >= '０' && c <= '９') sb.Append((char)('0' + (c - '０')));
            else if (c == '：') sb.Append(':');
            else if (c == '．') sb.Append('.');
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
