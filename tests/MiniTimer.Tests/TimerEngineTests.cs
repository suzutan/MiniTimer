using System;
using System.IO;
using System.Windows.Input;
using MiniTimer.Core;
using MiniTimer.Models;
using MiniTimer.Services;
using Xunit;

namespace MiniTimer.Tests;

public class TimerEngineTests
{
    static readonly DateTime T0 = new(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc);
    static readonly TimeZoneInfo Zone = TimeZoneInfo.Utc;

    static TimerEvent Eval(TimerSpec s, TimerState st, double atSec, out TimerSnapshot snap, bool silent = false)
        => TimerEngine.Evaluate(s, st, T0.AddSeconds(atSec), Zone, silent, out snap);

    [Fact]
    public void Countdown_PreAlert_then_End_once()
    {
        var s = new TimerSpec { Mode = TimerMode.CountDown, DurationSec = 600, PreAlertSec = 60 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);

        Assert.Equal(TimerEvent.None, Eval(s, st, 100, out var snap));
        Assert.Equal(TimerPhase.Counting, snap.Phase);
        Assert.Equal(500, snap.DisplaySec);

        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, 540, out snap));
        Assert.Equal(TimerPhase.PreAlert, snap.Phase);
        Assert.Equal(TimerEvent.None, Eval(s, st, 541, out _));

        Assert.Equal(TimerEvent.End, Eval(s, st, 600, out snap));
        Assert.Equal(TimerPhase.Overdue, snap.Phase);
        Assert.Equal(TimerEvent.None, Eval(s, st, 700, out snap));
        Assert.True(snap.Overdue);
        Assert.Equal(100, snap.DisplaySec);
    }

    [Fact]
    public void Countdown_display_rounds_up_remaining()
    {
        var s = new TimerSpec { Mode = TimerMode.CountDown, DurationSec = 60, PreAlertSec = 0 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Eval(s, st, 0.1, out var snap);
        Assert.Equal(60, snap.DisplaySec);
        Eval(s, st, 59.5, out snap);
        Assert.Equal(1, snap.DisplaySec);
    }

    [Fact]
    public void Restore_after_end_is_silent_and_overdue()
    {
        var s = new TimerSpec { Mode = TimerMode.CountDown, DurationSec = 600, PreAlertSec = 60 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Assert.Equal(TimerEvent.None, Eval(s, st, 3600, out var snap, silent: true));
        Assert.Equal(TimerPhase.Overdue, snap.Phase);
        Assert.True(st.FiredPre && st.FiredEnd);
        Assert.Equal(TimerEvent.None, Eval(s, st, 3601, out _));
    }

    [Fact]
    public void Repeat_closed_for_three_and_half_periods_fast_forwards_silently()
    {
        var s = new TimerSpec { Mode = TimerMode.CountDown, DurationSec = 600, PreAlertSec = 60, AutoRepeat = true };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Assert.Equal(TimerEvent.None, Eval(s, st, 3.5 * 600, out var snap, silent: true));
        Assert.Equal(3, snap.Cycles);
        Assert.Equal(300, snap.ElapsedSec, 3);
        Assert.Equal(TimerPhase.Counting, snap.Phase);
        Assert.Equal(T0.AddSeconds(1800), st.AnchorUtc);
        // 次の周期は通常通り通知
        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, 1800 + 540, out _));
        Assert.Equal(TimerEvent.End, Eval(s, st, 1800 + 600, out snap));
        Assert.Equal(4, snap.Cycles);
    }

    [Fact]
    public void Repeat_big_jump_non_silent_fires_single_end()
    {
        var s = new TimerSpec { Mode = TimerMode.CountDown, DurationSec = 60, PreAlertSec = 10, AutoRepeat = true };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Eval(s, st, 1, out _);
        Assert.Equal(TimerEvent.End, Eval(s, st, 60 * 100 + 55, out var snap)); // スリープ復帰など
        Assert.Equal(100, snap.Cycles);
        Assert.True(snap.ElapsedSec < 60);
    }

    [Fact]
    public void SpawnWindow_phases_and_events()
    {
        var s = new TimerSpec { Mode = TimerMode.SpawnWindow, MinSec = 1800, MaxSec = 2700, PreAlertSec = 60 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Assert.Equal(TimerEvent.None, Eval(s, st, 100, out var snap));
        Assert.Equal(TimerPhase.Counting, snap.Phase);
        Assert.Equal(1700, snap.DisplaySec);
        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, 1740, out _));
        Assert.Equal(TimerEvent.WindowOpen, Eval(s, st, 1800, out snap));
        Assert.Equal(TimerPhase.WindowOpen, snap.Phase);
        Assert.Equal(900, snap.DisplaySec);
        Assert.Equal(TimerEvent.End, Eval(s, st, 2700, out snap));
        Assert.Equal(TimerPhase.Overdue, snap.Phase);
    }

    [Fact]
    public void SpawnWindow_closed_across_max_restores_overdue_without_events()
    {
        var s = new TimerSpec { Mode = TimerMode.SpawnWindow, MinSec = 1800, MaxSec = 2700, PreAlertSec = 60 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Eval(s, st, 600, out _); // アプリ終了前
        Assert.Equal(TimerEvent.None, Eval(s, st, 5000, out var snap, silent: true)); // 再起動
        Assert.Equal(TimerPhase.Overdue, snap.Phase);
        Assert.Equal(2300, snap.DisplaySec);
        Assert.Equal(TimerEvent.None, Eval(s, st, 5001, out _));
    }

    [Fact]
    public void SpawnWindow_restored_inside_window_does_not_refire_open()
    {
        var s = new TimerSpec { Mode = TimerMode.SpawnWindow, MinSec = 1800, MaxSec = 2700, PreAlertSec = 60 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Eval(s, st, 2000, out var snap, silent: true);
        Assert.Equal(TimerPhase.WindowOpen, snap.Phase);
        Assert.Equal(TimerEvent.None, Eval(s, st, 2001, out _));
        Assert.Equal(TimerEvent.End, Eval(s, st, 2700, out _));
    }

    [Fact]
    public void Pause_and_resume_keep_elapsed()
    {
        var s = new TimerSpec { Mode = TimerMode.CountUp };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        TimerEngine.Pause(s, st, T0.AddSeconds(100));
        Eval(s, st, 500, out var snap);
        Assert.Equal(RunStatus.Paused, snap.Status);
        Assert.Equal(100, snap.DisplaySec);
        TimerEngine.Start(s, st, T0.AddSeconds(1000), Zone);
        Eval(s, st, 1050, out snap);
        Assert.Equal(150, snap.DisplaySec);
    }

    [Fact]
    public void Adjust_backwards_rearms_alerts()
    {
        var s = new TimerSpec { Mode = TimerMode.CountDown, DurationSec = 600, PreAlertSec = 60 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Assert.Equal(TimerEvent.End, Eval(s, st, 600, out _));
        TimerEngine.Adjust(s, st, T0.AddSeconds(600), -120); // 経過480秒相当
        Assert.False(st.FiredEnd);
        Assert.False(st.FiredPre);
        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, 600 + 60, out _));
    }

    [Fact]
    public void Adjust_forward_makes_elapsed_larger()
    {
        var s = new TimerSpec { Mode = TimerMode.CountUp };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        TimerEngine.Adjust(s, st, T0.AddSeconds(10), 60);
        Eval(s, st, 10, out var snap);
        Assert.Equal(70, snap.DisplaySec);
    }

    [Fact]
    public void CountUp_with_threshold()
    {
        var s = new TimerSpec { Mode = TimerMode.CountUp, CountUpAlertSec = 300, PreAlertSec = 30 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Assert.Equal(TimerEvent.PreAlert, Eval(s, st, 270, out _));
        Assert.Equal(TimerEvent.End, Eval(s, st, 300, out var snap));
        Assert.Equal(TimerPhase.Overdue, snap.Phase);
        Assert.Equal(300, snap.DisplaySec);
        Assert.False(snap.Overdue); // カウントアップは「+」を付けない
    }

    [Fact]
    public void CountUp_without_threshold_never_fires()
    {
        var s = new TimerSpec { Mode = TimerMode.CountUp, CountUpAlertSec = 0, PreAlertSec = 60 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Assert.Equal(TimerEvent.None, Eval(s, st, 99999, out var snap));
        Assert.Equal(TimerPhase.Counting, snap.Phase);
    }

    [Fact]
    public void Idle_shows_configured_time()
    {
        var st = new TimerState();
        Eval(new TimerSpec { Mode = TimerMode.CountDown, DurationSec = 90 }, st, 0, out var snap);
        Assert.Equal(TimerPhase.Idle, snap.Phase);
        Assert.Equal(90, snap.DisplaySec);
    }

    [Fact]
    public void Resync_after_extending_duration_rearms_end()
    {
        var s = new TimerSpec { Mode = TimerMode.CountDown, DurationSec = 60, PreAlertSec = 0 };
        var st = new TimerState();
        TimerEngine.Start(s, st, T0, Zone);
        Assert.Equal(TimerEvent.End, Eval(s, st, 70, out _));
        s.DurationSec = 120;
        TimerEngine.Resync(s, st, T0.AddSeconds(70), Zone);
        Assert.False(st.FiredEnd);
        Assert.Equal(TimerEvent.End, Eval(s, st, 120, out _));
    }

    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(59, "00:59")]
    [InlineData(600, "10:00")]
    [InlineData(3600, "1:00:00")]
    [InlineData(5025, "1:23:45")]
    public void Format(int sec, string expected) => Assert.Equal(expected, TimerEngine.Format(sec));
}

public class TimeTextTests
{
    [Theory]
    [InlineData("90", 5400)]
    [InlineData("1:30", 90)]
    [InlineData("1:30:00", 5400)]
    [InlineData("45s", 45)]
    [InlineData("2h", 7200)]
    [InlineData("30分", 1800)]
    [InlineData("１０：００", 600)]
    [InlineData("1.5", 90)]
    public void Parses(string text, int expected)
    {
        Assert.True(TimeText.TryParse(text, out var s));
        Assert.Equal(expected, s);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1:2:3:4")]
    [InlineData("-5")]
    public void Rejects(string text) => Assert.False(TimeText.TryParse(text, out _));

    [Theory]
    [InlineData("22:30", 22 * 3600 + 30 * 60)]
    [InlineData("7:05", 7 * 3600 + 5 * 60)]
    [InlineData("22:30:15", 22 * 3600 + 30 * 60 + 15)]
    [InlineData("0:00", 0)]
    [InlineData("23:59:59", 86399)]
    [InlineData("２２：３０", 22 * 3600 + 30 * 60)]
    public void Parses_clock_time_as_seconds_since_midnight(string text, int expected)
    {
        Assert.True(TimeText.TryParseClock(text, out var s));
        Assert.Equal(expected, s);
    }

    [Theory]
    [InlineData("24:00")]
    [InlineData("12:60")]
    [InlineData("12:30:60")]
    [InlineData("abc")]
    [InlineData("22")]
    [InlineData("")]
    [InlineData("22:")]
    [InlineData("1:2:3:4")]
    [InlineData("-1:00")]
    public void Rejects_invalid_clock_time(string text) => Assert.False(TimeText.TryParseClock(text, out _));

    [Theory]
    [InlineData(22 * 3600 + 30 * 60, "22:30")]
    [InlineData(7 * 3600 + 5 * 60, "07:05")]
    [InlineData(22 * 3600 + 30 * 60 + 15, "22:30:15")]
    [InlineData(0, "00:00")]
    public void Formats_clock_time(int sec, string expected) => Assert.Equal(expected, TimeText.ToClock(sec));
}

public class HotkeyTests
{
    [Fact]
    public void RoundTrip()
    {
        Assert.True(Hotkey.TryParse("Ctrl+Alt+F1", out var hk));
        Assert.Equal(ModifierKeys.Control | ModifierKeys.Alt, hk.Modifiers);
        Assert.Equal(Key.F1, hk.Key);
        Assert.Equal("Ctrl+Alt+F1", hk.ToString());
        Assert.Equal(0x3u, hk.NativeModifiers);
    }

    [Fact]
    public void Digits_map_to_D_keys()
    {
        Assert.True(Hotkey.TryParse("Shift+1", out var hk));
        Assert.Equal(Key.D1, hk.Key);
        Assert.Equal("Shift+1", hk.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+12")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+Nope")]
    public void Rejects(string text) => Assert.False(Hotkey.TryParse(text, out _));
}

public class SettingsStoreTests
{
    [Fact]
    public void Corrupt_file_is_backed_up_and_defaults_used()
    {
        var dir = Path.Combine(Path.GetTempPath(), "minitimer_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, "{ this is not json");
            var store = new SettingsStore(path);
            var s = store.Load(out var note);
            Assert.NotNull(note);
            Assert.Empty(s.Profiles);
            Assert.False(File.Exists(path));
            Assert.Single(Directory.GetFiles(dir, "settings.json.broken-*"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Save_and_load_roundtrip_keeps_running_state()
    {
        var dir = Path.Combine(Path.GetTempPath(), "minitimer_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Path.Combine(dir, "settings.json");
            var store = new SettingsStore(path);
            var s = new AppSettings();
            var p = new Profile { Name = "ネームドA" };
            p.Spec.Mode = TimerMode.SpawnWindow;
            TimerEngine.Start(p.Spec, p.State, new DateTime(2026, 11, 7, 3, 0, 0, DateTimeKind.Utc), TimeZoneInfo.Utc);
            s.Profiles.Add(p);
            store.Save(s);

            var loaded = store.Load(out var note);
            Assert.Null(note);
            var lp = Assert.Single(loaded.Profiles);
            Assert.Equal("ネームドA", lp.Name);
            Assert.Equal(TimerMode.SpawnWindow, lp.Spec.Mode);
            Assert.Equal(RunStatus.Running, lp.State.Status);
            Assert.Equal(p.State.AnchorUtc, lp.State.AnchorUtc);
            Assert.Equal(DateTimeKind.Utc, lp.State.AnchorUtc!.Value.Kind);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Partial_json_gets_defaults()
    {
        var dir = Path.Combine(Path.GetTempPath(), "minitimer_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, """{ "Profiles": [ { "Name": "x", "Spec": null, "Window": null } ] }""");
            var s = new SettingsStore(path).Load(out var note);
            Assert.Null(note);
            var p = Assert.Single(s.Profiles);
            Assert.NotNull(p.Spec);
            Assert.NotNull(p.Window);
            Assert.NotNull(p.State);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("""{ "Profiles": [] }""")]
    [InlineData("""{ "Language": 7, "Profiles": [] }""")]
    public void Missing_or_unknown_language_loads_as_English(string json)
    {
        var dir = Path.Combine(Path.GetTempPath(), "minitimer_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, json);
            var s = new SettingsStore(path).Load(out var note);
            Assert.Null(note);
            Assert.Equal(Language.En, s.Language);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Japanese_language_survives_save_and_load()
    {
        var dir = Path.Combine(Path.GetTempPath(), "minitimer_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Path.Combine(dir, "settings.json");
            var store = new SettingsStore(path);
            store.Save(new AppSettings { Language = Language.Ja });

            Assert.Contains("\"Language\": \"Ja\"", File.ReadAllText(path));
            Assert.Equal(Language.Ja, store.Load(out _).Language);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
