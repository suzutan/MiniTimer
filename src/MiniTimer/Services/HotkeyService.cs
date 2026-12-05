using System;
using System.Collections.Generic;
using System.Windows.Interop;
using MiniTimer.Core;

namespace MiniTimer.Services;

/// <summary>RegisterHotKey によるグローバルホットキー。メッセージ専用ウィンドウで受ける。</summary>
public sealed class HotkeyService : IDisposable
{
    const int WM_HOTKEY = 0x0312;
    readonly HwndSource source;
    readonly Dictionary<int, Action> actions = new();
    int nextId = 1;

    public HotkeyService()
    {
        var prm = new HwndSourceParameters("MiniTimerHotkeySink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ParentWindow = new IntPtr(-3), // HWND_MESSAGE
        };
        source = new HwndSource(prm);
        source.AddHook(WndProc);
    }

    /// <summary>登録。失敗（書式不正・他アプリと競合）なら false。</summary>
    public bool Register(string text, Action action)
    {
        if (!Hotkey.TryParse(text, out var hk)) return false;
        int id = nextId++;
        if (!Native.RegisterHotKey(source.Handle, id, hk.NativeModifiers | 0x4000 /*MOD_NOREPEAT*/, hk.VirtualKey))
            return false;
        actions[id] = action;
        return true;
    }

    public void UnregisterAll()
    {
        foreach (var id in actions.Keys) Native.UnregisterHotKey(source.Handle, id);
        actions.Clear();
        nextId = 1;
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && actions.TryGetValue(wParam.ToInt32(), out var a))
        {
            handled = true;
            try { a(); } catch (Exception ex) { Log.Write("hotkey action: " + ex); }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        source.RemoveHook(WndProc);
        source.Dispose();
    }
}
