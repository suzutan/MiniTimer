using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using MiniTimer.Core;
using MiniTimer.Localization;
using MiniTimer.Models;
using MiniTimer.Services;
using MiniTimer.ViewModels;

namespace MiniTimer.Views;

public partial class ProfileEditorWindow : Window
{
    readonly Profile profile;
    readonly AlertService testAlerts = new();

    static readonly string[] BgColors = { "#1E1E24", "#000000", "#0D2A3F", "#2B0D0D", "#14301A", "#3A2A00", "#FFFFFF" };
    static readonly string[] FgColors = { "#FFFFFF", "#4FC3F7", "#FFD54F", "#66DD77", "#FF8A80", "#000000" };

    public ProfileEditorWindow(Profile profile)
    {
        InitializeComponent();
        this.profile = profile;
        var s = profile.Spec;
        var a = profile.Alert;
        var w = profile.Window;

        NameBox.Text = profile.Name;
        ModeCountDown.IsChecked = s.Mode == TimerMode.CountDown;
        ModeSpawn.IsChecked = s.Mode == TimerMode.SpawnWindow;
        ModeCountUp.IsChecked = s.Mode == TimerMode.CountUp;
        ModeUntilTime.IsChecked = s.Mode == TimerMode.UntilTime;
        DurationBox.Text = TimeText.ToInput(s.DurationSec);
        MinBox.Text = TimeText.ToInput(s.MinSec);
        MaxBox.Text = TimeText.ToInput(s.MaxSec);
        CountUpAlertBox.Text = s.CountUpAlertSec > 0 ? TimeText.ToInput(s.CountUpAlertSec) : "";
        TargetTimeBox.Text = TimeText.ToClock(s.TargetTimeSec);
        PreAlertBox.Text = s.PreAlertSec > 0 ? TimeText.ToInput(s.PreAlertSec) : "";
        RepeatCheck.IsChecked = s.AutoRepeat;

        FlashCheck.IsChecked = a.Flash;
        SoundCheck.IsChecked = a.Sound;
        ToastCheck.IsChecked = a.Toast;
        SoundPathBox.Text = a.SoundPath;
        PreSoundPathBox.Text = a.PreSoundPath;
        VolumeSlider.Value = a.Volume;

        HotkeyStartBox.Text = profile.HotkeyStart;
        HotkeyResetBox.Text = profile.HotkeyReset;
        HotkeyCapture.Attach(HotkeyStartBox, null);
        HotkeyCapture.Attach(HotkeyResetBox, null);

        TopmostCheck.IsChecked = w.Topmost;
        ShowNameCheck.IsChecked = w.ShowName;
        LockCheck.IsChecked = w.Locked;
        BgColorBox.Text = w.Background;
        FgColorBox.Text = w.Foreground;
        BgOpacitySlider.Value = w.BackgroundOpacity;
        OpacitySlider.Value = w.Opacity;

        AddPresets(BgPresets, BgColors, BgColorBox);
        AddPresets(FgPresets, FgColors, FgColorBox);
        UpdateModeRows();
        Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && !(Keyboard.FocusedElement is TextBox tb && tb.IsReadOnly)) { DialogResult = false; } };
    }

    static void AddPresets(Panel panel, string[] colors, TextBox target)
    {
        foreach (var c in colors)
        {
            var b = new Border
            {
                Width = 16,
                Height = 16,
                Margin = new Thickness(2, 0, 2, 0),
                CornerRadius = new CornerRadius(3),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x60, 0x60, 0x6A)),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(ProfileViewModel.ParseColor(c, Colors.Gray)),
                Cursor = Cursors.Hand,
                ToolTip = c,
            };
            b.MouseLeftButtonUp += (_, _) => target.Text = c;
            panel.Children.Add(b);
        }
    }

    void Header_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    TimerMode SelectedMode =>
        ModeSpawn.IsChecked == true ? TimerMode.SpawnWindow :
        ModeCountUp.IsChecked == true ? TimerMode.CountUp :
        ModeUntilTime.IsChecked == true ? TimerMode.UntilTime : TimerMode.CountDown;

    void Mode_Changed(object sender, RoutedEventArgs e) => UpdateModeRows();

    void UpdateModeRows()
    {
        if (DurationRow == null) return;
        var m = SelectedMode;
        DurationRow.Visibility = m == TimerMode.CountDown ? Visibility.Visible : Visibility.Collapsed;
        SpawnRow.Visibility = m == TimerMode.SpawnWindow ? Visibility.Visible : Visibility.Collapsed;
        CountUpRow.Visibility = m == TimerMode.CountUp ? Visibility.Visible : Visibility.Collapsed;
        UntilTimeRow.Visibility = m == TimerMode.UntilTime ? Visibility.Visible : Visibility.Collapsed;
        var text = Loc.Instance.S;
        PreAlertHint.Text = m switch
        {
            TimerMode.SpawnWindow => text.PreAlertHintSpawn,
            TimerMode.CountUp => text.PreAlertHintCountUp,
            TimerMode.UntilTime => text.PreAlertHintUntilTime,
            _ => text.PreAlertHintCountDown,
        };
    }

    void Color_Changed(object sender, TextChangedEventArgs e)
    {
        if (BgSwatch == null || FgSwatch == null) return;
        BgSwatch.Background = new SolidColorBrush(ProfileViewModel.ParseColor(BgColorBox.Text, Colors.Transparent));
        FgSwatch.Background = new SolidColorBrush(ProfileViewModel.ParseColor(FgColorBox.Text, Colors.Transparent));
    }

    static string? PickSound()
    {
        var text = Loc.Instance.S;
        var dlg = new OpenFileDialog { Filter = $"{text.AudioFiles} (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma|{text.AllFiles} (*.*)|*.*" };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    void BrowseSound_Click(object sender, RoutedEventArgs e) { if (PickSound() is { } f) SoundPathBox.Text = f; }
    void BrowsePreSound_Click(object sender, RoutedEventArgs e) { if (PickSound() is { } f) PreSoundPathBox.Text = f; }
    void TestSound_Click(object sender, RoutedEventArgs e) => testAlerts.PlaySound(SoundPathBox.Text.Trim(), VolumeSlider.Value, TimerEvent.End);
    void TestPreSound_Click(object sender, RoutedEventArgs e) => testAlerts.PlaySound(PreSoundPathBox.Text.Trim(), VolumeSlider.Value, TimerEvent.PreAlert);

    void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    bool ParseTime(TextBox box, string label, bool allowEmpty, out int sec)
    {
        sec = 0;
        if (allowEmpty && string.IsNullOrWhiteSpace(box.Text)) return true;
        return TimeText.TryParse(box.Text, out sec) || Invalid(box, label);
    }

    bool Invalid(TextBox box, string label)
    {
        ErrorText.Text = Loc.Instance.S.InvalidFormat(label);
        box.Focus();
        return false;
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        var text = Loc.Instance.S;
        var name = NameBox.Text.Trim();
        if (name.Length == 0) { ErrorText.Text = text.NameRequired; NameBox.Focus(); return; }

        var mode = SelectedMode;
        var s = profile.Spec;
        int dur = s.DurationSec, min = s.MinSec, max = s.MaxSec, cu = s.CountUpAlertSec, target = s.TargetTimeSec;
        if (mode == TimerMode.CountDown)
        {
            if (!ParseTime(DurationBox, text.Duration, false, out dur)) return;
            if (dur <= 0) { ErrorText.Text = text.DurationTooShort; return; }
        }
        else if (mode == TimerMode.SpawnWindow)
        {
            if (!ParseTime(MinBox, text.SpawnMin, false, out min)) return;
            if (!ParseTime(MaxBox, text.SpawnMax, false, out max)) return;
            if (max <= 0 || max < min) { ErrorText.Text = text.SpawnRangeInvalid; return; }
        }
        else if (mode == TimerMode.UntilTime)
        {
            if (!TimeText.TryParseClock(TargetTimeBox.Text, out target)) { Invalid(TargetTimeBox, text.TargetTime); return; }
        }
        else
        {
            if (!ParseTime(CountUpAlertBox, text.CountUpAlert, true, out cu)) return;
        }
        if (!ParseTime(PreAlertBox, text.PreAlert, true, out var pre)) return;

        bool modeChanged = s.Mode != mode;
        bool targetChanged = s.TargetTimeSec != target;
        s.Mode = mode;
        s.DurationSec = dur;
        s.MinSec = min;
        s.MaxSec = max;
        s.CountUpAlertSec = cu;
        s.TargetTimeSec = target;
        s.PreAlertSec = pre;
        s.AutoRepeat = RepeatCheck.IsChecked == true;
        var now = DateTime.UtcNow;
        if (modeChanged) TimerEngine.Reset(profile.State);
        else
        {
            if (targetChanged) TimerEngine.Retarget(s, profile.State, now, TimeZoneInfo.Local);
            TimerEngine.Resync(s, profile.State, now, TimeZoneInfo.Local);
        }

        profile.Name = name;
        var a = profile.Alert;
        a.Flash = FlashCheck.IsChecked == true;
        a.Sound = SoundCheck.IsChecked == true;
        a.Toast = ToastCheck.IsChecked == true;
        a.SoundPath = SoundPathBox.Text.Trim();
        a.PreSoundPath = PreSoundPathBox.Text.Trim();
        a.Volume = VolumeSlider.Value;

        profile.HotkeyStart = HotkeyStartBox.Text.Trim();
        profile.HotkeyReset = HotkeyResetBox.Text.Trim();

        var w = profile.Window;
        w.Topmost = TopmostCheck.IsChecked == true;
        w.ShowName = ShowNameCheck.IsChecked == true;
        w.Locked = LockCheck.IsChecked == true;
        w.Background = NormalizeColor(BgColorBox.Text, "#1E1E24");
        w.Foreground = NormalizeColor(FgColorBox.Text, "#FFFFFF");
        w.BackgroundOpacity = BgOpacitySlider.Value;
        w.Opacity = OpacitySlider.Value;

        DialogResult = true;
    }

    static string NormalizeColor(string text, string fallback)
    {
        var c = ProfileViewModel.ParseColor(text, ProfileViewModel.ParseColor(fallback, Colors.White));
        return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }
}
