using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using MiniTimer.Localization;
using WinForms = System.Windows.Forms;

namespace MiniTimer.Services;

/// <summary>タスクトレイ。ロック中の窓を解除するための確実な入口でもある。</summary>
public sealed class TrayService : IDisposable
{
    readonly App app;
    readonly WinForms.NotifyIcon icon;
    readonly WinForms.ContextMenuStrip menu;

    public TrayService(App app)
    {
        this.app = app;
        menu = new WinForms.ContextMenuStrip();
        menu.Opening += (_, _) => BuildMenu();
        icon = new WinForms.NotifyIcon
        {
            Icon = CreateIcon(),
            Text = "MiniTimer",
            Visible = true,
            ContextMenuStrip = menu,
        };
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) app.ToggleManager();
        };
        BuildMenu();
    }

    void BuildMenu()
    {
        var s = Loc.Instance.S;
        menu.Items.Clear();
        menu.Items.Add(s.ShowPanel, null, (_, _) => app.ShowManager());
        menu.Items.Add(s.NewTimer, null, (_, _) => app.CreateProfile());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        foreach (var vm in app.Profiles.ToList())
        {
            var item = new WinForms.ToolStripMenuItem(s.TrayTimerItem(vm.Name, vm.DisplayText))
            {
                Checked = vm.IsShown,
                CheckOnClick = false,
            };
            item.Click += (_, _) => app.SetShown(vm, !vm.IsShown);
            menu.Items.Add(item);
        }
        if (app.Profiles.Count > 0) menu.Items.Add(new WinForms.ToolStripSeparator());
        bool anyLocked = app.Profiles.Any(p => p.IsShown && p.Model.Window.Locked);
        menu.Items.Add(anyLocked ? s.TrayUnlockAll : s.TrayLockAll, null, (_, _) => app.ToggleLockAll());
        menu.Items.Add(s.BringAllOnScreen, null, (_, _) => app.BringAllOnScreen());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(s.Exit, null, (_, _) => app.ExitApp());
    }

    public void ShowBalloon(string title, string text)
    {
        try
        {
            icon.BalloonTipTitle = Trim(title, 60);
            icon.BalloonTipText = Trim(text, 200);
            icon.BalloonTipIcon = WinForms.ToolTipIcon.Info;
            icon.ShowBalloonTip(5000);
        }
        catch (Exception ex) { Log.Write("balloon: " + ex.Message); }
    }

    static string Trim(string s, int max) => string.IsNullOrEmpty(s) ? " " : s.Length <= max ? s : s[..max];

    static Icon CreateIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var bg = new SolidBrush(Color.FromArgb(255, 79, 195, 247));
            g.FillEllipse(bg, 1, 1, 30, 30);
            using var pen = new Pen(Color.White, 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, 16, 16, 16, 6);
            g.DrawLine(pen, 16, 16, 23, 20);
        }
        var h = bmp.GetHicon();
        var ic = (Icon)Icon.FromHandle(h).Clone();
        Native.DestroyIcon(h);
        return ic;
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
    }
}
