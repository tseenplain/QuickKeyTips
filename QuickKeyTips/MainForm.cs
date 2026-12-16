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
    private const int AlternateToggleDisplayHotkeyId = ToggleDisplayHotkeyId + 1;

    private readonly ShortcutConfigManager configManager;
    private readonly OverlayForm overlay;
    private readonly System.Windows.Forms.Timer checkTimer;

    private NotifyIcon notifyIcon = null!;
    private ContextMenuStrip contextMenu = null!;
    private ToolStripMenuItem displayToggleMenuItem = null!;
    private ConfigForm? openConfigForm;
    private QuickKeyTipsSettings settings;
    private string? lastProcessName;
    private string? lastTips;
    private Rectangle lastWorkingArea;
    private bool displayEnabled = true;
    private int? registeredHotkeyId;
    private bool isExiting;

    public MainForm() : this(new ShortcutConfigManager())
    {
    }

    internal MainForm(ShortcutConfigManager configManager)
    {
        this.configManager = configManager;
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
        QuickKeyTipsSettings loadedSettings;
        try
        {
            loadedSettings = configManager.LoadSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            TryApplySettings(settings, save: false);
            string fallback = showSuccessMessage ? "继续使用当前配置" : "临时使用默认配置";
            notifyIcon.ShowBalloonTip(
                3500,
                "配置加载失败",
                $"{fallback}。{ex.Message}",
                ToolTipIcon.Warning);
            return;
        }

        if (!TryApplySettings(loadedSettings, save: false))
        {
            ShowHotkeyUnavailable(loadedSettings.ToggleDisplayHotkey, "继续使用当前配置。");
        }
        else if (registeredHotkeyId is null)
        {
            ShowHotkeyUnavailable(settings.ToggleDisplayHotkey, "可通过托盘菜单启停提示。");
        }
        else if (showSuccessMessage)
        {
            notifyIcon.ShowBalloonTip(
                1800,
                "QuickKeyTips",
                $"已重新加载 {settings.Shortcuts.Count} 条快捷键配置。",
                ToolTipIcon.Info);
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
        if (openConfigForm is not null && !openConfigForm.IsDisposed)
        {
            if (openConfigForm.WindowState == FormWindowState.Minimized)
            {
                openConfigForm.WindowState = FormWindowState.Normal;
            }

            openConfigForm.Activate();
            openConfigForm.BringToFront();
            return;
        }

        openConfigForm = null;
        QuickKeyTipsSettings workingSettings = settings.Clone();
        while (true)
        {
            using var configForm = new ConfigForm(
                workingSettings.Shortcuts,
                configManager.ConfigPath,
                workingSettings.OverlayStyle,
                workingSettings.DisabledProcesses,
                workingSettings.ToggleDisplayHotkey);
            openConfigForm = configForm;
            DialogResult dialogResult;
            try
            {
                dialogResult = configForm.ShowDialog();
            }
            finally
            {
                if (ReferenceEquals(openConfigForm, configForm))
                {
                    openConfigForm = null;
                }
            }

            if (dialogResult != DialogResult.OK)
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
                if (!TryApplySettings(workingSettings, save: true))
                {
                    MessageBox.Show(
                        $"无法注册 {workingSettings.ToggleDisplayHotkey}。请选择其他组合后重试，编辑内容已保留。",
                        "全局热键不可用",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    continue;
                }

                notifyIcon.ShowBalloonTip(
                    1800,
                    "QuickKeyTips",
                    registeredHotkeyId.HasValue
                        ? $"已保存 {settings.Shortcuts.Count} 条配置；全局开关为 {settings.ToggleDisplayHotkey}。"
                        : $"配置已保存。{settings.ToggleDisplayHotkey} 不可用，可通过托盘菜单启停提示。",
                    registeredHotkeyId.HasValue ? ToolTipIcon.Info : ToolTipIcon.Warning);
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

        displayToggleMenuItem.Text = $"启用快捷键提示 ({settings.ToggleDisplayHotkey})";
        displayToggleMenuItem.Checked = displayEnabled;
    }

    internal bool TryApplySettings(QuickKeyTipsSettings updatedSettings, bool save)
    {
        GlobalHotkey.TryParse(settings.ToggleDisplayHotkey, out GlobalHotkeyBinding currentBinding);
        GlobalHotkey.TryParse(updatedSettings.ToggleDisplayHotkey, out GlobalHotkeyBinding updatedBinding);
        bool bindingChanged = currentBinding != updatedBinding;
        int? pendingHotkeyId = null;

        // 注册新组合时保留旧绑定，配置写入成功后再切换。
        if (registeredHotkeyId is null || bindingChanged)
        {
            int candidateId = registeredHotkeyId == ToggleDisplayHotkeyId
                ? AlternateToggleDisplayHotkeyId
                : ToggleDisplayHotkeyId;
            if (GlobalHotkey.Register(Handle, candidateId, updatedSettings.ToggleDisplayHotkey))
            {
                pendingHotkeyId = candidateId;
            }
            else if (registeredHotkeyId.HasValue || (save && bindingChanged))
            {
                return false;
            }
        }

        if (save)
        {
            try
            {
                configManager.Save(updatedSettings);
            }
            catch
            {
                if (pendingHotkeyId is int failedId)
                {
                    GlobalHotkey.Unregister(Handle, failedId);
                }

                throw;
            }
        }

        if (pendingHotkeyId.HasValue)
        {
            if (registeredHotkeyId is int previousId)
            {
                GlobalHotkey.Unregister(Handle, previousId);
            }

            registeredHotkeyId = pendingHotkeyId;
        }

        settings = updatedSettings.Clone();
        overlay.ApplyStyle(settings.OverlayStyle);
        overlay.HideTips();
        InvalidateOverlayState();
        UpdateDisplayToggleMenu();
        return true;
    }

    private void ShowHotkeyUnavailable(string shortcut, string detail)
    {
        notifyIcon.ShowBalloonTip(
            2200,
            "全局热键不可用",
            $"无法注册 {shortcut}。{detail}",
            ToolTipIcon.Warning);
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
        if (message.Msg == WmHotkey && message.WParam.ToInt32() == registeredHotkeyId)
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
            if (registeredHotkeyId is int activeId && IsHandleCreated)
            {
                GlobalHotkey.Unregister(Handle, activeId);
                registeredHotkeyId = null;
            }

            checkTimer.Dispose();
            overlay.Dispose();
            notifyIcon.Dispose();
            contextMenu.Dispose();
        }

        base.Dispose(disposing);
    }
}
