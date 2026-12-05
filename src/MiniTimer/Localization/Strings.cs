using System;
using System.Collections.Generic;
using System.Linq;
using MiniTimer.Models;

namespace MiniTimer.Localization;

public abstract class Strings
{
    static readonly Strings En = new EnStrings();
    static readonly Strings Ja = new JaStrings();

    public static Strings For(Language language) => language switch
    {
        Language.En => En,
        Language.Ja => Ja,
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };

    public string NextTimerName(IEnumerable<string> taken)
    {
        var names = taken.ToHashSet();
        int n = 1;
        while (names.Contains(TimerName(n))) n++;
        return TimerName(n);
    }

    public abstract string LanguageName { get; }
    public abstract string Timer { get; }
    public abstract string TimerName(int n);
    public abstract string CopyOf(string name);
    public abstract string DeleteConfirm(string name);
    public abstract string SettingsReset(string backupName);

    public abstract string LockedBalloon { get; }
    public abstract string UnlockedBalloon { get; }
    public abstract string StartKeyInUse(string key);
    public abstract string ResetKeyInUse(string key);
    public abstract string LockKeyFailed(string key);
    public abstract string PanelKeyFailed(string key);

    public abstract string CountDownPreAlert(string left);
    public abstract string CountDownEnd { get; }
    public abstract string SpawnPreAlert(string left);
    public abstract string SpawnOpen { get; }
    public abstract string SpawnEnd { get; }
    public abstract string CountUpPreAlert(string elapsed);
    public abstract string CountUpEnd(string elapsed);
    public abstract string UntilTimePreAlert(string time, string left);
    public abstract string UntilTimeEnd(string time);
    public abstract string AutoRepeatSuffix { get; }

    public abstract string ShowPanel { get; }
    public abstract string NewTimer { get; }
    public abstract string TrayTimerItem(string name, string time);
    public abstract string TrayUnlockAll { get; }
    public abstract string TrayLockAll { get; }
    public abstract string BringAllOnScreen { get; }
    public abstract string Exit { get; }

    public abstract string CountDownSummary(string duration);
    public abstract string SpawnSummary(string min, string max);
    public abstract string CountUpAlertSummary(string alertAt);
    public abstract string UntilTimeSummary(string time);
    public abstract string ModeRepeat { get; }
    public abstract string ModeStartKey(string key);
    public abstract string ModeResetKey(string key);
    public abstract string ModeLocked { get; }

    public abstract string PhaseIdle { get; }
    public abstract string PhaseRemaining { get; }
    public abstract string PhaseUntilSpawn { get; }
    public abstract string PhaseElapsed { get; }
    public abstract string PhaseSoon { get; }
    public abstract string PhaseSpawnSoon { get; }
    public abstract string PhaseSpawning { get; }
    public abstract string PhaseOverdue { get; }
    public abstract string PhaseSpawnEnded { get; }
    public abstract string PhaseReached { get; }
    public abstract string Paused(string phase);

    public abstract string Pause { get; }
    public abstract string StartResume { get; }
    public abstract string Start { get; }
    public abstract string Restart { get; }
    public abstract string RestartNow { get; }
    public abstract string RestartTip { get; }
    public abstract string Reset { get; }
    public abstract string Settings { get; }
    public abstract string SettingsMenu { get; }
    public abstract string Duplicate { get; }
    public abstract string Delete { get; }
    public abstract string DeleteMenu { get; }
    public abstract string HideTip { get; }
    public abstract string HideMenu { get; }
    public abstract string OpenPanel { get; }
    public abstract string AddMinute { get; }
    public abstract string AddTenSeconds { get; }
    public abstract string SubtractTenSeconds { get; }
    public abstract string SubtractMinute { get; }

    public abstract string NewTimerButton { get; }
    public abstract string HidePanelTip { get; }
    public abstract string LockKey { get; }
    public abstract string PanelKey { get; }
    public abstract string HotkeyBoxTip { get; }
    public abstract string AutoStart { get; }
    public abstract string AutoStartBlocked { get; }
    public abstract string UnlockAll { get; }
    public abstract string LockAll { get; }
    public abstract string ShowWindowTip { get; }
    public abstract string RenameTip { get; }

    public abstract string TimerSettings { get; }
    public abstract string Cancel { get; }
    public abstract string Save { get; }
    public abstract string Name { get; }
    public abstract string Behavior { get; }
    public abstract string CountDown { get; }
    public abstract string SpawnWindowMode { get; }
    public abstract string CountUp { get; }
    public abstract string UntilTimeMode { get; }
    public abstract string TimeInputHint { get; }
    public abstract string Duration { get; }
    public abstract string SpawnWindow { get; }
    public abstract string SpawnMin { get; }
    public abstract string SpawnMax { get; }
    public abstract string MinTip { get; }
    public abstract string MaxTip { get; }
    public abstract string RangeSeparator { get; }
    public abstract string CountUpAlert { get; }
    public abstract string CountUpAlertTip { get; }
    public abstract string CountUpAlertHint { get; }
    public abstract string TargetTime { get; }
    public abstract string TargetTimeHint { get; }
    public abstract string PreAlert { get; }
    public abstract string PreAlertHintCountDown { get; }
    public abstract string PreAlertHintSpawn { get; }
    public abstract string PreAlertHintCountUp { get; }
    public abstract string PreAlertHintUntilTime { get; }
    public abstract string AutoRepeat { get; }
    public abstract string Alerts { get; }
    public abstract string Flash { get; }
    public abstract string Sound { get; }
    public abstract string WindowsNotification { get; }
    public abstract string EndSound { get; }
    public abstract string PreAlertSound { get; }
    public abstract string SoundPathTip { get; }
    public abstract string Browse { get; }
    public abstract string AudioFiles { get; }
    public abstract string AllFiles { get; }
    public abstract string Volume { get; }
    public abstract string Hotkeys { get; }
    public abstract string StartRestart { get; }
    public abstract string HotkeyHint { get; }
    public abstract string Display { get; }
    public abstract string AlwaysOnTop { get; }
    public abstract string ShowName { get; }
    public abstract string LockClickThrough { get; }
    public abstract string BackgroundColor { get; }
    public abstract string TextColor { get; }
    public abstract string BackgroundOpacity { get; }
    public abstract string WindowOpacity { get; }
    public abstract string ControlsHint { get; }
    public abstract string InvalidFormat(string field);
    public abstract string NameRequired { get; }
    public abstract string DurationTooShort { get; }
    public abstract string SpawnRangeInvalid { get; }
}
