using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QuickKeyTips;

/// <summary>
/// 从启动程序提取图标，供所有窗口、任务栏和托盘统一使用。
/// </summary>
public static class AppIconProvider
{
    private static readonly Lazy<Icon> SharedIcon = new(CreateIcon);

    public static Icon ApplicationIcon => SharedIcon.Value;

    private static Icon CreateIcon()
    {
        try
        {
            Icon? icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (icon is not null)
            {
                return icon;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or FileNotFoundException)
        {
            // 开发宿主可能没有可提取图标，使用系统应用图标回退。
        }

        return (Icon)SystemIcons.Application.Clone();
    }
}
