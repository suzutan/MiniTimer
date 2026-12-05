using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using MiniTimer.Core;
using MiniTimer.Localization;
using MiniTimer.Models;
using MiniTimer.Services;
using MiniTimer.ViewModels;
using MiniTimer.Views;

namespace MiniTimer;

public partial class App : Application
{
    const string MutexName = @"Local\MiniTimer.SingleInstance";
    const string ShowEventName = @"Local\MiniTimer.ShowManager";

    Mutex? mutex;
    EventWaitHandle? showEvent;
    RegisteredWaitHandle? showWait;

    public SettingsStore Store { get; private set; } = null!;
    public AppSettings Settings { get; private set; } = null!;
    public ObservableCollection<ProfileViewModel> Profiles { get; } = new();
    public AlertService Alerts { get; private set; } = null!;
    TrayService? tray;
    HotkeyService? hotkeys;
    DispatcherTimer? ticker, saveTimer;
    ManagerWindow? manager;
    bool dirty, exiting, editing;
    int hotkeySuspend;

    public string GlobalHotkeyError { get; private set; } = "";
    public event Action? HotkeysChanged;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        mutex = new Mutex(true, MutexName, out bool created);
        if (!created)
        {
            // 既に起動中: そちらの管理パネルを前面に出して終了
            try { using var ev = EventWaitHandle.OpenExisting(ShowEventName); ev.Set(); } catch { }
            mutex.Dispose();
            mutex = null;
            Shutdown();
            return;
        }
        showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        showWait = ThreadPool.RegisterWaitForSingleObject(showEvent,
            (_, _) => Dispatcher.BeginInvoke(new Action(ShowManager)), null, Timeout.Infinite, false);

        Store = new SettingsStore();
        Log.Dir = Store.Directory;
        DispatcherUnhandledException += (_, ex) =>
        {
            Log.Write("UI exception: " + ex.Exception);
            ex.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log.Write("fatal: " + ex.ExceptionObject);

        Settings = Store.Load(out var backupName);
        Loc.Instance.Set(Settings.Language);
        if (Settings.Profiles.Count == 0)
        {
            Settings.Profiles.Add(NewProfile(Loc.Instance.S.TimerName(1)));
            Settings.ManagerVisible = true;
        }

        Alerts = new AlertService();
        tray = new TrayService(this);
        Alerts.Tray = tray;
        hotkeys = new HotkeyService();

        var now = DateTime.UtcNow;
        foreach (var p in Settings.Profiles)
        {
            var vm = new ProfileViewModel(p, this);
            vm.Tick(now, silent: true); // 閉じていた間に過ぎた通知は鳴らさない
            Profiles.Add(vm);
        }
        foreach (var vm in Profiles.Where(v => v.Model.Window.Visible).ToList()) OpenWindow(vm);

        RegisterHotkeys();

        ticker = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(200) };
        ticker.Tick += (_, _) =>
        {
            var n = DateTime.UtcNow;
            foreach (var vm in Profiles.ToList()) vm.Tick(n);
        };
        ticker.Start();

        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        saveTimer.Tick += (_, _) => { if (dirty) SaveNow(); };
        saveTimer.Start();

        if (Settings.ManagerVisible || !Profiles.Any(v => v.Model.Window.Visible)) ShowManager();
        if (backupName != null) tray.ShowBalloon("MiniTimer", Loc.Instance.S.SettingsReset(backupName));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { showWait?.Unregister(null); } catch { }
        showEvent?.Dispose();
        if (mutex != null)
        {
            try { mutex.ReleaseMutex(); } catch { }
            mutex.Dispose();
        }
        base.OnExit(e);
    }

    static Profile NewProfile(string name) => new() { Name = name };

    // ---- 保存 ----
    public void MarkDirty() => dirty = true;

    public void SaveNow()
    {
        dirty = false;
        if (manager != null)
        {
            Settings.ManagerLeft = manager.Left;
            Settings.ManagerTop = manager.Top;
            Settings.ManagerWidth = manager.ActualWidth > 0 ? manager.ActualWidth : Settings.ManagerWidth;
            Settings.ManagerHeight = manager.ActualHeight > 0 ? manager.ActualHeight : Settings.ManagerHeight;
        }
        Store.Save(Settings);
    }

    // ---- ウィンドウ ----
    void OpenWindow(ProfileViewModel vm)
    {
        if (vm.Window == null)
        {
            var w = new TimerWindow(vm, this);
            vm.Window = w;
            w.Closed += (_, _) =>
            {
                vm.Window = null;
                if (!exiting && vm.Model.Window.Visible)
                {
                    vm.Model.Window.Visible = false;
                    vm.RaiseShown();
                    MarkDirty();
                }
            };
        }
        vm.Window.Show();
    }

    public void SetShown(ProfileViewModel vm, bool shown)
    {
        vm.Model.Window.Visible = shown;
        if (shown) OpenWindow(vm);
        else vm.Window?.Close();
        vm.RaiseShown();
        MarkDirty();
    }

    public void ShowManager()
    {
        if (exiting) return;
        if (manager == null)
        {
            manager = new ManagerWindow(this);
            manager.Closed += (_, _) => manager = null;
        }
        manager.Show();
        if (manager.WindowState == WindowState.Minimized) manager.WindowState = WindowState.Normal;
        manager.Activate();
        Settings.ManagerVisible = true;
        MarkDirty();
    }

    public void HideManager()
    {
        if (manager != null)
        {
            SaveNow();
            manager.Hide();
        }
        Settings.ManagerVisible = false;
        MarkDirty();
    }

    public void ToggleManager()
    {
        if (manager != null && manager.IsVisible) HideManager();
        else ShowManager();
    }

    public void SetLanguage(Language language)
    {
        if (Settings.Language == language) return;
        Settings.Language = language;
        Loc.Instance.Set(language);
        foreach (var vm in Profiles) vm.RefreshText();
        RegisterHotkeys();
        MarkDirty();
    }

    // ---- プロファイル操作 ----
    public void CreateProfile()
    {
        if (editing) return;
        var p = NewProfile(Loc.Instance.S.NextTimerName(Profiles.Select(v => v.Name)));
        var wa = SystemParameters.WorkArea;
        int i = Profiles.Count % 10;
        p.Window.Left = wa.Left + 80 + i * 24;
        p.Window.Top = wa.Top + 80 + i * 24;
        AddProfile(p, edit: true);
    }

    public void DuplicateProfile(ProfileViewModel src)
    {
        if (editing) return;
        var p = JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(src.Model, SettingsStore.Json), SettingsStore.Json)!;
        p.Id = Guid.NewGuid();
        p.Name = Loc.Instance.S.CopyOf(src.Model.Name);
        p.State = new TimerState();
        p.HotkeyStart = "";
        p.HotkeyReset = "";
        p.Window.Locked = false;
        p.Window.Visible = true;
        p.Window.Left = (src.Model.Window.Left ?? 100) + 24;
        p.Window.Top = (src.Model.Window.Top ?? 100) + 24;
        AddProfile(p, edit: false);
    }

    void AddProfile(Profile p, bool edit)
    {
        Settings.Profiles.Add(p);
        var vm = new ProfileViewModel(p, this);
        Profiles.Add(vm);
        if (p.Window.Visible) OpenWindow(vm);
        MarkDirty();
        if (edit) EditProfile(vm);
    }

    public void DeleteProfile(ProfileViewModel vm)
    {
        if (editing) return;
        var r = MessageBox.Show(Loc.Instance.S.DeleteConfirm(vm.Name), "MiniTimer", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (r != MessageBoxResult.OK) return;
        vm.Model.Window.Visible = false;
        vm.Window?.Close();
        Profiles.Remove(vm);
        Settings.Profiles.Remove(vm.Model);
        RegisterHotkeys();
        MarkDirty();
    }

    public void EditProfile(ProfileViewModel vm)
    {
        if (editing) return;
        editing = true;
        hotkeys?.UnregisterAll(); // キー入力欄で押したキーを横取りしないように
        try
        {
            var dlg = new ProfileEditorWindow(vm.Model);
            if (dlg.ShowDialog() == true)
            {
                vm.ApplyAppearance();
                vm.Window?.ApplySettings();
                vm.Tick(DateTime.UtcNow, silent: true);
                MarkDirty();
            }
        }
        finally
        {
            editing = false;
            RegisterHotkeys();
        }
    }

    // ---- ロック・配置 ----
    public void SetLocked(ProfileViewModel vm, bool locked)
    {
        vm.Model.Window.Locked = locked;
        vm.ApplyAppearance();
        vm.Window?.ApplyLock();
        MarkDirty();
    }

    public void ToggleLockAll()
    {
        var shown = Profiles.Where(p => p.IsShown).ToList();
        bool anyLocked = shown.Any(p => p.Model.Window.Locked);
        foreach (var vm in shown) SetLocked(vm, !anyLocked);
        tray?.ShowBalloon("MiniTimer", anyLocked ? Loc.Instance.S.UnlockedBalloon : Loc.Instance.S.LockedBalloon);
    }

    public void UnlockAll()
    {
        foreach (var vm in Profiles) if (vm.Model.Window.Locked) SetLocked(vm, false);
    }

    public void BringAllOnScreen()
    {
        var wa = SystemParameters.WorkArea;
        int i = 0;
        foreach (var vm in Profiles.Where(p => p.IsShown))
        {
            if (vm.Window == null) continue;
            vm.Window.Left = wa.Left + 40 + (i % 12) * 26;
            vm.Window.Top = wa.Top + 40 + (i % 12) * 26;
            i++;
        }
        if (manager != null && manager.IsVisible)
        {
            manager.Left = wa.Left + (wa.Width - manager.ActualWidth) / 2;
            manager.Top = wa.Top + (wa.Height - manager.ActualHeight) / 2;
        }
        MarkDirty();
    }

    // ---- ホットキー ----
    public void SuspendHotkeys()
    {
        hotkeySuspend++;
        hotkeys?.UnregisterAll();
    }

    public void ResumeHotkeys()
    {
        if (hotkeySuspend > 0) hotkeySuspend--;
        RegisterHotkeys();
    }

    public void RegisterHotkeys()
    {
        if (hotkeys == null || editing || hotkeySuspend > 0) return;
        hotkeys.UnregisterAll();
        var s = Loc.Instance.S;
        foreach (var vm in Profiles)
        {
            string err = "";
            var target = vm;
            if (!string.IsNullOrWhiteSpace(vm.Model.HotkeyStart) && !hotkeys.Register(vm.Model.HotkeyStart, () => target.StartOrRestart()))
                err += s.StartKeyInUse(vm.Model.HotkeyStart);
            if (!string.IsNullOrWhiteSpace(vm.Model.HotkeyReset) && !hotkeys.Register(vm.Model.HotkeyReset, () => target.Reset()))
                err += s.ResetKeyInUse(vm.Model.HotkeyReset);
            vm.HotkeyError = err;
        }
        string g = "";
        if (!string.IsNullOrWhiteSpace(Settings.LockToggleHotkey) && !hotkeys.Register(Settings.LockToggleHotkey, ToggleLockAll))
            g += s.LockKeyFailed(Settings.LockToggleHotkey);
        if (!string.IsNullOrWhiteSpace(Settings.ManagerHotkey) && !hotkeys.Register(Settings.ManagerHotkey, ToggleManager))
            g += s.PanelKeyFailed(Settings.ManagerHotkey);
        GlobalHotkeyError = g;
        HotkeysChanged?.Invoke();
    }

    // ---- 終了 ----
    public void ExitApp()
    {
        if (exiting) return;
        exiting = true;
        ticker?.Stop();
        saveTimer?.Stop();
        SaveNow();
        hotkeys?.Dispose();
        tray?.Dispose();
        foreach (var vm in Profiles) vm.Window?.Close();
        manager?.Close();
        Shutdown();
    }
}
