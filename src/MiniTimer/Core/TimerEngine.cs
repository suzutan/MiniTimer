using System;

namespace MiniTimer.Core;

public enum TimerMode { CountDown, CountUp, SpawnWindow, UntilTime }
public enum RunStatus { Idle, Running, Paused }
public enum TimerPhase { Idle, Counting, PreAlert, WindowOpen, Overdue }
public enum TimerEvent { None = 0, PreAlert = 1, WindowOpen = 2, End = 3 }

/// <summary>タイマーの設定（秒単位）。</summary>
public sealed class TimerSpec
{
    public TimerMode Mode { get; set; } = TimerMode.CountDown;
    /// <summary>カウントダウンの時間。</summary>
    public int DurationSec { get; set; } = 600;
    /// <summary>湧き幅の最小。</summary>
    public int MinSec { get; set; } = 1800;
    /// <summary>湧き幅の最大。</summary>
    public int MaxSec { get; set; } = 2700;
    /// <summary>カウントアップで通知する経過時間（0=通知なし）。</summary>
    public int CountUpAlertSec { get; set; }
    /// <summary>時刻指定の目標時刻（ローカル時刻の0時からの秒、0〜86399）。</summary>
    public int TargetTimeSec { get; set; }
    /// <summary>事前通知（目標の何秒前か。0=なし）。</summary>
    public int PreAlertSec { get; set; } = 60;
    public bool AutoRepeat { get; set; }

    public TimerSpec Clone() => (TimerSpec)MemberwiseClone();
}

/// <summary>実行状態。開始時刻を絶対時刻(UTC)で持つので再起動後も継続できる。</summary>
public sealed class TimerState
{
    public RunStatus Status { get; set; } = RunStatus.Idle;
    public DateTime? AnchorUtc { get; set; }
    /// <summary>時刻指定で今のサイクルが終わる絶対時刻(UTC)。開始時に決まる。</summary>
    public DateTime? TargetUtc { get; set; }
    public double PausedElapsedSec { get; set; }
    public bool FiredPre { get; set; }
    public bool FiredOpen { get; set; }
    public bool FiredEnd { get; set; }
    public int Cycles { get; set; }

    public TimerState Clone() => (TimerState)MemberwiseClone();
}

public readonly record struct TimerSnapshot(
    TimerPhase Phase,
    RunStatus Status,
    double ElapsedSec,
    int DisplaySec,
    bool Overdue,
    double Progress,
    int Cycles);

public static class TimerEngine
{
    /// <summary>今のサイクルの長さ（リピート周期・終了点）。0なら終了点なし。</summary>
    public static double PeriodSec(TimerSpec s, TimerState st) => s.Mode switch
    {
        TimerMode.CountDown => Math.Max(0, s.DurationSec),
        TimerMode.SpawnWindow => Math.Max(Math.Max(0, s.MinSec), s.MaxSec),
        TimerMode.CountUp => Math.Max(0, s.CountUpAlertSec),
        TimerMode.UntilTime => st.AnchorUtc is DateTime a && st.TargetUtc is DateTime t ? Math.Max(0, (t - a).TotalSeconds) : 0,
        _ => 0,
    };

    /// <summary>一時停止と経過の補正ができるか。時刻指定は絶対時刻に向かうのでできない。</summary>
    public static bool CanPauseOrAdjust(TimerMode mode) => mode != TimerMode.UntilTime;

    /// <summary>ローカル時刻 secOfDay が nowUtc より後に最初に来る絶対時刻(UTC)。</summary>
    static DateTime NextOccurrenceUtc(int secOfDay, DateTime nowUtc, TimeZoneInfo zone)
    {
        var today = DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone).Date, DateTimeKind.Unspecified);
        var t = OccurrenceUtc(today, secOfDay, zone);
        return t > nowUtc ? t : OccurrenceUtc(today.AddDays(1), secOfDay, zone);
    }

    // ConvertTimeToUtc は夏時間の飛び越し時刻で例外を出すので、オフセットを引いて求める
    static DateTime OccurrenceUtc(DateTime localDate, int secOfDay, TimeZoneInfo zone)
    {
        var local = localDate.AddSeconds(secOfDay);
        return DateTime.SpecifyKind(local - zone.GetUtcOffset(local), DateTimeKind.Utc);
    }

    static double? OpenSec(TimerSpec s) =>
        s.Mode == TimerMode.SpawnWindow && s.MinSec > 0 && s.MinSec < s.MaxSec ? s.MinSec : null;

    static double? PreSec(TimerSpec s, TimerState st)
    {
        double target = s.Mode == TimerMode.SpawnWindow && s.MinSec > 0 ? s.MinSec : PeriodSec(s, st);
        if (s.PreAlertSec <= 0 || target <= 0 || s.PreAlertSec >= target) return null;
        return target - s.PreAlertSec;
    }

    public static double Elapsed(TimerState st, DateTime nowUtc) => st.Status switch
    {
        RunStatus.Running when st.AnchorUtc is DateTime a => Math.Max(0, (nowUtc - a).TotalSeconds),
        RunStatus.Paused => Math.Max(0, st.PausedElapsedSec),
        _ => 0,
    };

    // ---- 操作 ----

    public static void Start(TimerSpec s, TimerState st, DateTime nowUtc, TimeZoneInfo zone)
    {
        switch (st.Status)
        {
            case RunStatus.Idle:
                Restart(s, st, nowUtc, zone);
                break;
            case RunStatus.Paused:
                st.AnchorUtc = nowUtc.AddSeconds(-Math.Max(0, st.PausedElapsedSec));
                st.PausedElapsedSec = 0;
                st.Status = RunStatus.Running;
                break;
        }
    }

    public static void Restart(TimerSpec s, TimerState st, DateTime nowUtc, TimeZoneInfo zone)
    {
        st.Status = RunStatus.Running;
        st.AnchorUtc = nowUtc;
        st.TargetUtc = s.Mode == TimerMode.UntilTime ? NextOccurrenceUtc(s.TargetTimeSec, nowUtc, zone) : null;
        st.PausedElapsedSec = 0;
        st.Cycles = 0;
        ClearFlags(st);
    }

    public static void Pause(TimerSpec s, TimerState st, DateTime nowUtc)
    {
        if (st.Status != RunStatus.Running || !CanPauseOrAdjust(s.Mode)) return;
        st.PausedElapsedSec = Elapsed(st, nowUtc);
        st.AnchorUtc = null;
        st.Status = RunStatus.Paused;
    }

    public static void TogglePause(TimerSpec s, TimerState st, DateTime nowUtc, TimeZoneInfo zone)
    {
        if (st.Status == RunStatus.Running) Pause(s, st, nowUtc);
        else Start(s, st, nowUtc, zone);
    }

    public static void Reset(TimerState st)
    {
        st.Status = RunStatus.Idle;
        st.AnchorUtc = null;
        st.TargetUtc = null;
        st.PausedElapsedSec = 0;
        st.Cycles = 0;
        ClearFlags(st);
    }

    /// <summary>経過時間を delta 秒ずらす（押し忘れ補正）。</summary>
    public static void Adjust(TimerSpec s, TimerState st, DateTime nowUtc, double deltaSec)
    {
        if (!CanPauseOrAdjust(s.Mode)) return;
        if (st.Status == RunStatus.Running && st.AnchorUtc is DateTime a)
        {
            var na = a.AddSeconds(-deltaSec);
            st.AnchorUtc = na > nowUtc ? nowUtc : na;
        }
        else if (st.Status == RunStatus.Paused)
        {
            st.PausedElapsedSec = Math.Max(0, st.PausedElapsedSec + deltaSec);
        }
        else return;

        // 戻した場合はまだ到達していない閾値のフラグを下ろす（進めた場合は次の評価で通知される）
        double e = Elapsed(st, nowUtc);
        if (PreSec(s, st) is not double p || e < p) st.FiredPre = false;
        if (OpenSec(s) is not double o || e < o) st.FiredOpen = false;
        double period = PeriodSec(s, st);
        if (period <= 0 || e < period) st.FiredEnd = false;
    }

    /// <summary>時刻指定の目標時刻を変えたとき、今から見た次の発生時刻に向け直す。続けて Resync を呼ぶ。</summary>
    public static void Retarget(TimerSpec s, TimerState st, DateTime nowUtc, TimeZoneInfo zone)
    {
        if (s.Mode != TimerMode.UntilTime || st.Status == RunStatus.Idle) return;
        st.TargetUtc = NextOccurrenceUtc(s.TargetTimeSec, nowUtc, zone);
    }

    /// <summary>設定変更後、既に過ぎた閾値を通知せずに既読扱いにする。</summary>
    public static void Resync(TimerSpec s, TimerState st, DateTime nowUtc, TimeZoneInfo zone)
    {
        if (st.Status == RunStatus.Idle) return;
        double e = Elapsed(st, nowUtc);
        st.FiredPre = PreSec(s, st) is double p && e >= p;
        st.FiredOpen = OpenSec(s) is double o && e >= o;
        double period = PeriodSec(s, st);
        st.FiredEnd = period > 0 && e >= period && !s.AutoRepeat;
        Evaluate(s, st, nowUtc, zone, silent: true, out _);
    }

    static void ClearFlags(TimerState st)
    {
        st.FiredPre = st.FiredOpen = st.FiredEnd = false;
    }

    static TimerEvent Max(TimerEvent a, TimerEvent b) => (int)a >= (int)b ? a : b;

    /// <summary>
    /// 現在時刻で状態を進め、表示用スナップショットと発生したイベントを返す。
    /// silent=true のときは閾値を既読にするだけでイベントは返さない（起動時の復元用）。
    /// zone は時刻の解決に使う（呼び出し側は TimeZoneInfo.Local を渡す）。
    /// </summary>
    public static TimerEvent Evaluate(TimerSpec s, TimerState st, DateTime nowUtc, TimeZoneInfo zone, bool silent, out TimerSnapshot snap)
    {
        if (st.Status == RunStatus.Running && (st.AnchorUtc is null || s.Mode == TimerMode.UntilTime && st.TargetUtc is null)) Reset(st);
        if (st.Status == RunStatus.Idle)
        {
            snap = IdleSnapshot(s, nowUtc, zone);
            return TimerEvent.None;
        }

        var ev = TimerEvent.None;
        double period = PeriodSec(s, st);
        double e = Elapsed(st, nowUtc);

        if (s.AutoRepeat && period > 0 && e >= period)
        {
            // 何周分経っていても一度にまとめて早送りする
            long k = s.Mode == TimerMode.UntilTime ? AdvanceDays(s, st, nowUtc, zone) : AdvancePeriods(st, e, period);
            st.Cycles = (int)Math.Min(int.MaxValue, st.Cycles + k);
            ClearFlags(st);
            ev = TimerEvent.End;
            period = PeriodSec(s, st);
            e = Elapsed(st, nowUtc);
        }

        if (PreSec(s, st) is double p && e >= p && !st.FiredPre) { st.FiredPre = true; ev = Max(ev, TimerEvent.PreAlert); }
        if (OpenSec(s) is double o && e >= o && !st.FiredOpen) { st.FiredOpen = true; ev = Max(ev, TimerEvent.WindowOpen); }
        if (period > 0 && e >= period && !st.FiredEnd) { st.FiredEnd = true; ev = Max(ev, TimerEvent.End); }

        snap = BuildSnapshot(s, st, e);
        return silent ? TimerEvent.None : ev;
    }

    /// <summary>周期分だけ開始点を進め、進めた周回数を返す。</summary>
    static long AdvancePeriods(TimerState st, double e, double period)
    {
        long k = (long)Math.Floor(e / period);
        double shift = k * period;
        if (st.Status == RunStatus.Running)
            st.AnchorUtc = st.AnchorUtc!.Value.AddSeconds(shift);
        else
            st.PausedElapsedSec = Math.Max(0, st.PausedElapsedSec - shift);
        return k;
    }

    /// <summary>時刻指定のリピート: 次の発生時刻へ進め、過ぎた日数を返す。</summary>
    static long AdvanceDays(TimerSpec s, TimerState st, DateTime nowUtc, TimeZoneInfo zone)
    {
        var next = NextOccurrenceUtc(s.TargetTimeSec, nowUtc, zone);
        long k = Math.Max(1, (long)Math.Round((next - st.TargetUtc!.Value).TotalDays));
        st.AnchorUtc = next.AddDays(-1);
        st.TargetUtc = next;
        return k;
    }

    static TimerSnapshot IdleSnapshot(TimerSpec s, DateTime nowUtc, TimeZoneInfo zone)
    {
        int disp = s.Mode switch
        {
            TimerMode.CountDown => s.DurationSec,
            TimerMode.SpawnWindow => s.MinSec > 0 ? s.MinSec : s.MaxSec,
            TimerMode.UntilTime => Ceil((NextOccurrenceUtc(s.TargetTimeSec, nowUtc, zone) - nowUtc).TotalSeconds),
            _ => 0,
        };
        return new TimerSnapshot(TimerPhase.Idle, RunStatus.Idle, 0, Math.Max(0, disp), false, 0, 0);
    }

    static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    static int Ceil(double v) => (int)Math.Ceiling(Math.Max(0, v) - 1e-9);
    static int Floor(double v) => (int)Math.Floor(Math.Max(0, v) + 1e-9);

    static TimerSnapshot BuildSnapshot(TimerSpec s, TimerState st, double e)
    {
        bool prePassed = PreSec(s, st) is double p && e >= p;
        double period = PeriodSec(s, st);
        switch (s.Mode)
        {
            case TimerMode.CountDown:
            case TimerMode.UntilTime:
            {
                double rem = period - e;
                if (rem > 0)
                    return new(prePassed ? TimerPhase.PreAlert : TimerPhase.Counting, st.Status, e, Ceil(rem), false,
                        period > 0 ? Clamp01(e / period) : 0, st.Cycles);
                return new(TimerPhase.Overdue, st.Status, e, Floor(-rem), true, 1, st.Cycles);
            }
            case TimerMode.SpawnWindow:
            {
                double min = Math.Max(0, s.MinSec), max = period;
                if (e < min)
                    return new(prePassed ? TimerPhase.PreAlert : TimerPhase.Counting, st.Status, e, Ceil(min - e), false,
                        Clamp01(e / min), st.Cycles);
                if (e < max)
                    return new(TimerPhase.WindowOpen, st.Status, e, Ceil(max - e), false,
                        max > min ? Clamp01((e - min) / (max - min)) : 1, st.Cycles);
                return new(TimerPhase.Overdue, st.Status, e, Floor(e - max), true, 1, st.Cycles);
            }
            default: // CountUp
            {
                if (period <= 0)
                    return new(TimerPhase.Counting, st.Status, e, Floor(e), false, 0, st.Cycles);
                if (e >= period)
                    return new(TimerPhase.Overdue, st.Status, e, Floor(e), false, 1, st.Cycles);
                return new(prePassed ? TimerPhase.PreAlert : TimerPhase.Counting, st.Status, e, Floor(e), false,
                    Clamp01(e / period), st.Cycles);
            }
        }
    }

    public static string Format(int totalSec)
    {
        if (totalSec < 0) totalSec = 0;
        int h = totalSec / 3600, m = totalSec / 60 % 60, sec = totalSec % 60;
        return h > 0 ? $"{h}:{m:00}:{sec:00}" : $"{m:00}:{sec:00}";
    }
}
