using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Windows.Media;
using MiniTimer.Core;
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
            Tray?.ShowBalloon(p.Name, Message(p, ev));
    }

    static string Message(Profile p, TimerEvent ev)
    {
        var s = p.Spec;
        string pre = TimerEngine.Format(s.PreAlertSec);
        string msg = (s.Mode, ev) switch
        {
            (TimerMode.CountDown, TimerEvent.PreAlert) => $"まもなく時間です（残り {pre}）",
            (TimerMode.CountDown, _) => "時間になりました",
            (TimerMode.SpawnWindow, TimerEvent.PreAlert) => $"まもなく湧き幅に入ります（あと {pre}）",
            (TimerMode.SpawnWindow, TimerEvent.WindowOpen) => "湧き幅に入りました",
            (TimerMode.SpawnWindow, _) => "湧き幅が終了しました",
            (TimerMode.CountUp, TimerEvent.PreAlert) => $"まもなく {TimerEngine.Format(s.CountUpAlertSec)} 経過します",
            _ => $"{TimerEngine.Format(s.CountUpAlertSec)} 経過しました",
        };
        if (ev == TimerEvent.End && s.AutoRepeat) msg += "（自動リピート）";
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
