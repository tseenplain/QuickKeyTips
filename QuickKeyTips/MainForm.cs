using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QuickKeyTips;

public partial class MainForm : Form
{
    private readonly ShortcutConfigManager configManager;
    private readonly OverlayForm overlay;
    private readonly System.Windows.Forms.Timer checkTimer;

    private NotifyIcon notifyIcon = null!;
    private ContextMenuStrip contextMenu = null!;
    private Icon? customTrayIcon;
    private Dictionary<string, string> shortcutMap;
    private string? lastProcessName;
    private string? lastTips;
    private Rectangle lastWorkingArea;
    private bool isExiting;

    public MainForm()
    {
        configManager = new ShortcutConfigManager();
        shortcutMap = ShortcutConfigManager.CreateDefaults();
        overlay = new OverlayForm();
        checkTimer = new System.Windows.Forms.Timer { Interval = 300 };

        InitializeComponent();
        SetupNotifyIcon();
        ReloadConfiguration(showSuccessMessage: false);

        checkTimer.Tick += CheckActiveWindow;
        checkTimer.Start();
        Shown += (_, _) => Hide();
    }

    private void InitializeComponent()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1, 1);
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "MainForm";
        Opacity = 0;
        ShowInTaskbar = false;
        Text = "QuickKeyTips";
        WindowState = FormWindowState.Minimized;
        ResumeLayout(false);
    }

    private void SetupNotifyIcon()
    {
        contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("打开配置中心", null, EditConfig_Click);
        contextMenu.Items.Add("重新加载配置", null, ReloadConfig_Click);
        contextMenu.Items.Add("打开配置目录", null, OpenConfigDirectory_Click);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("退出", null, Exit_Click);

        customTrayIcon = LoadTrayIcon();
        notifyIcon = new NotifyIcon
        {
            Icon = customTrayIcon ?? SystemIcons.Information,
            Text = "QuickKeyTips 快捷键提示",
            Visible = true,
            ContextMenuStrip = contextMenu
        };
        notifyIcon.DoubleClick += EditConfig_Click;
    }

    private static Icon? LoadTrayIcon()
    {
        try
        {
            using var stream = new MemoryStream(Properties.Resources.quick_key);
            using var icon = new Icon(stream);
            return (Icon)icon.Clone();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private void ReloadConfiguration(bool showSuccessMessage)
    {
        try
        {
            shortcutMap = configManager.Load();
            InvalidateOverlayState();
            if (showSuccessMessage)
            {
                notifyIcon.ShowBalloonTip(
                    1800,
                    "QuickKeyTips",
                    $"已重新加载 {shortcutMap.Count} 条快捷键配置。",
                    ToolTipIcon.Info);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            shortcutMap = ShortcutConfigManager.CreateDefaults();
            InvalidateOverlayState();
            MessageBox.Show(
                $"无法加载配置，将临时使用默认值。\n\n{ex.Message}\n\n原配置不会被覆盖。",
                "配置加载失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void CheckActiveWindow(object? sender, EventArgs e)
    {
        if (!ForegroundWindowTracker.TryGetCurrent(out ForegroundWindowInfo activeWindow) ||
            !shortcutMap.TryGetValue(activeWindow.ProcessName, out string? tips) ||
            string.IsNullOrWhiteSpace(tips))
        {
            if (lastProcessName is not null)
            {
                overlay.HideTips();
                InvalidateOverlayState();
            }

            return;
        }

        if (string.Equals(lastProcessName, activeWindow.ProcessName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(lastTips, tips, StringComparison.Ordinal) &&
            lastWorkingArea == activeWindow.WorkingArea)
        {
            return;
        }

        overlay.ShowTips(tips, activeWindow.WorkingArea);
        lastProcessName = activeWindow.ProcessName;
        lastTips = tips;
        lastWorkingArea = activeWindow.WorkingArea;
    }

    private void InvalidateOverlayState()
    {
        lastProcessName = null;
        lastTips = null;
        lastWorkingArea = Rectangle.Empty;
    }

    private void EditConfig_Click(object? sender, EventArgs e)
    {
        var workingData = new Dictionary<string, string>(
            shortcutMap,
            StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            using var configForm = new ConfigForm(workingData, configManager.ConfigPath);
            if (configForm.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            workingData = configForm.GetUpdatedData();
            try
            {
                configManager.Save(workingData);
                shortcutMap = workingData;
                overlay.HideTips();
                InvalidateOverlayState();
                notifyIcon.ShowBalloonTip(
                    1800,
                    "QuickKeyTips",
                    $"已保存 {shortcutMap.Count} 条快捷键配置。",
                    ToolTipIcon.Info);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(
                    $"配置保存失败：{ex.Message}\n\n编辑内容已保留，请修正问题后重试。",
                    "保存失败",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }

    private void ReloadConfig_Click(object? sender, EventArgs e)
    {
        ReloadConfiguration(showSuccessMessage: true);
    }

    private void OpenConfigDirectory_Click(object? sender, EventArgs e)
    {
        try
        {
            Directory.CreateDirectory(configManager.ConfigDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = configManager.ConfigDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show(
                $"无法打开配置目录：{ex.Message}",
                "打开失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void Exit_Click(object? sender, EventArgs e)
    {
        isExiting = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!isExiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        checkTimer.Stop();
        overlay.Close();
        notifyIcon.Visible = false;
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            checkTimer.Dispose();
            overlay.Dispose();
            notifyIcon.Dispose();
            contextMenu.Dispose();
            customTrayIcon?.Dispose();
        }

        base.Dispose(disposing);
    }
}
