using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace QuickKeyTips;

public enum GlobalHotkeyScanMode
{
    OpenArkDriver,
    RegistrationProbe
}

public sealed record GlobalHotkeyScanItem(
    string Shortcut,
    string ProcessName,
    uint? ProcessId,
    uint? ThreadId,
    uint? WindowHandle,
    string Source);

public sealed record GlobalHotkeyScanResult(
    GlobalHotkeyScanMode Mode,
    IReadOnlyList<GlobalHotkeyScanItem> Items,
    int CandidateCount,
    string Detail);

/// <summary>
/// 优先通过已加载的 OpenArkDrv 枚举系统热键，驱动不可用时降级为常用组合键占用探测。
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

    public static GlobalHotkeyScanResult Scan(IntPtr windowHandle)
    {
        if (OpenArkHotkeyEnumerator.TryEnumerate(out IReadOnlyList<OpenArkHotkeyEntry> entries, out string reason))
        {
            GlobalHotkeyScanItem[] items = entries
                .Select(entry => new GlobalHotkeyScanItem(
                    OpenArkHotkeyEnumerator.FormatShortcut(entry.Modifiers, entry.VirtualKey),
                    entry.ProcessName,
                    entry.ProcessId,
                    entry.ThreadId,
                    entry.WindowHandle,
                    "OpenArkDrv 枚举"))
                .DistinctBy(item => new
                {
                    item.Shortcut,
                    item.ProcessId,
                    item.ThreadId,
                    item.WindowHandle
                })
                .OrderBy(item => item.Shortcut, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.ProcessId)
                .ToArray();
            return new GlobalHotkeyScanResult(
                GlobalHotkeyScanMode.OpenArkDriver,
                items,
                0,
                "已通过 OpenArkDrv 读取 win32k 热键表。结果包含驱动可识别的注册进程信息。");
        }

        IReadOnlyList<string> unavailable = FindUnavailableCommonShortcuts(windowHandle);
        GlobalHotkeyScanItem[] fallbackItems = unavailable
            .Select(shortcut => new GlobalHotkeyScanItem(
                shortcut,
                "系统或其他程序",
                null,
                null,
                null,
                "注册探测"))
            .ToArray();
        return new GlobalHotkeyScanResult(
            GlobalHotkeyScanMode.RegistrationProbe,
            fallbackItems,
            GetCommonCandidates().Count,
            $"{reason}；已自动降级为常用组合键占用探测，无法确定占用进程。");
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
