using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;

namespace QuickKeyTips;

public sealed record LocalProcessInfo(string ProcessName, string WindowTitle);

/// <summary>
/// 枚举并搜索本机运行中的进程，统一处理进程退出和访问受限情况。
/// </summary>
public static class LocalProcessCatalog
{
    public static IReadOnlyList<LocalProcessInfo> GetRunningProcesses()
    {
        var processes = new List<LocalProcessInfo>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id == Environment.ProcessId)
                    {
                        continue;
                    }

                    string processName = ShortcutConfigManager.NormalizeProcessName(
                        process.ProcessName);
                    string windowTitle = process.MainWindowTitle.Trim();
                    processes.Add(new LocalProcessInfo(processName, windowTitle));
                }
                catch (Exception ex) when (
                    ex is ArgumentException or InvalidOperationException or
                    NotSupportedException or Win32Exception)
                {
                    // 进程可能已退出或不允许读取，忽略后继续枚举。
                }
            }
        }

        return Search(processes, string.Empty);
    }

    public static IReadOnlyList<LocalProcessInfo> Search(
        IEnumerable<LocalProcessInfo> processes,
        string? keyword)
    {
        string normalizedKeyword = keyword?.Trim() ?? string.Empty;
        IEnumerable<LocalProcessInfo> filtered = processes;
        if (normalizedKeyword.Length > 0)
        {
            filtered = filtered.Where(process =>
                process.ProcessName.Contains(normalizedKeyword, StringComparison.OrdinalIgnoreCase) ||
                process.WindowTitle.Contains(normalizedKeyword, StringComparison.OrdinalIgnoreCase));
        }

        return filtered
            .GroupBy(process => process.ProcessName, StringComparer.OrdinalIgnoreCase)
            .Select(group => new LocalProcessInfo(
                group.First().ProcessName,
                string.Join(
                    " · ",
                    group.Select(process => process.WindowTitle)
                        .Where(title => title.Length > 0)
                        .Distinct(StringComparer.CurrentCultureIgnoreCase)
                        .OrderBy(title => title, StringComparer.CurrentCultureIgnoreCase))))
            .OrderBy(process => process.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
