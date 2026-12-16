using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuickKeyTips;

public enum GlobalHotkeyScanMode
{
    QuickKeyTipsDriver,
    RegistrationProbe
}

public sealed record GlobalHotkeyScanItem(
    string Shortcut,
    string ProcessName,
    uint? ProcessId,
    uint? ThreadId,
    ulong? WindowHandle,
    string Source);

public sealed record GlobalHotkeyScanResult(
    GlobalHotkeyScanMode Mode,
    IReadOnlyList<GlobalHotkeyScanItem> Items,
    int CandidateCount,
    string Detail);

/// <summary>
/// 优先通过 QuickKeyTips 自有驱动枚举系统热键，驱动不可用时降级为常用组合键占用探测。
/// </summary>
public static class GlobalHotkeyScanner
{
    private const int ProbeIdentifier = 0x5153;
    private static readonly object ScanLock = new();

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

    public static Task<GlobalHotkeyScanResult> ScanAsync()
    {
        return Task.Run(() =>
        {
            // 占位热键归属扫描线程。一个扫描清理完成后再开始下一个。
            lock (ScanLock)
            {
                return Scan(IntPtr.Zero);
            }
        });
    }

    public static GlobalHotkeyScanResult Scan(IntPtr windowHandle)
    {
        if (QuickKeyTipsDriverHotkeyEnumerator.TryEnumerate(
            out IReadOnlyList<QuickKeyTipsDriverHotkeyEntry> entries,
            out string reason))
        {
            GlobalHotkeyScanItem[] items = entries
                .Select(entry => new GlobalHotkeyScanItem(
                    QuickKeyTipsDriverHotkeyEnumerator.FormatShortcut(entry.Modifiers, entry.VirtualKey),
                    entry.ProcessName,
                    entry.ProcessId,
                    entry.ThreadId,
                    entry.WindowHandle,
                    "QuickKeyTipsDrv 枚举"))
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
                GlobalHotkeyScanMode.QuickKeyTipsDriver,
                items,
                0,
                "已通过自有只读驱动读取 win32k 热键表。结果包含驱动可识别的注册进程信息。");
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
