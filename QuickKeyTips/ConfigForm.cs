using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuickKeyTips;

public partial class ConfigForm : Form
{
    private static readonly Color AccentColor = Color.FromArgb(37, 99, 235);
    private static readonly Color HeaderColor = Color.FromArgb(30, 41, 59);
    private static readonly Color SurfaceColor = Color.White;

    private readonly string configPath;
    private Dictionary<string, string> updatedData;
    private HashSet<string> updatedDisabledProcesses;
    private string updatedToggleDisplayHotkey;
    private OverlayStyleSettings overlayStyle;
    private DataGridView grid = null!;
    private TextBox searchBox = null!;
    private ComboBox inputModeBox = null!;
    private Label statusLabel = null!;
    private Button saveButton = null!;
    private Button backgroundColorButton = null!;
    private CheckBox transparentBackgroundCheckBox = null!;
    private TextBox toggleHotkeyBox = null!;
    private ListView occupiedHotkeysList = null!;
    private Label hotkeyScanStatusLabel = null!;
    private Button hotkeyScanButton = null!;
    private Control driverControls = null!;
    private Label driverStatusLabel = null!;
    private Button textColorButton = null!;
    private NumericUpDown fontSizeInput = null!;
    private NumericUpDown opacityInput = null!;
    private NumericUpDown maximumWidthInput = null!;
    private NumericUpDown marginInput = null!;
    private Panel overlayPreview = null!;
    private Font? overlayPreviewFont;
    private bool updatingOverlayStyleControls;
    private int hotkeySortColumn = -1;
    private SortOrder hotkeySortDirection = SortOrder.None;

    public ConfigForm(
        Dictionary<string, string> data,
        string configPath,
        OverlayStyleSettings? overlayStyle = null,
        IEnumerable<string>? disabledProcesses = null,
        string? toggleDisplayHotkey = null)
    {
        this.configPath = configPath;
        updatedData = new Dictionary<string, string>(data, StringComparer.OrdinalIgnoreCase);
        updatedDisabledProcesses = new HashSet<string>(
            disabledProcesses ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);
        updatedToggleDisplayHotkey = GlobalHotkey.TryParse(toggleDisplayHotkey, out _)
            ? toggleDisplayHotkey!.Trim()
            : QuickKeyTipsSettings.DefaultToggleDisplayHotkey;
        this.overlayStyle = (overlayStyle ?? new OverlayStyleSettings()).Normalize();
        CreateControls();
        LoadDataToGrid(updatedData);
        UpdateStatus();
    }

    private void CreateControls()
    {
        Text = "QuickKeyTips 配置中心";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(900, 690);
        Size = new Size(1060, 800);
        BackColor = Color.FromArgb(245, 247, 250);
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = true;
        Icon = AppIconProvider.ApplicationIcon;

        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = Padding.Empty
        };
        rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));

        MenuStrip menuStrip = CreateMenuStrip();
        rootLayout.Controls.Add(menuStrip, 0, 0);
        rootLayout.Controls.Add(CreateHeader(), 0, 1);
        rootLayout.Controls.Add(CreateSettingsTabs(), 0, 2);
        rootLayout.Controls.Add(CreateFooter(), 0, 3);
        Controls.Add(rootLayout);

        MainMenuStrip = menuStrip;
        AcceptButton = saveButton;
    }

    private MenuStrip CreateMenuStrip()
    {
        var menuStrip = new MenuStrip { Dock = DockStyle.Fill };
        var fileMenu = new ToolStripMenuItem("文件(&F)");
        fileMenu.DropDownItems.Add("导入配置(&I)…", null, ImportConfig_Click);
        fileMenu.DropDownItems.Add("打开配置目录(&O)", null, OpenConfigDirectory_Click);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add("保存并应用(&S)", null, SaveButton_Click);
        fileMenu.DropDownItems.Add("关闭(&C)", null, (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        });

        var helpMenu = new ToolStripMenuItem("帮助(&H)");
        helpMenu.DropDownItems.Add("关于 QuickKeyTips(&A)", null, About_Click);
        menuStrip.Items.Add(fileMenu);
        menuStrip.Items.Add(helpMenu);
        return menuStrip;
    }

    private Control CreateHeader()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = HeaderColor,
            Padding = new Padding(24, 16, 24, 12)
        };
        var title = new Label
        {
            AutoSize = true,
            Font = new Font(Control.DefaultFont.FontFamily, 16, FontStyle.Bold),
            ForeColor = Color.White,
            Text = "快捷键配置中心",
            Location = new Point(24, 16)
        };
        var description = new Label
        {
            AutoSize = true,
            Font = Control.DefaultFont,
            ForeColor = Color.FromArgb(203, 213, 225),
            Text = "按应用维护快捷键提示；保存后立即生效。",
            Location = new Point(26, 54)
        };
        panel.Controls.Add(title);
        panel.Controls.Add(description);
        return panel;
    }

    private Control CreateSettingsTabs()
    {
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(18, 6),
            Font = new Font(Control.DefaultFont, FontStyle.Bold)
        };
        tabs.TabPages.Add(CreateGlobalHotkeyPage());
        tabs.TabPages.Add(CreateShortcutDisplayPage());
        tabs.TabPages.Add(CreateShortcutStylePage());
        return tabs;
    }

    private TabPage CreateGlobalHotkeyPage()
    {
        var page = CreateTabPage("全局快捷键");
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(18, 14, 18, 14)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Font = Control.DefaultFont,
            ForeColor = Color.FromArgb(71, 85, 105),
            Text = "设置全局提示开关，并扫描当前系统中常用组合键的占用情况。",
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        layout.Controls.Add(CreateGlobalHotkeyEditor(), 0, 1);
        layout.Controls.Add(CreateHotkeyScannerPanel(), 0, 2);
        page.Controls.Add(layout);
        return page;
    }

    private Control CreateGlobalHotkeyEditor()
    {
        var group = new GroupBox
        {
            Dock = DockStyle.Fill,
            Text = "全局启用 / 暂停",
            Font = Control.DefaultFont,
            Padding = new Padding(12, 8, 12, 8)
        };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Padding = new Padding(4, 8, 4, 0)
        };
        flow.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "直接按下新组合键：",
            Margin = new Padding(0, 7, 8, 0)
        });
        toggleHotkeyBox = new TextBox
        {
            ReadOnly = true,
            ShortcutsEnabled = false,
            Width = 150,
            Text = updatedToggleDisplayHotkey,
            TextAlign = HorizontalAlignment.Center,
            BackColor = Color.White
        };
        toggleHotkeyBox.KeyDown += ToggleHotkeyBox_KeyDown;
        flow.Controls.Add(toggleHotkeyBox);
        flow.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = Color.FromArgb(100, 116, 139),
            Text = "需包含 Ctrl、Alt 或 Shift；保存后立即重新注册。",
            Margin = new Padding(12, 7, 0, 0)
        });
        group.Controls.Add(flow);
        return group;
    }

    private Control CreateHotkeyScannerPanel()
    {
        var group = new GroupBox
        {
            Dock = DockStyle.Fill,
            Text = "系统全局快捷键",
            Font = Control.DefaultFont,
            Padding = new Padding(12, 8, 12, 10)
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        driverControls = CreateDriverControls();
        hotkeyScanButton = CreatePrimaryButton("获取系统全局快捷键");
        hotkeyScanButton.AutoSize = true;
        hotkeyScanButton.Click += ScanGlobalHotkeys_Click;
        var buttonFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        buttonFlow.Controls.Add(hotkeyScanButton);
        buttonFlow.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = Color.FromArgb(100, 116, 139),
            Text = "优先使用 QuickKeyTipsDrv 真实枚举；不可用时自动降级；点击列标题排序。",
            Margin = new Padding(10, 7, 0, 0)
        });
        hotkeyScanStatusLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "尚未扫描",
            ForeColor = Color.FromArgb(71, 85, 105),
            TextAlign = ContentAlignment.MiddleLeft
        };
        occupiedHotkeysList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HeaderStyle = ColumnHeaderStyle.Clickable
        };
        occupiedHotkeysList.Columns.Add("快捷键", 155);
        occupiedHotkeysList.Columns.Add("进程", 160);
        occupiedHotkeysList.Columns.Add("PID", 75);
        occupiedHotkeysList.Columns.Add("TID", 75);
        occupiedHotkeysList.Columns.Add("窗口句柄", 110);
        occupiedHotkeysList.Columns.Add("获取方式", 125);
        occupiedHotkeysList.ColumnClick += OccupiedHotkeysList_ColumnClick;
        layout.Controls.Add(driverControls, 0, 0);
        layout.Controls.Add(buttonFlow, 0, 1);
        layout.Controls.Add(hotkeyScanStatusLabel, 0, 2);
        layout.Controls.Add(occupiedHotkeysList, 0, 3);
        group.Controls.Add(layout);
        return group;
    }

    private Control CreateDriverControls()
    {
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = Padding.Empty
        };
        Button loadButton = CreateSecondaryButton("加载自有驱动");
        Button unloadButton = CreateSecondaryButton("卸载自有驱动");
        loadButton.Click += LoadDriver_Click;
        unloadButton.Click += UnloadDriver_Click;
        driverStatusLabel = new Label
        {
            AutoSize = true,
            Margin = new Padding(8, 7, 0, 0)
        };
        flow.Controls.Add(loadButton);
        flow.Controls.Add(unloadButton);
        flow.Controls.Add(driverStatusLabel);
        UpdateDriverStatus();
        return flow;
    }

    private TabPage CreateShortcutDisplayPage()
    {
        var page = CreateTabPage("快捷键显示");
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(CreateToolBar(), 0, 0);
        layout.Controls.Add(CreateGrid(), 0, 1);
        page.Controls.Add(layout);
        return page;
    }

    private TabPage CreateShortcutStylePage()
    {
        var page = CreateTabPage("快捷键样式");
        page.Controls.Add(CreateOverlayStylePanel());
        return page;
    }

    private static TabPage CreateTabPage(string text)
    {
        return new TabPage
        {
            Text = text,
            BackColor = Color.FromArgb(245, 247, 250),
            Padding = Padding.Empty,
            Font = Control.DefaultFont
        };
    }

    private Control CreateOverlayStylePanel()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 12, 18, 8),
            ColumnCount = 2,
            RowCount = 1
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 39));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 61));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        backgroundColorButton = CreateColorButton(overlayStyle.GetBackgroundColor());
        backgroundColorButton.Name = "OverlayBackgroundColor";
        transparentBackgroundCheckBox = new CheckBox
        {
            AutoSize = true,
            Name = "OverlayTransparentBackground",
            Text = "透明",
            Checked = overlayStyle.TransparentBackground
        };
        textColorButton = CreateColorButton(overlayStyle.GetTextColor());
        fontSizeInput = CreateNumberInput(8, 32, (decimal)overlayStyle.FontSize, 0.5M, 1);
        opacityInput = CreateNumberInput(30, 100, (decimal)(overlayStyle.Opacity * 100), 5, 0);
        maximumWidthInput = CreateNumberInput(280, 900, overlayStyle.MaximumWidth, 20, 0);
        marginInput = CreateNumberInput(0, 120, overlayStyle.Margin, 2, 0);
        marginInput.Name = "OverlayScreenMargin";

        backgroundColorButton.Click += (_, _) => PickColor(backgroundColorButton, true);
        transparentBackgroundCheckBox.CheckedChanged += (_, _) => UpdateOverlayStyleFromControls();
        textColorButton.Click += (_, _) => PickColor(textColorButton, false);
        fontSizeInput.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();
        opacityInput.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();
        maximumWidthInput.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();
        marginInput.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();

        var settingsCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = SurfaceColor,
            Margin = new Padding(0, 0, 12, 0),
            Padding = new Padding(18, 14, 18, 14),
            AutoScroll = true
        };
        var settingsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1
        };
        settingsLayout.Controls.Add(CreateStyleSection("外观",
            ("背景模式", transparentBackgroundCheckBox),
            ("背景色", backgroundColorButton),
            ("文字色", textColorButton),
            ("字号（pt）", fontSizeInput),
            ("不透明度（%）", opacityInput)));
        settingsLayout.Controls.Add(CreateStyleSection("大小与位置",
            ("最大宽度（px）", maximumWidthInput),
            ("屏幕边距（px）", marginInput)));
        settingsCard.Controls.Add(settingsLayout);

        var previewCard = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = SurfaceColor,
            Margin = Padding.Empty,
            Padding = new Padding(18, 14, 18, 14),
            ColumnCount = 1,
            RowCount = 3
        };
        previewCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        previewCard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        previewCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        overlayPreview = new Panel
        {
            Name = "OverlayDesktopPreview",
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            BackColor = Color.FromArgb(203, 219, 238),
            AccessibleName = "快捷键提示实时预览"
        };
        overlayPreview.Paint += PaintOverlayPreview;
        overlayPreview.Resize += (_, _) => overlayPreview.Invalidate();
        previewCard.Controls.Add(CreateStyleHeading("实时预览"), 0, 0);
        previewCard.Controls.Add(overlayPreview, 0, 1);
        previewCard.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "提示显示在当前应用所在屏幕的左下角。",
            ForeColor = Color.FromArgb(71, 85, 105),
            Margin = new Padding(0, 10, 0, 0)
        }, 0, 2);

        layout.Controls.Add(settingsCard, 0, 0);
        layout.Controls.Add(previewCard, 1, 0);
        UpdateOverlayPreview();
        return layout;
    }

    private void ToggleHotkeyBox_KeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;
        if (!ShortcutKeyFormatter.TryFormat(e.KeyData, out string shortcut))
        {
            return;
        }

        if (!GlobalHotkey.TryParse(shortcut, out _))
        {
            statusLabel.Text = "全局开关热键需要包含 Ctrl、Alt 或 Shift";
            return;
        }

        updatedToggleDisplayHotkey = shortcut;
        toggleHotkeyBox.Text = shortcut;
        statusLabel.Text = $"全局开关热键已设为 {shortcut}";
    }

    private void OccupiedHotkeysList_ColumnClick(object? sender, ColumnClickEventArgs e)
    {
        if (e.Column == hotkeySortColumn)
        {
            hotkeySortDirection = hotkeySortDirection == SortOrder.Ascending
                ? SortOrder.Descending
                : SortOrder.Ascending;
        }
        else
        {
            hotkeySortColumn = e.Column;
            hotkeySortDirection = SortOrder.Ascending;
        }

        ApplyHotkeyListSort();
    }

    private void ApplyHotkeyListSort()
    {
        if (hotkeySortColumn < 0 || hotkeySortDirection == SortOrder.None)
        {
            return;
        }

        occupiedHotkeysList.ListViewItemSorter = new GlobalHotkeyListItemComparer(
            hotkeySortColumn,
            hotkeySortDirection);
        occupiedHotkeysList.Sort();
    }

    private async void ScanGlobalHotkeys_Click(object? sender, EventArgs e)
    {
        hotkeyScanButton.Enabled = false;
        driverControls.Enabled = false;
        hotkeyScanStatusLabel.Text = "正在扫描系统全局快捷键…";
        try
        {
            GlobalHotkeyScanResult result = await GlobalHotkeyScanner.ScanAsync();
            if (!IsDisposed && !Disposing)
            {
                ShowHotkeyScanResult(result);
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
            {
                hotkeyScanStatusLabel.Text = $"扫描失败：{ex.Message}";
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                hotkeyScanButton.Enabled = true;
                driverControls.Enabled = true;
            }
        }
    }

    private void ShowHotkeyScanResult(GlobalHotkeyScanResult result)
    {
        occupiedHotkeysList.BeginUpdate();
        try
        {
            occupiedHotkeysList.Items.Clear();
            foreach (GlobalHotkeyScanItem item in result.Items)
            {
                string source = item.Shortcut.Equals(
                    updatedToggleDisplayHotkey,
                    StringComparison.OrdinalIgnoreCase)
                    ? $"{item.Source}（当前设置）"
                    : item.Source;
                occupiedHotkeysList.Items.Add(new ListViewItem(new[]
                {
                    item.Shortcut,
                    item.ProcessName,
                    item.ProcessId?.ToString() ?? string.Empty,
                    item.ThreadId?.ToString() ?? string.Empty,
                    item.WindowHandle is ulong windowHandle ? $"0x{windowHandle:X16}" : string.Empty,
                    source
                }));
            }

            ApplyHotkeyListSort();
            hotkeyScanStatusLabel.Text = result.Mode == GlobalHotkeyScanMode.QuickKeyTipsDriver
                ? $"已枚举 {result.Items.Count} 个系统全局快捷键。{result.Detail}"
                : $"已探测 {result.CandidateCount} 个常用组合，发现 {result.Items.Count} 个不可用。{result.Detail}";
        }
        finally
        {
            occupiedHotkeysList.EndUpdate();
        }
    }

    private void LoadDriver_Click(object? sender, EventArgs e)
    {
        UseWaitCursor = true;
        try
        {
            bool loaded = DriverServiceManager.Load(out string message);
            UpdateDriverStatus();
            statusLabel.Text = message;
            if (!loaded && message.Equals(
                    "加载内核驱动需要以管理员身份运行 QuickKeyTips。",
                    StringComparison.Ordinal))
            {
                DialogResult restartChoice = MessageBox.Show(
                    "加载自有驱动需要管理员权限，是否以管理员身份重启 QuickKeyTips？",
                    "需要管理员权限",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (restartChoice == DialogResult.Yes)
                {
                    bool restarted = DriverServiceManager.RestartAsAdministrator(
                        out string restartMessage);
                    statusLabel.Text = restartMessage;
                    if (restarted)
                    {
                        BeginInvoke((MethodInvoker)Application.Exit);
                    }
                }
            }
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private void UnloadDriver_Click(object? sender, EventArgs e)
    {
        UseWaitCursor = true;
        try
        {
            DriverServiceManager.Unload(out string message);
            UpdateDriverStatus();
            statusLabel.Text = message;
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private void UpdateDriverStatus()
    {
        QuickKeyTipsDriverStatus status = DriverServiceManager.GetStatus();
        driverStatusLabel.Text = $"状态：{status.Description}";
        driverStatusLabel.ForeColor = status.State == QuickKeyTipsDriverState.Running
            ? Color.FromArgb(22, 101, 52)
            : Color.FromArgb(153, 27, 27);
    }

    private void ImportConfig_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "导入 QuickKeyTips 配置",
            Filter = "JSON 配置文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            QuickKeyTipsSettings imported =
                ShortcutConfigManager.LoadSettingsFromFile(dialog.FileName);
            ApplyImportedSettings(imported);
            statusLabel.Text = $"已导入 {imported.Shortcuts.Count} 个应用；点击“保存并应用”后写入当前配置。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show(
                $"配置导入失败：{ex.Message}",
                "导入失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void ApplyImportedSettings(QuickKeyTipsSettings imported)
    {
        QuickKeyTipsSettings normalized = imported.Clone();
        updatedData = new Dictionary<string, string>(
            normalized.Shortcuts,
            StringComparer.OrdinalIgnoreCase);
        updatedDisabledProcesses = new HashSet<string>(
            normalized.DisabledProcesses,
            StringComparer.OrdinalIgnoreCase);
        updatedToggleDisplayHotkey = normalized.ToggleDisplayHotkey;
        overlayStyle = normalized.OverlayStyle.Normalize();

        grid.Rows.Clear();
        LoadDataToGrid(updatedData);
        toggleHotkeyBox.Text = updatedToggleDisplayHotkey;
        occupiedHotkeysList.Items.Clear();
        hotkeyScanStatusLabel.Text = "配置已导入，请重新扫描占用情况";

        // 批量导入时，控件的变更事件不能把旧值写回正在应用的样式。
        updatingOverlayStyleControls = true;
        try
        {
            SetColorButton(backgroundColorButton, overlayStyle.GetBackgroundColor());
            SetColorButton(textColorButton, overlayStyle.GetTextColor());
            transparentBackgroundCheckBox.Checked = overlayStyle.TransparentBackground;
            fontSizeInput.Value = (decimal)overlayStyle.FontSize;
            opacityInput.Value = (decimal)(overlayStyle.Opacity * 100);
            maximumWidthInput.Value = overlayStyle.MaximumWidth;
            marginInput.Value = overlayStyle.Margin;
        }
        finally
        {
            updatingOverlayStyleControls = false;
        }

        UpdateOverlayPreview();
    }

    private void About_Click(object? sender, EventArgs e)
    {
        Version? version = typeof(ConfigForm).Assembly.GetName().Version;
        MessageBox.Show(
            $"QuickKeyTips {version?.ToString(3) ?? ""}\n\n" +
            "在活动应用左下角显示快捷键提示。\n" +
            "支持全局启停、进程级开关、样式配置和系统热键占用扫描。",
            "关于 QuickKeyTips",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private static TableLayoutPanel CreateStyleSection(string heading, params (string Label, Control Input)[] rows)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = rows.Length + 1,
            Margin = new Padding(0, 0, 0, 12)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Label title = CreateStyleHeading(heading);
        panel.Controls.Add(title, 0, 0);
        panel.SetColumnSpan(title, 2);

        for (int index = 0; index < rows.Length; index++)
        {
            (string label, Control input) = rows[index];
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            panel.Controls.Add(new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = Padding.Empty,
                Text = label,
                ForeColor = Color.FromArgb(51, 65, 85)
            }, 0, index + 1);
            input.AccessibleName = label;
            input.Anchor = AnchorStyles.Right;
            input.Margin = Padding.Empty;
            panel.Controls.Add(input, 1, index + 1);
        }

        return panel;
    }

    private static Label CreateStyleHeading(string title)
    {
        return new Label
        {
            AutoSize = true,
            Text = title,
            ForeColor = HeaderColor,
            Font = SystemFonts.CaptionFont,
            Margin = new Padding(0, 0, 0, 10)
        };
    }

    private static Button CreateColorButton(Color color)
    {
        var button = new Button
        {
            FlatStyle = FlatStyle.Flat,
            Size = new Size(84, 28),
            Tag = color
        };
        SetColorButton(button, color);
        return button;
    }

    private static NumericUpDown CreateNumberInput(
        decimal minimum,
        decimal maximum,
        decimal value,
        decimal increment,
        int decimalPlaces)
    {
        return new NumericUpDown
        {
            Minimum = minimum,
            Maximum = maximum,
            Value = Math.Clamp(value, minimum, maximum),
            Increment = increment,
            DecimalPlaces = decimalPlaces,
            Width = 78,
            TextAlign = HorizontalAlignment.Right
        };
    }

    private void PickColor(Button button, bool isBackground)
    {
        using var dialog = new ColorDialog
        {
            Color = button.Tag is Color color ? color : Color.White,
            FullOpen = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        SetColorButton(button, dialog.Color);
        if (isBackground)
        {
            overlayStyle.BackgroundColor = OverlayStyleSettings.ToHex(dialog.Color);
        }
        else
        {
            overlayStyle.TextColor = OverlayStyleSettings.ToHex(dialog.Color);
        }

        UpdateOverlayPreview();
    }

    private static void SetColorButton(Button button, Color color)
    {
        button.Tag = color;
        button.BackColor = color;
        button.Text = OverlayStyleSettings.ToHex(color);
        int brightness = (color.R * 299) + (color.G * 587) + (color.B * 114);
        button.ForeColor = brightness > 150000 ? Color.Black : Color.White;
        button.FlatAppearance.BorderColor = Color.FromArgb(148, 163, 184);
    }

    private void UpdateOverlayStyleFromControls()
    {
        if (updatingOverlayStyleControls)
        {
            return;
        }

        overlayStyle.TransparentBackground = transparentBackgroundCheckBox.Checked;
        overlayStyle.FontSize = (float)fontSizeInput.Value;
        overlayStyle.Opacity = (double)opacityInput.Value / 100;
        overlayStyle.MaximumWidth = (int)maximumWidthInput.Value;
        overlayStyle.Margin = (int)marginInput.Value;
        overlayStyle = overlayStyle.Normalize();
        UpdateOverlayPreview();
    }

    private void UpdateOverlayPreview()
    {
        backgroundColorButton.Enabled = !overlayStyle.TransparentBackground;
        if (overlayPreviewFont?.SizeInPoints != overlayStyle.FontSize)
        {
            overlayPreviewFont?.Dispose();
            overlayPreviewFont = new Font(Control.DefaultFont.FontFamily, overlayStyle.FontSize);
        }

        overlayPreview.Invalidate();
    }

    private void PaintOverlayPreview(object? sender, PaintEventArgs e)
    {
        Rectangle desktop = overlayPreview.ClientRectangle;
        if (desktop.Width < 40 || desktop.Height < 40 || overlayPreviewFont is null)
        {
            return;
        }

        Graphics graphics = e.Graphics;
        using var desktopBrush = new LinearGradientBrush(desktop,
            Color.FromArgb(202, 220, 241), Color.FromArgb(77, 108, 151), LinearGradientMode.Vertical);
        graphics.FillRectangle(desktopBrush, desktop);
        var appWindow = new Rectangle(desktop.Width / 5, desktop.Height / 7,
            desktop.Width * 7 / 10, desktop.Height * 5 / 8);
        int titleHeight = Math.Min(appWindow.Height, ScaleLogicalPixels(32));
        using var windowBrush = new SolidBrush(Color.FromArgb(247, 250, 253));
        using var titleBrush = new SolidBrush(Color.FromArgb(231, 239, 249));
        graphics.FillRectangle(windowBrush, appWindow);
        var titleBar = new Rectangle(appWindow.X, appWindow.Y, appWindow.Width, titleHeight);
        graphics.FillRectangle(titleBrush, titleBar);
        titleBar.Inflate(-ScaleLogicalPixels(10), 0);
        TextRenderer.DrawText(graphics, "记事本", Control.DefaultFont, titleBar, HeaderColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // 缩放屏幕尺寸参数，保持提示锚定在预览工作区的左下角。
        float scale = Math.Min(1F, Math.Min(desktop.Width / 760F, desktop.Height / 410F));
        int inset = ScaleLogicalPixels(8) + (int)Math.Round(overlayStyle.Margin * scale);
        int padding = ScaleLogicalPixels(10);
        int innerWidth = Math.Min((int)(overlayStyle.MaximumWidth * scale), desktop.Width - 2 * (inset + padding));
        int innerHeight = desktop.Height - 2 * (inset + padding);
        if (innerWidth < 1 || innerHeight < 1)
        {
            return;
        }

        const string sample = "Ctrl+S   保存\nCtrl+O   打开文件\nCtrl+Shift+S   将当前文档另存为新文件";
        SizeF textSize = graphics.MeasureString(sample, overlayPreviewFont, innerWidth);
        int textWidth = Math.Clamp((int)Math.Ceiling(textSize.Width), 1, innerWidth);
        int textHeight = Math.Clamp((int)Math.Ceiling(textSize.Height), 1, innerHeight);
        var tooltip = new Rectangle(inset, desktop.Bottom - inset - textHeight - 2 * padding,
            textWidth + 2 * padding, textHeight + 2 * padding);
        int alpha = (int)Math.Round(overlayStyle.Opacity * 255);
        if (!overlayStyle.TransparentBackground)
        {
            using var backgroundBrush = new SolidBrush(Color.FromArgb(alpha, overlayStyle.GetBackgroundColor()));
            graphics.FillRectangle(backgroundBrush, tooltip);
        }

        tooltip.Inflate(-padding, -padding);
        using var textBrush = new SolidBrush(Color.FromArgb(alpha, overlayStyle.GetTextColor()));
        graphics.DrawString(sample, overlayPreviewFont, textBrush, tooltip);
    }

    private int ScaleLogicalPixels(int pixels) => (int)Math.Round(pixels * DeviceDpi / 96F);

    private Control CreateToolBar()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(245, 247, 250),
            Padding = new Padding(18, 8, 18, 5),
            ColumnCount = 2,
            RowCount = 1
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var actionFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = Padding.Empty
        };
        Button addButton = CreateSecondaryButton("＋ 新增应用");
        Button browseProcessesButton = CreateSecondaryButton("从运行中选择");
        Button deleteButton = CreateSecondaryButton("删除选中");
        addButton.Click += AddRow_Click;
        browseProcessesButton.Click += BrowseProcesses_Click;
        deleteButton.Click += DeleteSelectedRows_Click;
        actionFlow.Controls.Add(addButton);
        actionFlow.Controls.Add(browseProcessesButton);
        actionFlow.Controls.Add(deleteButton);

        var searchFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty
        };
        searchFlow.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "输入方式",
            ForeColor = Color.FromArgb(71, 85, 105),
            Margin = new Padding(0, 7, 7, 0)
        });
        inputModeBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 108
        };
        inputModeBox.Items.AddRange(new object[] { "手动输入", "按键录入" });
        inputModeBox.SelectedIndex = 0;
        inputModeBox.SelectedIndexChanged += InputModeBox_SelectedIndexChanged;
        searchFlow.Controls.Add(inputModeBox);
        searchFlow.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "查找",
            ForeColor = Color.FromArgb(71, 85, 105),
            Margin = new Padding(0, 7, 7, 0)
        });
        searchBox = new TextBox { Width = 180, PlaceholderText = "进程名或快捷键" };
        searchBox.TextChanged += SearchBox_TextChanged;
        searchFlow.Controls.Add(searchBox);

        layout.Controls.Add(actionFlow, 0, 0);
        layout.Controls.Add(searchFlow, 1, 0);
        return layout;
    }

    private Control CreateGrid()
    {
        grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(18, 0, 18, 0),
            BackgroundColor = SurfaceColor,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            AllowUserToResizeRows = true,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = true,
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            EnableHeadersVisualStyles = false
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(226, 232, 240);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
        grid.ColumnHeadersDefaultCellStyle.Font = new Font(Control.DefaultFont, FontStyle.Bold);
        grid.ColumnHeadersHeight = 38;
        grid.DefaultCellStyle.Padding = new Padding(6);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
        grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);
        grid.RowTemplate.MinimumHeight = 42;

        var processColumn = new DataGridViewTextBoxColumn
        {
            Name = "Process",
            HeaderText = "应用进程名",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            FillWeight = 34
        };
        var shortcutsColumn = new DataGridViewTextBoxColumn
        {
            Name = "Shortcuts",
            HeaderText = "快捷键说明（支持换行）",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            FillWeight = 66
        };
        shortcutsColumn.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        var enabledColumn = new DataGridViewCheckBoxColumn
        {
            Name = "Enabled",
            HeaderText = "显示",
            Width = 68,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            TrueValue = true,
            FalseValue = false
        };
        enabledColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.Columns.Add(processColumn);
        grid.Columns.Add(shortcutsColumn);
        grid.Columns.Add(enabledColumn);
        grid.RowsAdded += (_, _) => UpdateStatus();
        grid.RowsRemoved += (_, _) => UpdateStatus();
        grid.EditingControlShowing += Grid_EditingControlShowing;
        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.IsCurrentCellDirty && grid.CurrentCell?.ColumnIndex == 2)
            {
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        };
        return grid;
    }

    private void Grid_EditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
    {
        if (e.Control is TextBox editingBox)
        {
            ConfigureTipsEditingBox(editingBox);
            editingBox.KeyDown -= TipsEditingBox_KeyDown;
            editingBox.KeyDown += TipsEditingBox_KeyDown;
        }
    }

    private bool IsCaptureMode => inputModeBox.SelectedIndex == 1;

    private void InputModeBox_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (grid?.EditingControl is TextBox editingBox && grid.CurrentCell?.ColumnIndex == 1)
        {
            ConfigureTipsEditingBox(editingBox);
        }

        UpdateStatus();
    }

    private void ConfigureTipsEditingBox(TextBox editingBox)
    {
        bool isTipsColumn = grid.CurrentCell?.ColumnIndex == 1;
        bool isCaptureMode = isTipsColumn && IsCaptureMode;
        editingBox.Multiline = isTipsColumn && !isCaptureMode;
        editingBox.AcceptsReturn = isTipsColumn && !isCaptureMode;
        editingBox.ShortcutsEnabled = !isCaptureMode;
    }

    private void TipsEditingBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsCaptureMode || grid.CurrentCell?.ColumnIndex != 1 || sender is not TextBox editingBox)
        {
            return;
        }

        e.SuppressKeyPress = true;
        e.Handled = true;
        if (!ShortcutKeyFormatter.TryFormat(e.KeyData, out string shortcut))
        {
            return;
        }

        string existingText = editingBox.Text.TrimEnd();
        string lastLine = existingText
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
            .LastOrDefault() ?? string.Empty;
        if (!lastLine.Equals(shortcut, StringComparison.OrdinalIgnoreCase))
        {
            editingBox.Text = existingText.Length == 0
                ? shortcut
                : existingText + Environment.NewLine + shortcut;
        }

        editingBox.SelectionStart = editingBox.TextLength;
        editingBox.SelectionLength = 0;
        statusLabel.Text = $"已录入 {shortcut} · 切换到“手动输入”可补充说明";
    }

    private Control CreateFooter()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = SurfaceColor,
            Padding = new Padding(18, 12, 18, 10),
            ColumnCount = 2,
            RowCount = 1
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        statusLabel = new Label
        {
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = Color.FromArgb(71, 85, 105)
        };
        var buttonFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty
        };
        var cancelButton = CreateSecondaryButton("取消");
        cancelButton.DialogResult = DialogResult.Cancel;
        saveButton = CreatePrimaryButton("保存并应用");
        saveButton.Click += SaveButton_Click;
        buttonFlow.Controls.Add(cancelButton);
        buttonFlow.Controls.Add(saveButton);

        layout.Controls.Add(statusLabel, 0, 0);
        layout.Controls.Add(buttonFlow, 1, 0);
        CancelButton = cancelButton;
        return layout;
    }

    private static Button CreateSecondaryButton(string text)
    {
        return new Button
        {
            AutoSize = true,
            MinimumSize = new Size(92, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = SurfaceColor,
            ForeColor = Color.FromArgb(51, 65, 85),
            Text = text,
            Padding = new Padding(8, 2, 8, 2),
            Margin = new Padding(0, 0, 8, 0)
        };
    }

    private static Button CreatePrimaryButton(string text)
    {
        var button = CreateSecondaryButton(text);
        button.BackColor = AccentColor;
        button.ForeColor = Color.White;
        button.FlatAppearance.BorderColor = AccentColor;
        return button;
    }

    private void LoadDataToGrid(Dictionary<string, string> data)
    {
        foreach ((string processName, string tips) in data.OrderBy(pair => pair.Key))
        {
            bool enabled = !updatedDisabledProcesses.Contains(processName);
            grid.Rows.Add(processName, tips, enabled);
        }
    }

    private void AddRow_Click(object? sender, EventArgs e)
    {
        int rowIndex = grid.Rows.Add(string.Empty, string.Empty, true);
        grid.CurrentCell = grid.Rows[rowIndex].Cells[0];
        grid.BeginEdit(true);
    }

    private void BrowseProcesses_Click(object? sender, EventArgs e)
    {
        using var picker = new ProcessPickerForm();
        if (picker.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var existingNames = grid.Rows
            .Cast<DataGridViewRow>()
            .Where(row => !row.IsNewRow)
            .Select(row => row.Cells[0].Value?.ToString())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => ShortcutConfigManager.NormalizeProcessName(name!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int addedCount = 0;
        int firstAddedRowIndex = -1;
        foreach (string processName in picker.SelectedProcessNames)
        {
            if (!existingNames.Add(processName))
            {
                continue;
            }

            int rowIndex = grid.Rows.Add(processName, string.Empty, true);
            firstAddedRowIndex = firstAddedRowIndex < 0 ? rowIndex : firstAddedRowIndex;
            addedCount++;
        }

        if (firstAddedRowIndex >= 0)
        {
            grid.CurrentCell = grid.Rows[firstAddedRowIndex].Cells[1];
            grid.Rows[firstAddedRowIndex].Selected = true;
            grid.BeginEdit(true);
        }

        int skippedCount = picker.SelectedProcessNames.Count - addedCount;
        statusLabel.Text = skippedCount > 0
            ? $"已添加 {addedCount} 个进程，跳过 {skippedCount} 个已有进程"
            : $"已添加 {addedCount} 个进程，请填写快捷键说明";
    }

    private void DeleteSelectedRows_Click(object? sender, EventArgs e)
    {
        DataGridViewRow[] rows = grid.SelectedRows
            .Cast<DataGridViewRow>()
            .Where(row => !row.IsNewRow)
            .ToArray();
        foreach (DataGridViewRow row in rows)
        {
            grid.Rows.Remove(row);
        }
    }

    private void SearchBox_TextChanged(object? sender, EventArgs e)
    {
        string keyword = searchBox.Text.Trim();
        if (keyword.Length == 0)
        {
            return;
        }

        DataGridViewRow? match = grid.Rows
            .Cast<DataGridViewRow>()
            .FirstOrDefault(row =>
                !row.IsNewRow &&
                row.Cells.Cast<DataGridViewCell>().Any(cell =>
                    cell.Value?.ToString()?.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true));
        if (match is not null)
        {
            grid.ClearSelection();
            match.Selected = true;
            grid.CurrentCell = match.Cells[0];
            grid.FirstDisplayedScrollingRowIndex = match.Index;
        }
    }

    private void SaveButton_Click(object? sender, EventArgs e)
    {
        grid.EndEdit();
        if (!TryCollectData(
            out Dictionary<string, string> data,
            out HashSet<string> disabledProcesses,
            out string errorMessage))
        {
            MessageBox.Show(errorMessage, "请检查配置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        updatedData = data;
        updatedDisabledProcesses = disabledProcesses;
        DialogResult = DialogResult.OK;
        Close();
    }

    private bool TryCollectData(
        out Dictionary<string, string> data,
        out HashSet<string> disabledProcesses,
        out string errorMessage)
    {
        data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        disabledProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DataGridViewRow row in grid.Rows)
        {
            row.ErrorText = string.Empty;
            if (row.IsNewRow)
            {
                continue;
            }

            string processName = row.Cells[0].Value?.ToString()?.Trim() ?? string.Empty;
            string tips = row.Cells[1].Value?.ToString()?.Trim() ?? string.Empty;
            if (processName.Length == 0 && tips.Length == 0)
            {
                continue;
            }

            if (processName.Length == 0)
            {
                row.ErrorText = "应用进程名不能为空。";
                errorMessage = $"第 {row.Index + 1} 行缺少应用进程名。";
                return false;
            }

            if (tips.Length == 0)
            {
                row.ErrorText = "快捷键说明不能为空。";
                errorMessage = $"第 {row.Index + 1} 行缺少快捷键说明。";
                return false;
            }

            string normalizedName = ShortcutConfigManager.NormalizeProcessName(processName);
            if (!data.TryAdd(normalizedName, tips))
            {
                row.ErrorText = "应用进程名重复。";
                errorMessage = $"进程名“{normalizedName}”重复，请合并后再保存。";
                return false;
            }

            bool enabled = row.Cells[2].Value is not false;
            if (!enabled)
            {
                disabledProcesses.Add(normalizedName);
            }
        }

        errorMessage = string.Empty;
        return true;
    }

    private void UpdateStatus()
    {
        if (statusLabel is null || grid is null)
        {
            return;
        }

        int count = grid.Rows.Cast<DataGridViewRow>().Count(row => !row.IsNewRow);
        string inputHint = IsCaptureMode
            ? "按键录入：在快捷键单元格中直接按组合键"
            : "手动输入：可编辑完整快捷键说明";
        statusLabel.Text = $"共 {count} 个应用 · {inputHint}";
    }

    private void OpenConfigDirectory_Click(object? sender, EventArgs e)
    {
        try
        {
            string directory = Path.GetDirectoryName(configPath)!;
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo { FileName = directory, UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show($"无法打开配置目录：{ex.Message}", "打开失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    public Dictionary<string, string> GetUpdatedData()
    {
        return new Dictionary<string, string>(updatedData, StringComparer.OrdinalIgnoreCase);
    }

    public OverlayStyleSettings GetUpdatedOverlayStyle()
    {
        UpdateOverlayStyleFromControls();
        return overlayStyle.Clone();
    }

    public HashSet<string> GetUpdatedDisabledProcesses()
    {
        return new HashSet<string>(updatedDisabledProcesses, StringComparer.OrdinalIgnoreCase);
    }

    public string GetUpdatedToggleDisplayHotkey()
    {
        return updatedToggleDisplayHotkey;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            overlayPreviewFont?.Dispose();
        }

        base.Dispose(disposing);
    }
}
