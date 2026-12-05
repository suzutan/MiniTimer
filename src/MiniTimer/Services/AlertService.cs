using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Windows.Media;
using MiniTimer.Core;
using MiniTimer.Localization;
using MiniTimer.Models;

namespace MiniTimer.Services;

public sealed class AlertService
{
    public TrayService? Tray { get; set; }
    readonly List<MediaPlayer> playing = new();

    public void Fire(Profile p, TimerEvent ev, TimerSnapshot snap)
    {
        if (ev == TimerEvent.None) return;
        if (p.Alert.Sound)
            PlaySound(ev == TimerEvent.PreAlert ? p.Alert.PreSoundPath : p.Alert.SoundPath, p.Alert.Volume, ev);
        if (p.Alert.Toast)
            Tray?.ShowBalloon(p.Name, Message(Loc.Instance.S, p, ev));
    }

    public static string Message(Strings text, Profile p, TimerEvent ev)
    {
        var s = p.Spec;
        string pre = TimerEngine.Format(s.PreAlertSec);
        string msg = (s.Mode, ev) switch
        {
            (TimerMode.CountDown, TimerEvent.PreAlert) => text.CountDownPreAlert(pre),
            (TimerMode.CountDown, _) => text.CountDownEnd,
            (TimerMode.SpawnWindow, TimerEvent.PreAlert) => text.SpawnPreAlert(pre),
            (TimerMode.SpawnWindow, TimerEvent.WindowOpen) => text.SpawnOpen,
            (TimerMode.SpawnWindow, _) => text.SpawnEnd,
            (TimerMode.UntilTime, TimerEvent.PreAlert) => text.UntilTimePreAlert(TimeText.ToClock(s.TargetTimeSec), pre),
            (TimerMode.UntilTime, _) => text.UntilTimeEnd(TimeText.ToClock(s.TargetTimeSec)),
            (TimerMode.CountUp, TimerEvent.PreAlert) => text.CountUpPreAlert(TimerEngine.Format(s.CountUpAlertSec)),
            _ => text.CountUpEnd(TimerEngine.Format(s.CountUpAlertSec)),
        };
        if (ev == TimerEvent.End && s.AutoRepeat) msg += text.AutoRepeatSuffix;
        return msg;
    }

    public void PlaySound(string path, double volume, TimerEvent ev)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                var mp = new MediaPlayer { Volume = Math.Clamp(volume, 0, 1) };
                mp.MediaEnded += (_, _) => { mp.Close(); playing.Remove(mp); };
                mp.MediaFailed += (_, _) => { playing.Remove(mp); SystemFallback(ev); };
                mp.Open(new Uri(Path.GetFullPath(path)));
                playing.Add(mp);
                mp.Play();
                return;
            }
        }
        catch (Exception ex) { Log.Write("sound: " + ex.Message); }
        SystemFallback(ev);
    }

    static void SystemFallback(TimerEvent ev)
    {
        if (ev == TimerEvent.PreAlert) SystemSounds.Asterisk.Play();
        else SystemSounds.Exclamation.Play();
    }
}
