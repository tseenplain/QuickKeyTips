using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace QuickKeyTips;

/// <summary>
/// 将 WinForms 键值转换为适合配置文件显示的组合键文本。
/// </summary>
public static class ShortcutKeyFormatter
{
    public static bool TryFormat(Keys keyData, out string shortcut)
    {
        Keys keyCode = keyData & Keys.KeyCode;
        if (keyCode is Keys.None or Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or
            Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or
            Keys.Menu or Keys.LMenu or Keys.RMenu or Keys.LWin or Keys.RWin)
        {
            shortcut = string.Empty;
            return false;
        }

        var parts = new List<string>(4);
        if ((keyData & Keys.Control) == Keys.Control)
        {
            parts.Add("Ctrl");
        }

        if ((keyData & Keys.Alt) == Keys.Alt)
        {
            parts.Add("Alt");
        }

        if ((keyData & Keys.Shift) == Keys.Shift)
        {
            parts.Add("Shift");
        }

        parts.Add(GetKeyName(keyCode));
        shortcut = string.Join("+", parts);
        return true;
    }

    private static string GetKeyName(Keys keyCode)
    {
        if (keyCode is >= Keys.D0 and <= Keys.D9)
        {
            return ((char)('0' + keyCode - Keys.D0)).ToString();
        }

        if (keyCode is >= Keys.NumPad0 and <= Keys.NumPad9)
        {
            return "Num" + (keyCode - Keys.NumPad0);
        }

        return keyCode switch
        {
            Keys.Return => "Enter",
            Keys.Escape => "Esc",
            Keys.Back => "Backspace",
            Keys.Space => "Space",
            Keys.Prior => "PageUp",
            Keys.Next => "PageDown",
            Keys.OemMinus => "-",
            Keys.Oemplus => "=",
            Keys.Oemcomma => ",",
            Keys.OemPeriod => ".",
            Keys.OemQuestion => "/",
            Keys.OemSemicolon => ";",
            Keys.OemQuotes => "'",
            Keys.OemOpenBrackets => "[",
            Keys.OemCloseBrackets => "]",
            Keys.OemPipe => "\\",
            Keys.Oemtilde => "`",
            _ => keyCode.ToString()
        };
    }
}
