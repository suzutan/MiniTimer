using System;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace MiniTimer.Services;

public enum AutoStartState { Off, On, Blocked }

/// <summary>
/// Windows起動時の自動起動。exe版は HKCU の Run キー、Store版はパッケージの StartupTask を使う。
/// Store版ではレジストリへの書き込みが仮想化され、Run キーが効かないため。
/// </summary>
public static class AutoStart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "MiniTimer";
    // packaging/AppxManifest.xml の StartupTask の TaskId と一致させる
    const string TaskId = "MiniTimerStartup";

    public static async Task<AutoStartState> GetAsync()
    {
        if (!Native.IsPackaged) return GetRunKey();
        try { return ToState((await StartupTask.GetAsync(TaskId)).State); }
        catch (Exception ex) { Log.Write("autostart: " + ex.Message); return AutoStartState.Off; }
    }

    public static async Task<AutoStartState> SetAsync(bool on)
    {
        if (!Native.IsPackaged) { SetRunKey(on); return GetRunKey(); }
        try
        {
            var task = await StartupTask.GetAsync(TaskId);
            if (on) return ToState(await task.RequestEnableAsync());
            task.Disable();
            return ToState(task.State);
        }
        catch (Exception ex) { Log.Write("autostart: " + ex.Message); return await GetAsync(); }
    }

    static AutoStartState ToState(StartupTaskState state) => state switch
    {
        StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy => AutoStartState.On,
        StartupTaskState.DisabledByUser or StartupTaskState.DisabledByPolicy => AutoStartState.Blocked,
        _ => AutoStartState.Off,
    };

    static AutoStartState GetRunKey()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(Name) is string s && s.Contains(Environment.ProcessPath ?? "\0", StringComparison.OrdinalIgnoreCase)
                ? AutoStartState.On : AutoStartState.Off;
        }
        catch { return AutoStartState.Off; }
    }

    static void SetRunKey(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) k.SetValue(Name, $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue(Name, false);
        }
        catch (Exception ex) { Log.Write("autostart: " + ex.Message); }
    }
}
