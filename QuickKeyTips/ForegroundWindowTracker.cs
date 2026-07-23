using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QuickKeyTips;

public readonly record struct ForegroundWindowInfo(string ProcessName, Rectangle WorkingArea);

/// <summary>封装 Windows 前台窗口查询，避免窗体直接处理原生句柄。</summary>
public static class ForegroundWindowTracker
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);

    public static bool TryGetCurrent(out ForegroundWindowInfo windowInfo)
    {
        windowInfo = default;
        try
        {
            IntPtr windowHandle = GetForegroundWindow();
            if (windowHandle == IntPtr.Zero)
            {
                return false;
            }

            GetWindowThreadProcessId(windowHandle, out uint processId);
            if (processId == 0)
            {
                return false;
            }

            using Process process = Process.GetProcessById((int)processId);
            string processName = ShortcutConfigManager.NormalizeProcessName(process.ProcessName);
            Rectangle workingArea = Screen.FromHandle(windowHandle).WorkingArea;
            windowInfo = new ForegroundWindowInfo(processName, workingArea);
            return true;
        }
        catch (ArgumentException)
        {
            // 进程可能在查询期间退出，下一次轮询会重新获取。
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (Win32Exception)
        {
            // 某些受保护进程不允许读取信息，按未匹配窗口处理。
            return false;
        }
    }
}
