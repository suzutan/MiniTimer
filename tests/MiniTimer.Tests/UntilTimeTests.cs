using System;
using System.IO;
using MiniTimer.Core;
using MiniTimer.Models;
using MiniTimer.Services;
using Xunit;

namespace MiniTimer.Tests;

public class UntilTimeTests
{
    static readonly TimeZoneInfo Jst = FixedZone(9);

    static TimeZoneInfo FixedZone(int offsetHours) =>
        TimeZoneInfo.CreateCustomTimeZone($"Test{offsetHours:+0;-0}", TimeSpan.FromHours(offsetHours), "Test", "Test");

    /// <summary>UTC+9 のローカル時刻 2026-11-{day} h:m:s を UTC にしたもの（手計算: 9時間引く）。</summary>
    static DateTime Local(int day, int h, int m, int s = 0) => new DateTime(2026, 11, day, h, m, s, DateTimeKind.Utc).AddHours(-9);

    static TimerSpec Spec(int h, int m, int preAlertSec = 0, bool repeat = false) =>
        new() { Mode = TimerMode.UntilTime, TargetTimeSec = h * 3600 + m * 60, PreAlertSec = preAlertSec, AutoRepeat = repeat };

    static TimerEvent Eval(TimerSpec s, TimerState st, DateTime nowUtc, out TimerSnapshot snap, bool silent = false)
        => TimerEngine.Evaluate(s, st, nowUtc, Jst, silent, out snap);

    [Theory]
    [InlineData(9, 7, 13)]  // UTC+9: ローカル 11/7 22:00 = UTC 11/7 13:00
    [InlineData(-5, 8, 3)]  // UTC-5: ローカル 11/7 22:00 = UTC 11/8 03:00（UTCでは翌日）
    public void Start_at_2200_for_2230_shows_30_minutes_left(int offsetHours, int utcDay, int utcHour)
    {
        var zone = FixedZone(offsetHours);
        var s = Spec(22, 30);
        var st = new TimerState();
        var start = new DateTime(2026, 11, utcDay, utcHour, 0, 0, DateTimeKind.Utc);

        TimerEngine.Start(s, st, start, zone);
        TimerEngine.Evaluate(s, st, start, zone, false, out var snap);

        Assert.Equal(TimerPhase.Counting, snap.Phase);
        Assert.Equal(1800, snap.DisplaySec);
        Assert.Equal(0, snap.Progress, 6);
        Assert.Equal(start.AddMinutes(30), st.TargetUtc);

        TimerEngine.Evaluate(s, st, start.AddMinutes(15), zone, false, out snap);
        Assert.Equal(900, snap.DisplaySec);
        Assert.Equal(0.5, snap.Progress, 6);
    }

    [Theory]
    [InlineData(22, 40, 0, 23 * 3600 + 50 * 60)]
    [InlineData(22, 30, 0, 24 * 3600)] // ちょうど目標時刻なら翌日
    [InlineData(22, 29, 59, 1)]
    public void Start_counts_to_the_next_occurrence(int h, int m, int sec, int expectedLeft)
    {
        var s = Spec(22, 30);
        var st = new TimerState();
        var now = Local(7, h, m, sec);
        TimerEngine.Start(s, st, now, Jst);
        Eval(s, st, now, out var snap);
        Assert.Equal(expectedLeft, snap.DisplaySec);
        Assert.Equal(now.AddSeconds(expectedLeft), st.TargetUtc);
    }

    [Fact]
    public void Idle_shows_live_time_left_before_start()
    {
        var s = Spec(22, 30);
        var st = new TimerState();
        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 0), out var snap));
        Assert.Equal(TimerPhase.Idle, snap.Phase);
        Assert.Equal(1800, snap.DisplaySec);
        Eval(s, st, Local(7, 22, 10), out snap);
        Assert.Equal(1200, snap.DisplaySec);
        Eval(s, st, Local(7, 22, 31), out snap);
        Assert.Equal(TimerPhase.Idle, snap.Phase);
        Assert.Equal(24 * 3600 - 60, snap.DisplaySec);
    }

    [Fact]
    public void PreAlert_and_End_fire_once_at_the_right_instants()
    {
        var s = Spec(22, 30, preAlertSec: 300);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);

        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 24, 59), out _));
        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, Local(7, 22, 25), out var snap));
        Assert.Equal(TimerPhase.PreAlert, snap.Phase);
        Assert.Equal(300, snap.DisplaySec);
        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 25, 1), out _));
        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 29, 59), out _));
        Assert.Equal(TimerEvent.End, Eval(s, st, Local(7, 22, 30), out snap));
        Assert.Equal(TimerPhase.Overdue, snap.Phase);
        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 31), out _));
    }

    [Fact]
    public void Overdue_shows_time_past_target()
    {
        var s = Spec(22, 30);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);
        Eval(s, st, Local(7, 22, 30), out _);
        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 42, 5), out var snap));
        Assert.Equal(TimerPhase.Overdue, snap.Phase);
        Assert.True(snap.Overdue);
        Assert.Equal(12 * 60 + 5, snap.DisplaySec);
        Assert.Equal(1, snap.Progress, 6);
    }

    [Fact]
    public void App_restart_keeps_counting_to_the_same_instant()
    {
        var dir = Path.Combine(Path.GetTempPath(), "minitimer_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(Path.Combine(dir, "settings.json"));
            var p = new Profile { Spec = Spec(22, 30, preAlertSec: 300) };
            TimerEngine.Start(p.Spec, p.State, Local(7, 22, 0), Jst);
            store.Save(new AppSettings { Profiles = { p } });

            var lp = Assert.Single(store.Load(out _).Profiles);
            Assert.Equal(TimerMode.UntilTime, lp.Spec.Mode);
            Assert.Equal(TimerEvent.None, Eval(lp.Spec, lp.State, Local(7, 22, 20), out var snap, silent: true));
            Assert.Equal(TimerPhase.Counting, snap.Phase);
            Assert.Equal(600, snap.DisplaySec);
            Assert.Equal(TimerEvent.PreAlert, Eval(lp.Spec, lp.State, Local(7, 22, 25), out _));
            Assert.Equal(TimerEvent.End, Eval(lp.Spec, lp.State, Local(7, 22, 30), out _));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void App_restarted_after_target_shows_overdue_without_alerts()
    {
        var s = Spec(22, 30, preAlertSec: 300);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);
        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 45), out var snap, silent: true));
        Assert.Equal(TimerPhase.Overdue, snap.Phase);
        Assert.Equal(15 * 60, snap.DisplaySec);
        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 46), out _));
    }

    [Fact]
    public void Daily_repeat_moves_target_to_the_same_time_next_day()
    {
        var s = Spec(22, 30, preAlertSec: 300, repeat: true);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);

        Assert.Equal(TimerEvent.End, Eval(s, st, Local(7, 22, 30), out var snap));
        Assert.Equal(1, snap.Cycles);
        Assert.Equal(TimerPhase.Counting, snap.Phase);
        Assert.Equal(24 * 3600, snap.DisplaySec);
        Assert.Equal(Local(8, 22, 30), st.TargetUtc);

        Assert.Equal(TimerEvent.None, Eval(s, st, Local(8, 22, 24, 59), out _));
        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, Local(8, 22, 25), out _));
        Assert.Equal(TimerEvent.End, Eval(s, st, Local(8, 22, 30), out snap));
        Assert.Equal(2, snap.Cycles);
        Assert.Equal(Local(9, 22, 30), st.TargetUtc);
    }

    [Fact]
    public void Daily_repeat_fast_forwards_over_the_days_the_app_was_closed()
    {
        var s = Spec(22, 30, preAlertSec: 300, repeat: true);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);
        Eval(s, st, Local(7, 22, 10), out _); // アプリ終了前

        // 11/7, 8, 9, 10 の 22:30 を過ぎた 11/10 23:00 に再起動
        Assert.Equal(TimerEvent.None, Eval(s, st, Local(10, 23, 0), out var snap, silent: true));
        Assert.Equal(4, snap.Cycles);
        Assert.Equal(TimerPhase.Counting, snap.Phase);
        Assert.Equal(23 * 3600 + 30 * 60, snap.DisplaySec);
        Assert.Equal(Local(11, 22, 30), st.TargetUtc);

        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, Local(11, 22, 25), out _));
        Assert.Equal(TimerEvent.End, Eval(s, st, Local(11, 22, 30), out snap));
        Assert.Equal(5, snap.Cycles);
    }

    [Fact]
    public void TogglePause_and_adjust_while_running_do_nothing()
    {
        var s = Spec(22, 30);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);

        TimerEngine.TogglePause(s, st, Local(7, 22, 10), Jst);
        Assert.Equal(RunStatus.Running, st.Status);
        TimerEngine.Pause(s, st, Local(7, 22, 10));
        Assert.Equal(RunStatus.Running, st.Status);
        TimerEngine.Adjust(s, st, Local(7, 22, 10), 60);

        Eval(s, st, Local(7, 22, 20), out var snap);
        Assert.Equal(RunStatus.Running, snap.Status);
        Assert.Equal(600, snap.DisplaySec);
    }

    [Fact]
    public void Restart_resolves_the_target_again_from_now()
    {
        var s = Spec(22, 30);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);
        Eval(s, st, Local(7, 22, 30), out _);

        TimerEngine.Restart(s, st, Local(7, 22, 40), Jst);
        Eval(s, st, Local(7, 22, 40), out var snap);
        Assert.Equal(TimerPhase.Counting, snap.Phase);
        Assert.Equal(23 * 3600 + 50 * 60, snap.DisplaySec);
        Assert.Equal(Local(8, 22, 30), st.TargetUtc);
    }

    [Fact]
    public void Reset_clears_the_target()
    {
        var s = Spec(22, 30);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);
        TimerEngine.Reset(st);
        Assert.Null(st.TargetUtc);
        Eval(s, st, Local(7, 22, 10), out var snap);
        Assert.Equal(TimerPhase.Idle, snap.Phase);
        Assert.Equal(1200, snap.DisplaySec);
    }

    [Fact]
    public void Retarget_to_an_earlier_time_does_not_refire_the_passed_pre_alert()
    {
        var s = Spec(22, 30, preAlertSec: 300);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);
        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, Local(7, 22, 26), out _));

        s.TargetTimeSec = 22 * 3600 + 28 * 60;
        TimerEngine.Retarget(s, st, Local(7, 22, 26), Jst);
        TimerEngine.Resync(s, st, Local(7, 22, 26), Jst);

        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 26, 1), out var snap));
        Assert.Equal(119, snap.DisplaySec);
        Assert.Equal(TimerEvent.End, Eval(s, st, Local(7, 22, 28), out _));
    }

    [Fact]
    public void Retarget_to_a_later_time_rearms_alerts()
    {
        var s = Spec(22, 30, preAlertSec: 300);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);
        Assert.Equal(TimerEvent.End, Eval(s, st, Local(7, 22, 30), out _));

        s.TargetTimeSec = 23 * 3600;
        TimerEngine.Retarget(s, st, Local(7, 22, 35), Jst);
        TimerEngine.Resync(s, st, Local(7, 22, 35), Jst);

        Eval(s, st, Local(7, 22, 35), out var snap);
        Assert.Equal(TimerPhase.Counting, snap.Phase);
        Assert.Equal(25 * 60, snap.DisplaySec);
        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, Local(7, 22, 55), out _));
        Assert.Equal(TimerEvent.End, Eval(s, st, Local(7, 23, 0), out _));
    }

    [Fact]
    public void Retarget_to_a_passed_time_counts_to_tomorrow()
    {
        var s = Spec(22, 30);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);

        s.TargetTimeSec = 21 * 3600;
        TimerEngine.Retarget(s, st, Local(7, 22, 10), Jst);
        TimerEngine.Resync(s, st, Local(7, 22, 10), Jst);

        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 10), out var snap));
        Assert.Equal(22 * 3600 + 50 * 60, snap.DisplaySec);
    }

    [Fact]
    public void Resync_without_a_target_change_keeps_the_overdue_state()
    {
        var s = Spec(22, 30);
        var st = new TimerState();
        TimerEngine.Start(s, st, Local(7, 22, 0), Jst);
        Assert.Equal(TimerEvent.End, Eval(s, st, Local(7, 22, 30), out _));

        TimerEngine.Resync(s, st, Local(7, 22, 35), Jst); // 色などだけを変えて保存

        Assert.Equal(TimerEvent.None, Eval(s, st, Local(7, 22, 35), out var snap));
        Assert.Equal(TimerPhase.Overdue, snap.Phase);
        Assert.Equal(5 * 60, snap.DisplaySec);
    }

    [Fact]
    public void Target_inside_a_daylight_saving_gap_still_counts_down()
    {
        // 2026-03-08 02:00 PST に 03:00 PDT へ飛ぶので 02:30 は存在しない
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
        var s = new TimerSpec { Mode = TimerMode.UntilTime, TargetTimeSec = 2 * 3600 + 30 * 60, PreAlertSec = 0 };
        var st = new TimerState();
        var now = new DateTime(2026, 3, 8, 7, 0, 0, DateTimeKind.Utc); // 3/7 23:00 PST

        TimerEngine.Start(s, st, now, zone);
        TimerEngine.Evaluate(s, st, now, zone, false, out var snap);

        Assert.Equal(TimerPhase.Counting, snap.Phase);
        // 03:00 PDT (10:00 UTC) から 03:30 PDT (10:30 UTC) のどこか
        Assert.InRange(st.TargetUtc!.Value, new DateTime(2026, 3, 8, 10, 0, 0, DateTimeKind.Utc), new DateTime(2026, 3, 8, 10, 30, 0, DateTimeKind.Utc));
    }
}
