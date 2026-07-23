using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QuickKeyTips;

public partial class MainForm : Form
{
    private const int WmHotkey = 0x0312;
    private const int ToggleDisplayHotkeyId = 0x514B;

    private readonly ShortcutConfigManager configManager;
    private readonly OverlayForm overlay;
    private readonly System.Windows.Forms.Timer checkTimer;

    private NotifyIcon notifyIcon = null!;
    private ContextMenuStrip contextMenu = null!;
    private ToolStripMenuItem displayToggleMenuItem = null!;
    private QuickKeyTipsSettings settings;
    private string? lastProcessName;
    private string? lastTips;
    private Rectangle lastWorkingArea;
    private bool displayEnabled = true;
    private bool globalHotkeyRegistered;
    private bool isExiting;

    public MainForm()
    {
        configManager = new ShortcutConfigManager();
        settings = ShortcutConfigManager.CreateDefaultSettings();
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
        Icon = AppIconProvider.ApplicationIcon;
        WindowState = FormWindowState.Minimized;
        ResumeLayout(false);
    }

    private void SetupNotifyIcon()
    {
        contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("打开配置中心", null, EditConfig_Click);
        displayToggleMenuItem = new ToolStripMenuItem();
        displayToggleMenuItem.Click += ToggleDisplay_Click;
        contextMenu.Items.Add(displayToggleMenuItem);
        contextMenu.Items.Add("重新加载配置", null, ReloadConfig_Click);
        contextMenu.Items.Add("打开配置目录", null, OpenConfigDirectory_Click);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("退出", null, Exit_Click);

        notifyIcon = new NotifyIcon
        {
            Icon = AppIconProvider.ApplicationIcon,
            Text = "QuickKeyTips 快捷键提示",
            Visible = true,
            ContextMenuStrip = contextMenu
        };
        notifyIcon.DoubleClick += EditConfig_Click;
        UpdateDisplayToggleMenu();
    }

    private void ReloadConfiguration(bool showSuccessMessage)
    {
        try
        {
            settings = configManager.LoadSettings();
            overlay.ApplyStyle(settings.OverlayStyle);
            RegisterConfiguredGlobalHotkey(showFailureTip: true);
            InvalidateOverlayState();
            if (showSuccessMessage)
            {
                notifyIcon.ShowBalloonTip(
                    1800,
                    "QuickKeyTips",
                    $"已重新加载 {settings.Shortcuts.Count} 条快捷键配置。",
                    ToolTipIcon.Info);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            settings = ShortcutConfigManager.CreateDefaultSettings();
            overlay.ApplyStyle(settings.OverlayStyle);
            RegisterConfiguredGlobalHotkey(showFailureTip: true);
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
        if (!displayEnabled)
        {
            HideOverlayAndResetState();
            return;
        }

        if (!ForegroundWindowTracker.TryGetCurrent(out ForegroundWindowInfo activeWindow) ||
            settings.DisabledProcesses.Contains(activeWindow.ProcessName) ||
            !settings.Shortcuts.TryGetValue(activeWindow.ProcessName, out string? tips) ||
            string.IsNullOrWhiteSpace(tips))
        {
            HideOverlayAndResetState();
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

    private void HideOverlayAndResetState()
    {
        if (overlay.Visible || lastProcessName is not null)
        {
            overlay.HideTips();
            InvalidateOverlayState();
        }
    }

    private void EditConfig_Click(object? sender, EventArgs e)
    {
        QuickKeyTipsSettings workingSettings = settings.Clone();
        while (true)
        {
            using var configForm = new ConfigForm(
                workingSettings.Shortcuts,
                configManager.ConfigPath,
                workingSettings.OverlayStyle,
                workingSettings.DisabledProcesses,
                workingSettings.ToggleDisplayHotkey);
            if (configForm.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            workingSettings = new QuickKeyTipsSettings
            {
                Shortcuts = configForm.GetUpdatedData(),
                DisabledProcesses = configForm.GetUpdatedDisabledProcesses(),
                ToggleDisplayHotkey = configForm.GetUpdatedToggleDisplayHotkey(),
                OverlayStyle = configForm.GetUpdatedOverlayStyle()
            };
            try
            {
                configManager.Save(workingSettings);
                settings = workingSettings.Clone();
                overlay.ApplyStyle(settings.OverlayStyle);
                bool hotkeyRegistered = RegisterConfiguredGlobalHotkey(showFailureTip: false);
                overlay.HideTips();
                InvalidateOverlayState();
                notifyIcon.ShowBalloonTip(
                    1800,
                    "QuickKeyTips",
                    hotkeyRegistered
                        ? $"已保存 {settings.Shortcuts.Count} 条配置；全局开关为 {settings.ToggleDisplayHotkey}。"
                        : $"配置已保存，但 {settings.ToggleDisplayHotkey} 已被占用，系统级热键未启用。",
                    hotkeyRegistered ? ToolTipIcon.Info : ToolTipIcon.Warning);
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

    private void ToggleDisplay_Click(object? sender, EventArgs e)
    {
        ToggleDisplayState();
    }

    private void ToggleDisplayState()
    {
        displayEnabled = !displayEnabled;
        if (!displayEnabled)
        {
            HideOverlayAndResetState();
        }
        else
        {
            InvalidateOverlayState();
        }

        UpdateDisplayToggleMenu();
        notifyIcon.ShowBalloonTip(
            1400,
            "QuickKeyTips",
            displayEnabled ? "快捷键提示已全局启用。" : "快捷键提示已全局暂停。",
            ToolTipIcon.Info);
    }

    private void UpdateDisplayToggleMenu()
    {
        if (displayToggleMenuItem is null)
        {
            return;
        }

        string action = displayEnabled ? "暂停快捷键提示" : "启用快捷键提示";
        displayToggleMenuItem.Text = $"{action} ({settings.ToggleDisplayHotkey})";
        displayToggleMenuItem.Checked = !displayEnabled;
    }

    private bool RegisterConfiguredGlobalHotkey(bool showFailureTip)
    {
        if (globalHotkeyRegistered)
        {
            GlobalHotkey.Unregister(Handle, ToggleDisplayHotkeyId);
            globalHotkeyRegistered = false;
        }

        globalHotkeyRegistered = GlobalHotkey.Register(
            Handle,
            ToggleDisplayHotkeyId,
            settings.ToggleDisplayHotkey);
        UpdateDisplayToggleMenu();
        if (!globalHotkeyRegistered && showFailureTip)
        {
            notifyIcon.ShowBalloonTip(
                2200,
                "全局热键不可用",
                $"{settings.ToggleDisplayHotkey} 已被其他程序占用，请在配置中心重新设置。",
                ToolTipIcon.Warning);
        }

        return globalHotkeyRegistered;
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

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmHotkey && message.WParam.ToInt32() == ToggleDisplayHotkeyId)
        {
            ToggleDisplayState();
            return;
        }

        base.WndProc(ref message);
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
            if (globalHotkeyRegistered && IsHandleCreated)
            {
                GlobalHotkey.Unregister(Handle, ToggleDisplayHotkeyId);
                globalHotkeyRegistered = false;
            }

            checkTimer.Dispose();
            overlay.Dispose();
            notifyIcon.Dispose();
            contextMenu.Dispose();
        }

        base.Dispose(disposing);
    }
}
