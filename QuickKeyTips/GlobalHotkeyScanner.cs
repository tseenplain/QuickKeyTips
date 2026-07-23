using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace QuickKeyTips;

/// <summary>
/// Windows 不提供已注册热键枚举接口，通过短暂注册探测常用组合键是否已被占用。
/// </summary>
public static class GlobalHotkeyScanner
{
    private const int ProbeIdentifier = 0x5153;

    public static IReadOnlyList<string> GetCommonCandidates()
    {
        var keys = new List<Keys>();
        keys.AddRange(Enumerable.Range((int)Keys.A, 26).Select(value => (Keys)value));
        keys.AddRange(Enumerable.Range((int)Keys.D0, 10).Select(value => (Keys)value));
        keys.AddRange(Enumerable.Range((int)Keys.F1, 12).Select(value => (Keys)value));
        keys.AddRange(new[]
        {
            Keys.Insert,
            Keys.Delete,
            Keys.Home,
            Keys.End,
            Keys.Prior,
            Keys.Next,
            Keys.Space
        });

        string[] keyNames = keys
            .Select(key => ShortcutKeyFormatter.TryFormat(Keys.Control | key, out string shortcut)
                ? shortcut["Ctrl+".Length..]
                : string.Empty)
            .Where(keyName => keyName.Length > 0)
            .ToArray();
        string[] modifiers =
        {
            "Ctrl",
            "Alt",
            "Shift",
            "Ctrl+Alt",
            "Ctrl+Shift",
            "Alt+Shift",
            "Ctrl+Alt+Shift",
            "Win",
            "Win+Ctrl",
            "Win+Alt",
            "Win+Shift"
        };

        return modifiers
            .SelectMany(modifier => keyNames.Select(keyName => $"{modifier}+{keyName}"))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static IReadOnlyList<string> FindUnavailableCommonShortcuts(IntPtr windowHandle)
    {
        var unavailable = new List<string>();
        foreach (string shortcut in GetCommonCandidates())
        {
            if (!GlobalHotkey.Register(windowHandle, ProbeIdentifier, shortcut))
            {
                unavailable.Add(shortcut);
                continue;
            }

            GlobalHotkey.Unregister(windowHandle, ProbeIdentifier);
        }

        return unavailable;
    }
}
