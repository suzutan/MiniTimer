using System;
using System.Collections.Generic;
using MiniTimer.Core;

namespace MiniTimer.Models;

public sealed class AlertSettings
{
    public bool Flash { get; set; } = true;
    public bool Sound { get; set; } = true;
    public bool Toast { get; set; } = true;
    /// <summary>終了・湧き開始時の音（空ならシステム音）。</summary>
    public string SoundPath { get; set; } = "";
    /// <summary>事前通知の音（空ならシステム音）。</summary>
    public string PreSoundPath { get; set; } = "";
    public double Volume { get; set; } = 0.8;
}

public sealed class WindowSettings
{
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Width { get; set; } = 190;
    public double Height { get; set; } = 70;
    public string Background { get; set; } = "#1E1E24";
    public double BackgroundOpacity { get; set; } = 0.8;
    public string Foreground { get; set; } = "#FFFFFF";
    public double Opacity { get; set; } = 1.0;
    public bool Topmost { get; set; } = true;
    public bool Visible { get; set; } = true;
    public bool Locked { get; set; }
    public bool ShowName { get; set; } = true;
}

public sealed class Profile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public TimerSpec Spec { get; set; } = new();
    public TimerState State { get; set; } = new();
    public AlertSettings Alert { get; set; } = new();
    public WindowSettings Window { get; set; } = new();
    public string HotkeyStart { get; set; } = "";
    public string HotkeyReset { get; set; } = "";
}

public enum Language { En, Ja }

public sealed class AppSettings
{
    public int Version { get; set; } = 1;
    public Language Language { get; set; } = Language.En;
    public List<Profile> Profiles { get; set; } = new();
    public string LockToggleHotkey { get; set; } = "Ctrl+Alt+L";
    public string ManagerHotkey { get; set; } = "";
    public bool ManagerVisible { get; set; } = true;
    public double? ManagerLeft { get; set; }
    public double? ManagerTop { get; set; }
    public double ManagerWidth { get; set; } = 620;
    public double ManagerHeight { get; set; } = 400;
}
