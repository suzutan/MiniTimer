using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using MiniTimer.Localization;
using MiniTimer.Services;
using MiniTimer.ViewModels;

namespace MiniTimer.Views;

public partial class TimerWindow : Window
{
    readonly ProfileViewModel vm;
    readonly App app;
    IntPtr hwnd;
    bool pressed, dragging, initialized;
    Point pressPoint;
    DateTime lastClickUp = DateTime.MinValue;

    public TimerWindow(ProfileViewModel vm, App app)
    {
        InitializeComponent();
        this.vm = vm;
        this.app = app;
        DataContext = vm;

        var w = vm.Model.Window;
        Width = w.Width;
        Height = w.Height;
        var (l, t) = ScreenUtil.Clamp(w.Left, w.Top, w.Width, w.Height);
        Left = l;
        Top = t;
        ApplySettings();

        SourceInitialized += (_, _) =>
        {
            hwnd = new WindowInteropHelper(this).Handle;
            // Alt+Tabに出さない・クリックしてもゲームからフォーカスを奪わない
            Native.ChangeExStyle(hwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE, Native.WS_EX_APPWINDOW);
            ApplyLock();
        };
        Loaded += (_, _) => initialized = true;
        LocationChanged += (_, _) => SaveBounds();
        SizeChanged += (_, _) => SaveBounds();
        MouseEnter += (_, _) => SetHover(true);
        MouseLeave += (_, _) => SetHover(false);
        MouseLeftButtonDown += OnDown;
        MouseMove += OnMove;
        MouseLeftButtonUp += OnUp;
        LostMouseCapture += (_, _) => { pressed = false; dragging = false; };
        ContextMenu = new ContextMenu();
        ContextMenuOpening += (_, _) => BuildMenu();
    }

    public void ApplySettings()
    {
        var w = vm.Model.Window;
        Topmost = w.Topmost;
        Opacity = Math.Clamp(w.Opacity, 0.1, 1.0);
        ApplyLock();
    }

    public void ApplyLock()
    {
        if (hwnd == IntPtr.Zero) return;
        Native.SetClickThrough(hwnd, vm.Model.Window.Locked);
        if (vm.Model.Window.Locked) SetHover(false);
    }

    void SetHover(bool on)
    {
        HoverButtons.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        SubLabel.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
    }

    void SaveBounds()
    {
        if (!initialized) return;
        var w = vm.Model.Window;
        w.Left = Left;
        w.Top = Top;
        if (ActualWidth > 0) w.Width = ActualWidth;
        if (ActualHeight > 0) w.Height = ActualHeight;
        app.MarkDirty();
    }

    // ---- マウス: ドラッグで移動 / クリックで開始 / ダブルクリックで再スタート ----
    void OnDown(object sender, MouseButtonEventArgs e)
    {
        pressed = true;
        dragging = false;
        pressPoint = e.GetPosition(this);
        CaptureMouse();
        e.Handled = true;
    }

    void OnMove(object sender, MouseEventArgs e)
    {
        if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition(this);
        double dx = p.X - pressPoint.X, dy = p.Y - pressPoint.Y;
        if (!dragging && (Math.Abs(dx) > 3 || Math.Abs(dy) > 3)) dragging = true;
        if (dragging)
        {
            Left += dx;
            Top += dy;
        }
    }

    void OnUp(object sender, MouseButtonEventArgs e)
    {
        if (!pressed) return;
        bool wasDrag = dragging;
        pressed = false;
        dragging = false;
        ReleaseMouseCapture();
        e.Handled = true;
        if (wasDrag) { SaveBounds(); return; }

        var now = DateTime.UtcNow;
        if ((now - lastClickUp).TotalMilliseconds <= Native.GetDoubleClickTime())
        {
            lastClickUp = DateTime.MinValue;
            vm.Restart();
        }
        else
        {
            lastClickUp = now;
            vm.Click();
        }
    }

    void Play_Click(object sender, RoutedEventArgs e) => vm.TogglePause();
    void Restart_Click(object sender, RoutedEventArgs e) => vm.Restart();
    void Reset_Click(object sender, RoutedEventArgs e) => vm.Reset();
    void Settings_Click(object sender, RoutedEventArgs e) => app.EditProfile(vm);
    void Hide_Click(object sender, RoutedEventArgs e) => app.SetShown(vm, false);

    void BuildMenu()
    {
        var m = ContextMenu!;
        m.Items.Clear();
        MenuItem Item(string header, Action a, bool? check = null)
        {
            var mi = new MenuItem { Header = header };
            if (check != null) { mi.IsCheckable = true; mi.IsChecked = check.Value; }
            mi.Click += (_, _) => a();
            m.Items.Add(mi);
            return mi;
        }
        var s = Loc.Instance.S;
        Item(vm.PlayTip, vm.TogglePause);
        Item(s.RestartNow, vm.Restart);
        Item(s.Reset, vm.Reset);
        if (Core.TimerEngine.CanPauseOrAdjust(vm.Model.Spec.Mode))
        {
            m.Items.Add(new Separator());
            Item(s.AddMinute, () => vm.Adjust(60));
            Item(s.AddTenSeconds, () => vm.Adjust(10));
            Item(s.SubtractTenSeconds, () => vm.Adjust(-10));
            Item(s.SubtractMinute, () => vm.Adjust(-60));
        }
        m.Items.Add(new Separator());
        Item(s.SettingsMenu, () => app.EditProfile(vm));
        Item(s.Duplicate, () => app.DuplicateProfile(vm));
        Item(s.AlwaysOnTop, () =>
        {
            vm.Model.Window.Topmost = !vm.Model.Window.Topmost;
            ApplySettings();
            app.MarkDirty();
        }, vm.Model.Window.Topmost);
        Item(s.LockClickThrough, () => app.SetLocked(vm, true));
        Item(s.HideMenu, () => app.SetShown(vm, false));
        m.Items.Add(new Separator());
        Item(s.OpenPanel, app.ShowManager);
        Item(s.DeleteMenu, () => app.DeleteProfile(vm));
    }
}
