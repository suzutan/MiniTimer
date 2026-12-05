using System;
using System.Windows.Controls;
using System.Windows.Input;
using MiniTimer.Core;

namespace MiniTimer.Views;

/// <summary>TextBoxを「押したキーを記録する」入力欄にする。Backspace/Deleteで解除。</summary>
internal static class HotkeyCapture
{
    public static void Attach(TextBox box, App? app, Action<string>? onChanged = null)
    {
        box.IsReadOnly = true;
        box.IsReadOnlyCaretVisible = false;
        box.Cursor = Cursors.Hand;
        if (app != null)
        {
            // 入力中は登録済みのグローバルホットキーを外して、押したキーがここに届くようにする
            box.GotKeyboardFocus += (_, _) => app.SuspendHotkeys();
            box.LostKeyboardFocus += (_, _) => app.ResumeHotkeys();
        }
        box.PreviewKeyDown += (_, e) =>
        {
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key is Key.Back or Key.Delete or Key.Escape)
            {
                box.Text = "";
                onChanged?.Invoke("");
                return;
            }
            if (Hotkey.IsModifierKey(key) || key == Key.None || key == Key.ImeProcessed) return;
            var hk = new Hotkey(Keyboard.Modifiers, key);
            box.Text = hk.ToString();
            onChanged?.Invoke(box.Text);
        };
    }
}
