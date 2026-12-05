using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiniTimer.Core;
using MiniTimer.Localization;
using MiniTimer.Models;

namespace MiniTimer.Services;

/// <summary>設定の保存先: exeと同じフォルダ（書き込めない場合とStore版は %LOCALAPPDATA%\MiniTimer）。</summary>
public sealed class SettingsStore
{
    public string FilePath { get; }

    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public SettingsStore(string? explicitPath = null)
    {
        if (explicitPath != null) { FilePath = explicitPath; return; }
        var exeDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
        var exePath = Path.Combine(exeDir, "MiniTimer.settings.json");
        var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiniTimer");
        var dataPath = Path.Combine(dataDir, "settings.json");
        // Store版はインストール先に書き込めない。%LOCALAPPDATA% への書き込みはパッケージ専用の LocalCache へ振り替わる
        if (Native.IsPackaged) FilePath = dataPath;
        else if (File.Exists(exePath)) FilePath = exePath;
        else if (File.Exists(dataPath)) FilePath = dataPath;
        else if (IsWritable(exeDir)) FilePath = exePath;
        else FilePath = dataPath;
    }

    public string Directory => Path.GetDirectoryName(FilePath)!;

    static bool IsWritable(string dir)
    {
        try
        {
            var probe = Path.Combine(dir, ".minitimer_write_test");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }

    public AppSettings Load(out string? backupName)
    {
        backupName = null;
        AppSettings? s = null;
        if (File.Exists(FilePath))
        {
            try
            {
                s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json);
                if (s == null) throw new JsonException("empty");
            }
            catch (Exception)
            {
                var backup = FilePath + ".broken-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                try { File.Move(FilePath, backup, true); } catch { }
                backupName = Path.GetFileName(backup);
                s = null;
            }
        }
        s ??= new AppSettings();
        Sanitize(s);
        return s;
    }

    static void Sanitize(AppSettings s)
    {
        if (!Enum.IsDefined(s.Language)) s.Language = Language.En;
        s.Profiles ??= new();
        s.Profiles.RemoveAll(p => p == null);
        s.LockToggleHotkey ??= "";
        s.ManagerHotkey ??= "";
        foreach (var p in s.Profiles)
        {
            p.Name = string.IsNullOrWhiteSpace(p.Name) ? Strings.For(s.Language).Timer : p.Name;
            p.Spec ??= new();
            p.State ??= new();
            p.Alert ??= new();
            p.Window ??= new();
            p.HotkeyStart ??= "";
            p.HotkeyReset ??= "";
            p.Alert.SoundPath ??= "";
            p.Alert.PreSoundPath ??= "";
            p.Window.Background ??= "#1E1E24";
            p.Window.Foreground ??= "#FFFFFF";
            if (p.Id == Guid.Empty) p.Id = Guid.NewGuid();
            if (p.State.Status == RunStatus.Running && p.State.AnchorUtc is null) TimerEngine.Reset(p.State);
            if (p.State.AnchorUtc is DateTime a && a.Kind != DateTimeKind.Utc)
                p.State.AnchorUtc = DateTime.SpecifyKind(a, DateTimeKind.Utc);
            if (p.State.TargetUtc is DateTime t && t.Kind != DateTimeKind.Utc)
                p.State.TargetUtc = DateTime.SpecifyKind(t, DateTimeKind.Utc);
            if (!(p.Window.Width >= 40)) p.Window.Width = 190;
            if (!(p.Window.Height >= 24)) p.Window.Height = 70;
        }
    }

    public void Save(AppSettings s)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(s, Json));
            File.Move(tmp, FilePath, true);
        }
        catch (Exception ex)
        {
            Log.Write("save failed: " + ex.Message);
        }
    }
}

public static class Log
{
    public static string? Dir { get; set; }

    public static void Write(string message)
    {
        try
        {
            if (Dir == null) return;
            File.AppendAllText(Path.Combine(Dir, "MiniTimer.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch { }
    }
}
