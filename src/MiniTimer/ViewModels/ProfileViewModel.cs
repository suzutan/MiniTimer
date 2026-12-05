using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using MiniTimer.Core;
using MiniTimer.Localization;
using MiniTimer.Models;
using MiniTimer.Views;

namespace MiniTimer.ViewModels;

public sealed class ProfileViewModel : INotifyPropertyChanged
{
    readonly App app;
    public Profile Model { get; }
    public TimerWindow? Window { get; set; }

    DateTime flashUntil = DateTime.MinValue;
    TimerSnapshot snap;

    static readonly Brush PreBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x4F)));
    static readonly Brush OpenBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x66, 0xDD, 0x77)));
    static readonly Brush OverBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x52, 0x52)));
    static readonly Brush PanelTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xF0)));
    static readonly Brush PanelIdleBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x95)));

    static Brush Freeze(Brush b) { b.Freeze(); return b; }

    public ProfileViewModel(Profile model, App app)
    {
        Model = model;
        this.app = app;
        ApplyAppearance();
    }

    // ---- 表示プロパティ ----
    public string Name => Model.Name;

    public string ModeText
    {
        get
        {
            var s = Model.Spec;
            var text = Loc.Instance.S;
            string t = s.Mode switch
            {
                TimerMode.CountDown => text.CountDownSummary(TimerEngine.Format(s.DurationSec)),
                TimerMode.SpawnWindow => text.SpawnSummary(TimerEngine.Format(s.MinSec), TimerEngine.Format(s.MaxSec)),
                TimerMode.UntilTime => text.UntilTimeSummary(TimeText.ToClock(s.TargetTimeSec)),
                _ => s.CountUpAlertSec > 0 ? text.CountUpAlertSummary(TimerEngine.Format(s.CountUpAlertSec)) : text.CountUp,
            };
            if (s.AutoRepeat) t += text.ModeRepeat;
            if (!string.IsNullOrEmpty(Model.HotkeyStart)) t += text.ModeStartKey(Model.HotkeyStart);
            if (!string.IsNullOrEmpty(Model.HotkeyReset)) t += text.ModeResetKey(Model.HotkeyReset);
            if (Model.Window.Locked) t += text.ModeLocked;
            return t;
        }
    }

    string displayText = "";
    public string DisplayText { get => displayText; private set => Set(ref displayText, value); }

    string subText = "";
    public string SubText { get => subText; private set => Set(ref subText, value); }

    Brush timeBrush = Brushes.White;
    /// <summary>タイマー窓の時刻色（ユーザー文字色＋状態色）。</summary>
    public Brush TimeBrush { get => timeBrush; private set => Set(ref timeBrush, value); }

    Brush stateBrush = Brushes.White;
    /// <summary>管理パネル用の時刻色（状態色のみ）。</summary>
    public Brush StateBrush { get => stateBrush; private set => Set(ref stateBrush, value); }

    Brush backgroundBrush = Brushes.Black;
    public Brush BackgroundBrush { get => backgroundBrush; private set => Set(ref backgroundBrush, value); }

    Brush foregroundBrush = Brushes.White;
    public Brush ForegroundBrush { get => foregroundBrush; private set => Set(ref foregroundBrush, value); }

    Brush frameBrush = Brushes.Transparent;
    public Brush FrameBrush { get => frameBrush; private set => Set(ref frameBrush, value); }

    double progress;
    public double Progress { get => progress; private set => Set(ref progress, value); }

    bool showProgress;
    public bool ShowProgress { get => showProgress; private set => Set(ref showProgress, value); }

    double flashOpacity;
    public double FlashOpacity { get => flashOpacity; private set => Set(ref flashOpacity, value); }

    public bool ShowName => Model.Window.ShowName;

    bool CanPause => TimerEngine.CanPauseOrAdjust(Model.Spec.Mode);
    bool Pausable => Model.State.Status == RunStatus.Running && CanPause;
    public string PlayGlyph => Pausable ? "⏸" : "▶";
    public string PlayTip => Pausable ? Loc.Instance.S.Pause : CanPause ? Loc.Instance.S.StartResume : Loc.Instance.S.Start;

    string hotkeyError = "";
    public string HotkeyError { get => hotkeyError; set => Set(ref hotkeyError, value); }

    public bool IsShown
    {
        get => Model.Window.Visible;
        set { if (value != Model.Window.Visible) app.SetShown(this, value); }
    }

    public void RaiseShown() => OnPropertyChanged(nameof(IsShown));

    // ---- 更新 ----
    public void Tick(DateTime nowUtc, bool silent = false)
    {
        var ev = TimerEngine.Evaluate(Model.Spec, Model.State, nowUtc, TimeZoneInfo.Local, silent, out snap);
        if (ev != TimerEvent.None)
        {
            if (Model.Alert.Flash) flashUntil = nowUtc.AddSeconds(ev == TimerEvent.PreAlert ? 4 : 10);
            app.Alerts.Fire(Model, ev, snap);
            app.MarkDirty();
        }
        Refresh(nowUtc);
    }

    void Refresh(DateTime nowUtc)
    {
        DisplayText = (snap.Overdue ? "+" : "") + TimerEngine.Format(snap.DisplaySec);

        var mode = Model.Spec.Mode;
        var text = Loc.Instance.S;
        string sub = snap.Phase switch
        {
            TimerPhase.Idle => text.PhaseIdle,
            TimerPhase.Counting => mode switch { TimerMode.CountDown or TimerMode.UntilTime => text.PhaseRemaining, TimerMode.SpawnWindow => text.PhaseUntilSpawn, _ => text.PhaseElapsed },
            TimerPhase.PreAlert => mode == TimerMode.SpawnWindow ? text.PhaseSpawnSoon : text.PhaseSoon,
            TimerPhase.WindowOpen => text.PhaseSpawning,
            TimerPhase.Overdue => mode switch { TimerMode.CountDown or TimerMode.UntilTime => text.PhaseOverdue, TimerMode.SpawnWindow => text.PhaseSpawnEnded, _ => text.PhaseReached },
            _ => "",
        };
        if (snap.Status == RunStatus.Paused) sub = text.Paused(sub);
        if (snap.Cycles > 0) sub += $" ×{snap.Cycles}";
        SubText = sub;

        Brush? phaseBrush = snap.Phase switch
        {
            TimerPhase.PreAlert => PreBrush,
            TimerPhase.WindowOpen => OpenBrush,
            TimerPhase.Overdue => OverBrush,
            _ => null,
        };
        TimeBrush = phaseBrush ?? ForegroundBrush;
        StateBrush = phaseBrush ?? (snap.Phase == TimerPhase.Idle ? PanelIdleBrush : PanelTextBrush);
        Progress = snap.Progress;
        ShowProgress = snap.Phase != TimerPhase.Idle && TimerEngine.PeriodSec(Model.Spec, Model.State) > 0;

        if (nowUtc < flashUntil)
            FlashOpacity = (nowUtc.Ticks / TimeSpan.TicksPerMillisecond / 350) % 2 == 0 ? 0.55 : 0.0;
        else
            FlashOpacity = 0;

        OnPropertyChanged(nameof(PlayGlyph));
        OnPropertyChanged(nameof(PlayTip));
    }

    public void ApplyAppearance()
    {
        var w = Model.Window;
        var bg = ParseColor(w.Background, Color.FromRgb(0x1E, 0x1E, 0x24));
        // α=0だとクリックが下に抜けてしまうので最低1にする
        bg.A = (byte)Math.Clamp((int)Math.Round(w.BackgroundOpacity * 255), 1, 255);
        BackgroundBrush = Freeze(new SolidColorBrush(bg));
        ForegroundBrush = Freeze(new SolidColorBrush(ParseColor(w.Foreground, Colors.White)));
        FrameBrush = w.Locked ? Brushes.Transparent : Freeze(new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF)));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(ModeText));
        OnPropertyChanged(nameof(ShowName));
        Refresh(DateTime.UtcNow);
    }

    public void RefreshText()
    {
        OnPropertyChanged(nameof(ModeText));
        Refresh(DateTime.UtcNow);
    }

    public void Rename(string name)
    {
        name = name.Trim();
        if (name.Length == 0 || name == Model.Name) return;
        Model.Name = name;
        OnPropertyChanged(nameof(Name));
        app.MarkDirty();
    }

    public static Color ParseColor(string? s, Color fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(s) && ColorConverter.ConvertFromString(s.Trim()) is Color c) return c;
        }
        catch { }
        return fallback;
    }

    // ---- 操作 ----
    void After()
    {
        flashUntil = DateTime.MinValue;
        Tick(DateTime.UtcNow);
        app.MarkDirty();
    }

    /// <summary>単クリック: 待機中なら開始、一時停止中なら再開。動作中は何もしない（誤リセット防止）。</summary>
    public void Click()
    {
        if (Model.State.Status == RunStatus.Running) { flashUntil = DateTime.MinValue; return; }
        TimerEngine.Start(Model.Spec, Model.State, DateTime.UtcNow, TimeZoneInfo.Local);
        After();
    }

    public void StartOrRestart()
    {
        var now = DateTime.UtcNow;
        if (Model.State.Status == RunStatus.Running) TimerEngine.Restart(Model.Spec, Model.State, now, TimeZoneInfo.Local);
        else TimerEngine.Start(Model.Spec, Model.State, now, TimeZoneInfo.Local);
        After();
    }

    public void Restart() { TimerEngine.Restart(Model.Spec, Model.State, DateTime.UtcNow, TimeZoneInfo.Local); After(); }
    public void TogglePause() { TimerEngine.TogglePause(Model.Spec, Model.State, DateTime.UtcNow, TimeZoneInfo.Local); After(); }
    public void Reset() { TimerEngine.Reset(Model.State); After(); }
    public void Adjust(double sec) { TimerEngine.Adjust(Model.Spec, Model.State, DateTime.UtcNow, sec); After(); }

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnPropertyChanged([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

    void Set<T>(ref T field, T value, [CallerMemberName] string? n = null)
    {
        if (Equals(field, value)) return;
        field = value;
        OnPropertyChanged(n);
    }
}
