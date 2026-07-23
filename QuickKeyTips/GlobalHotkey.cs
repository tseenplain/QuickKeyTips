using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QuickKeyTips;

public readonly record struct GlobalHotkeyBinding(uint Modifiers, Keys Key);

/// <summary>
/// 解析并注册 Windows 系统级热键。
/// </summary>
public static class GlobalHotkey
{
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;

    public static bool TryParse(string? shortcut, out GlobalHotkeyBinding binding)
    {
        binding = default;
        if (string.IsNullOrWhiteSpace(shortcut))
        {
            return false;
        }

        string[] parts = shortcut.Split(
            '+',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        uint modifiers = 0;
        for (int index = 0; index < parts.Length - 1; index++)
        {
            uint modifier = parts[index].ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => ModControl,
                "ALT" => ModAlt,
                "SHIFT" => ModShift,
                "WIN" or "WINDOWS" => ModWin,
                _ => 0
            };
            if (modifier == 0 || (modifiers & modifier) != 0)
            {
                return false;
            }

            modifiers |= modifier;
        }

        if (!TryParseKey(parts[^1], out Keys key))
        {
            return false;
        }

        binding = new GlobalHotkeyBinding(modifiers | ModNoRepeat, key);
        return true;
    }

    public static bool Register(IntPtr windowHandle, int identifier, string shortcut)
    {
        return TryParse(shortcut, out GlobalHotkeyBinding binding) &&
            RegisterHotKey(
                windowHandle,
                identifier,
                binding.Modifiers,
                (uint)(binding.Key & Keys.KeyCode));
    }

    public static void Unregister(IntPtr windowHandle, int identifier)
    {
        UnregisterHotKey(windowHandle, identifier);
    }

    private static bool TryParseKey(string value, out Keys key)
    {
        key = value.ToUpperInvariant() switch
        {
            "ENTER" => Keys.Return,
            "ESC" or "ESCAPE" => Keys.Escape,
            "BACKSPACE" => Keys.Back,
            "SPACE" => Keys.Space,
            "PAGEUP" => Keys.Prior,
            "PAGEDOWN" => Keys.Next,
            "-" => Keys.OemMinus,
            "=" => Keys.Oemplus,
            "," => Keys.Oemcomma,
            "." => Keys.OemPeriod,
            "/" => Keys.OemQuestion,
            ";" => Keys.OemSemicolon,
            "'" => Keys.OemQuotes,
            "[" => Keys.OemOpenBrackets,
            "]" => Keys.OemCloseBrackets,
            "\\" => Keys.OemPipe,
            "`" => Keys.Oemtilde,
            _ => Keys.None
        };
        if (key != Keys.None)
        {
            return true;
        }

        if (value.Length == 1 && char.IsDigit(value[0]))
        {
            key = Keys.D0 + (value[0] - '0');
            return true;
        }

        if (value.StartsWith("Num", StringComparison.OrdinalIgnoreCase) &&
            value.Length == 4 &&
            char.IsDigit(value[3]))
        {
            key = Keys.NumPad0 + (value[3] - '0');
            return true;
        }

        return Enum.TryParse(value, true, out key) && !IsModifierKey(key & Keys.KeyCode);
    }

    private static bool IsModifierKey(Keys key)
    {
        return key is Keys.None or Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or
            Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or
            Keys.Menu or Keys.LMenu or Keys.RMenu or Keys.LWin or Keys.RWin;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(
        IntPtr windowHandle,
        int identifier,
        uint modifiers,
        uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr windowHandle, int identifier);
}
