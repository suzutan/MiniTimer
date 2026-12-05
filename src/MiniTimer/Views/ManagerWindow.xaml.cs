using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using MiniTimer.Localization;
using MiniTimer.Models;
using MiniTimer.Services;
using MiniTimer.ViewModels;

namespace MiniTimer.Views;

public partial class ManagerWindow : Window
{
    readonly App app;

    public ManagerWindow(App app)
    {
        InitializeComponent();
        this.app = app;
        DataContext = app;

        var s = app.Settings;
        Width = Math.Max(MinWidth, s.ManagerWidth);
        Height = Math.Max(MinHeight, s.ManagerHeight);
        if (s.ManagerLeft is null || s.ManagerTop is null)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        else
        {
            var (l, t) = ScreenUtil.Clamp(s.ManagerLeft, s.ManagerTop, Width, Height);
            Left = l;
            Top = t;
        }

        LockHotkeyBox.Text = s.LockToggleHotkey;
        ManagerHotkeyBox.Text = s.ManagerHotkey;
        HotkeyCapture.Attach(LockHotkeyBox, app, v => { app.Settings.LockToggleHotkey = v; app.MarkDirty(); });
        HotkeyCapture.Attach(ManagerHotkeyBox, app, v => { app.Settings.ManagerHotkey = v; app.MarkDirty(); });
        Loaded += async (_, _) => ShowAutoStart(await AutoStart.GetAsync());

        app.HotkeysChanged += UpdateGlobalError;
        Closed += (_, _) => app.HotkeysChanged -= UpdateGlobalError;
        UpdateGlobalError();
    }

    void UpdateGlobalError()
    {
        GlobalErrorText.Text = app.GlobalHotkeyError;
        GlobalErrorText.Visibility = string.IsNullOrEmpty(app.GlobalHotkeyError) ? Visibility.Collapsed : Visibility.Visible;
    }

    static ProfileViewModel? Vm(object sender) => (sender as FrameworkElement)?.Tag as ProfileViewModel;

    void Header_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    // ---- 名前のインライン編集（ダブルクリック → Enterで確定 / Escで取消 / フォーカス外れで確定） ----
    void Name_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || sender is not TextBlock tb || tb.Parent is not Grid g) return;
        var box = g.Children.OfType<TextBox>().FirstOrDefault();
        if (box?.Tag is not ProfileViewModel vm) return;
        e.Handled = true;
        box.Text = vm.Name;
        box.Visibility = Visibility.Visible;
        tb.Visibility = Visibility.Hidden;
        box.Focus();
        box.SelectAll();
    }

    void NameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box) return;
        if (e.Key == Key.Enter) { EndRename(box, commit: true); e.Handled = true; }
        else if (e.Key == Key.Escape) { EndRename(box, commit: false); e.Handled = true; }
    }

    void NameBox_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox box) EndRename(box, commit: true);
    }

    void EndRename(TextBox box, bool commit)
    {
        if (box.Visibility != Visibility.Visible) return;
        box.Visibility = Visibility.Collapsed;
        if (box.Parent is Grid g)
            foreach (var t in g.Children.OfType<TextBlock>()) t.Visibility = Visibility.Visible;
        if (commit && box.Tag is ProfileViewModel vm) vm.Rename(box.Text);
    }

    void New_Click(object sender, RoutedEventArgs e) => app.CreateProfile();
    void Hide_Click(object sender, RoutedEventArgs e) => app.HideManager();
    void Play_Click(object sender, RoutedEventArgs e) => Vm(sender)?.TogglePause();
    void Restart_Click(object sender, RoutedEventArgs e) => Vm(sender)?.Restart();
    void Reset_Click(object sender, RoutedEventArgs e) => Vm(sender)?.Reset();
    void Edit_Click(object sender, RoutedEventArgs e) { if (Vm(sender) is { } vm) app.EditProfile(vm); }
    void Duplicate_Click(object sender, RoutedEventArgs e) { if (Vm(sender) is { } vm) app.DuplicateProfile(vm); }
    void Delete_Click(object sender, RoutedEventArgs e) { if (Vm(sender) is { } vm) app.DeleteProfile(vm); }
    void UnlockAll_Click(object sender, RoutedEventArgs e) => app.UnlockAll();
    void LockAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var vm in app.Profiles.Where(p => p.IsShown).ToList()) app.SetLocked(vm, true);
    }
    void BringOnScreen_Click(object sender, RoutedEventArgs e) => app.BringAllOnScreen();
    void Exit_Click(object sender, RoutedEventArgs e) => app.ExitApp();
    async void AutoStart_Click(object sender, RoutedEventArgs e)
    {
        AutoStartCheck.IsEnabled = false;
        ShowAutoStart(await AutoStart.SetAsync(AutoStartCheck.IsChecked == true));
        AutoStartCheck.IsEnabled = true;
    }
    void ShowAutoStart(AutoStartState state)
    {
        AutoStartCheck.IsChecked = state == AutoStartState.On;
        AutoStartBlockedText.Visibility = state == AutoStartState.Blocked ? Visibility.Visible : Visibility.Collapsed;
    }
    void Language_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = (Button)sender, Placement = PlacementMode.Top };
        foreach (var language in Enum.GetValues<Language>())
        {
            var item = new MenuItem { Header = Strings.For(language).LanguageName, IsChecked = language == app.Settings.Language };
            item.Click += (_, _) => app.SetLanguage(language);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}
