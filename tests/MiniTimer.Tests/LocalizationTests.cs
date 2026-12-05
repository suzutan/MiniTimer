using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using MiniTimer.Core;
using MiniTimer.Localization;
using MiniTimer.Models;
using MiniTimer.Services;
using MiniTimer.Views;
using Xunit;

namespace MiniTimer.Tests;

public class LocalizationTests
{
    [Theory]
    [InlineData(Language.En, "Time's up (auto repeat)")]
    [InlineData(Language.Ja, "時間になりました（自動リピート）")]
    public void Countdown_end_alert_follows_language(Language language, string expected)
    {
        var p = new Profile { Spec = { Mode = TimerMode.CountDown, AutoRepeat = true } };
        Assert.Equal(expected, AlertService.Message(Strings.For(language), p, TimerEvent.End));
    }

    [Theory]
    [InlineData(Language.En, "Almost time (01:00 left)")]
    [InlineData(Language.Ja, "まもなく時間です（残り 01:00）")]
    public void Countdown_pre_alert_includes_remaining_time(Language language, string expected)
    {
        var p = new Profile { Spec = { Mode = TimerMode.CountDown, PreAlertSec = 60 } };
        Assert.Equal(expected, AlertService.Message(Strings.For(language), p, TimerEvent.PreAlert));
    }

    [Theory]
    [InlineData(Language.En, TimerEvent.PreAlert, false, "05:00 left until 22:30")]
    [InlineData(Language.Ja, TimerEvent.PreAlert, false, "まもなく 22:30 です（あと 05:00）")]
    [InlineData(Language.En, TimerEvent.End, false, "It's 22:30")]
    [InlineData(Language.Ja, TimerEvent.End, false, "22:30 になりました")]
    [InlineData(Language.En, TimerEvent.End, true, "It's 22:30 (auto repeat)")]
    [InlineData(Language.Ja, TimerEvent.End, true, "22:30 になりました（自動リピート）")]
    public void Until_time_alerts_name_the_target_time(Language language, TimerEvent ev, bool repeat, string expected)
    {
        var p = new Profile { Spec = { Mode = TimerMode.UntilTime, TargetTimeSec = 22 * 3600 + 30 * 60, PreAlertSec = 300, AutoRepeat = repeat } };
        Assert.Equal(expected, AlertService.Message(Strings.For(language), p, ev));
    }

    [Theory]
    [InlineData(Language.En, "Timer 2")]
    [InlineData(Language.Ja, "タイマー2")]
    public void New_timer_name_skips_taken_names_in_the_same_language(Language language, string expected)
    {
        var taken = new[] { "Timer 1", "タイマー1", "Timer 3", "タイマー3" };
        Assert.Equal(expected, Strings.For(language).NextTimerName(taken));
    }

    [Theory]
    [InlineData("En", "Timer")]
    [InlineData("Ja", "タイマー")]
    public void Blank_saved_name_is_replaced_in_the_saved_language(string language, string expected)
    {
        var dir = Path.Combine(Path.GetTempPath(), "minitimer_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, $$"""{ "Language": "{{language}}", "Profiles": [ { "Name": " " } ] }""");
            var s = new SettingsStore(path).Load(out _);
            Assert.Equal(expected, Assert.Single(s.Profiles).Name);
        }
        finally { Directory.Delete(dir, true); }
    }
}

public class LiveLanguageSwitchTests
{
    [Fact]
    public void Open_window_text_follows_language_change()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                new App().InitializeComponent();
                Loc.Instance.Set(Language.En);
                var editor = new ProfileEditorWindow(new Profile());
                Assert.Equal("Timer settings", editor.Title);
                Loc.Instance.Set(Language.Ja);
                Assert.Equal("タイマー設定", editor.Title);
            }
            catch (Exception e) { error = e; }
            finally { Loc.Instance.Set(Language.En); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) ExceptionDispatchInfo.Capture(error).Throw();
    }
}
