using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Ui = AntdUI;

namespace QuickKeyTips;

public partial class ConfigForm : Form
{
    private static readonly Color AccentColor = Color.FromArgb(22, 119, 255);
    private static readonly Color HeaderColor = Color.FromArgb(30, 41, 59);
    private static readonly Color SurfaceColor = Color.White;

    private readonly string configPath;
    private readonly Func<QuickKeyTipsSettings, bool> commitSettings;
    private QuickKeyTipsSettings savedSettings;
    private static readonly string[] PositionNames = { "左上角", "左下角", "右上角", "右下角" };
    private Dictionary<string, string> updatedData;
    private HashSet<string> updatedDisabledProcesses;
    private string updatedToggleDisplayHotkey;
    private OverlayStyleSettings overlayStyle;
    private Ui.Segmented overlayStyleTypeInput = null!;
    private Label statusLabel = null!;
    private Ui.Button saveButton = null!;
    private Ui.Tabs settingsTabs = null!;
    private readonly List<Bitmap> pageIcons = new();
    private Ui.ColorPicker backgroundColorButton = null!;
    private Ui.Switch transparentBackgroundCheckBox = null!;
    private Ui.ColorPicker textColorButton = null!;
    private Ui.InputNumber fontSizeInput = null!;
    private Ui.Select overlayFontInput = null!;
    private readonly List<string> overlayFontNames = new();
    private Ui.InputNumber opacityInput = null!;
    private Ui.InputNumber maximumWidthInput = null!;
    private Ui.InputNumber marginInput = null!;
    private Ui.Select overlayPositionInput = null!;
    private Ui.Tag previewPositionTag = null!;
    private Ui.Slider maximumWidthSlider = null!;
    private Ui.Slider marginSlider = null!;
    private Ui.Slider opacitySlider = null!;
    private Panel overlayPreview = null!;
    private bool updatingOverlayStyleControls;

    public ConfigForm(
        Dictionary<string, string> data,
        string configPath,
        OverlayStyleSettings? overlayStyle = null,
        IEnumerable<string>? disabledProcesses = null,
        string? toggleDisplayHotkey = null)
        : this(new QuickKeyTipsSettings
        {
            Shortcuts = data,
            DisabledProcesses = new HashSet<string>(disabledProcesses ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase),
            ToggleDisplayHotkey = toggleDisplayHotkey ?? QuickKeyTipsSettings.DefaultToggleDisplayHotkey,
            OverlayStyle = overlayStyle ?? new OverlayStyleSettings()
        }, configPath)
    {
    }

    internal ConfigForm(QuickKeyTipsSettings settings, string configPath, Func<QuickKeyTipsSettings, bool>? commitSettings = null)
    {
        this.configPath = configPath;
        savedSettings = settings.Clone();
        savedSettings.ToggleDisplayHotkey = GlobalHotkey.TryParse(settings.ToggleDisplayHotkey, out _)
            ? settings.ToggleDisplayHotkey.Trim()
            : QuickKeyTipsSettings.DefaultToggleDisplayHotkey;
        savedSettings.OverlayStyle = settings.OverlayStyle.Normalize();
        this.commitSettings = commitSettings ?? SaveToConfigPath;
        QuickKeyTipsSettings draft = savedSettings.Clone();
        updatedData = draft.Shortcuts;
        updatedDisabledProcesses = draft.DisabledProcesses;
        updatedToggleDisplayHotkey = draft.ToggleDisplayHotkey;
        overlayStyle = draft.OverlayStyle;
        CreateControls();
        LoadApplications();
    }

    private bool SaveToConfigPath(QuickKeyTipsSettings settings)
    {
        ShortcutConfigManager.SaveSettingsToFile(configPath, settings);
        return true;
    }

    private void CreateControls()
    {
        Text = "QuickKeyTips 配置中心";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(930, 650);
        Size = new Size(1190, 760);
        BackColor = PageColor;
        AutoScaleMode = AutoScaleMode.Dpi;
        Icon = AppIconProvider.ApplicationIcon;

        var rootLayout = CreateRows(47, -1, 57);
        MenuStrip menuStrip = CreateMenuStrip();
        var header = CreateColumns(73);
        header.Padding = new Padding(20, 0, 10, 0);
        header.BackColor = Color.White;
        var brand = CreateActionRow();
        brand.Padding = new Padding(0, 5, 0, 0);
        Bitmap brandBitmap = AppIconProvider.ApplicationIcon.ToBitmap();
        var brandMark = new PictureBox
        {
            Image = brandBitmap, SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(33, 33), Margin = new Padding(0, 2, 9, 0)
        };
        brandMark.Disposed += (_, _) => brandBitmap.Dispose();
        Label brandLabel = CreateUiLabel("QuickKeyTips   /   配置中心", headingFont);
        brandLabel.Dock = DockStyle.None;
        brandLabel.Size = new Size(224, 36);
        brand.Controls.Add(brandMark);
        brand.Controls.Add(brandLabel);
        header.Controls.Add(brand, 0, 0);
        header.Controls.Add(menuStrip, 1, 0);
        rootLayout.Controls.Add(header, 0, 0);
        settingsTabs = new Ui.Tabs
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            BackColor = SurfaceColor,
            Font = headingFont,
            Gap = 16,
            Style = new Ui.Tabs.StyleLine { Padding = 12, Radius = 2, Back = CardBorder }
        };
        AddSettingsTab(CreateGlobalHotkeyPage());
        AddSettingsTab(CreateShortcutDisplayPage());
        AddSettingsTab(CreatePage("快捷键样式", "自定义屏幕提示的文字、外观和位置。", CreateOverlayStylePanel()));
        rootLayout.Controls.Add(settingsTabs, 0, 1);
        rootLayout.Controls.Add(CreateFooter(), 0, 2);
        Controls.Add(rootLayout);

        MainMenuStrip = menuStrip;
        AcceptButton = saveButton;
    }

    private MenuStrip CreateMenuStrip()
    {
        var menuStrip = new MenuStrip
        {
            Dock = DockStyle.Right,
            BackColor = Color.White,
            Font = SystemFonts.MessageBoxFont,
            LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow,
            Margin = Padding.Empty
        };
        var fileMenu = new ToolStripMenuItem("文件(&F)");
        fileMenu.DropDownItems.Add("导入配置(&I)…", null, ImportConfig_Click);
        fileMenu.DropDownItems.Add("导出配置(&E)…", null, ExportConfig_Click);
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

    private Control CreateOverlayStylePanel()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        overlayStyleTypeInput = new Ui.Segmented
        {
            Name = "OverlayStyleType",
            Size = new Size(174, 34),
            BackColor = PageColor,
            BackActive = Color.White,
            ForeActive = AccentColor,
            Full = true,
            Radius = 7
        };
        overlayStyleTypeInput.Items.Add(new Ui.SegmentedItem { Text = "紧凑样式" });
        overlayStyleTypeInput.Items.Add(new Ui.SegmentedItem { Text = "键帽样式" });
        overlayStyleTypeInput.SelectIndex = (int)overlayStyle.StyleType;
        overlayStyleTypeInput.SelectIndexChanged += (_, _) => UpdateOverlayStyleFromControls();
        backgroundColorButton = CreateColorButton(overlayStyle.GetBackgroundColor());
        backgroundColorButton.Name = "OverlayBackgroundColor";
        transparentBackgroundCheckBox = new Ui.Switch
        {
            Name = "OverlayTransparentBackground",
            Width = 42,
            Height = 25,
            Checked = overlayStyle.TransparentBackground
        };
        textColorButton = CreateColorButton(overlayStyle.GetTextColor());
        textColorButton.Name = "OverlayTextColor";
        overlayFontInput = CreateOverlayFontInput();
        fontSizeInput = CreateNumberInput(8, 32, (decimal)overlayStyle.FontSize, 0.5M, 1);
        opacityInput = CreateNumberInput(30, 100, (decimal)(overlayStyle.Opacity * 100), 5, 0);
        maximumWidthInput = CreateNumberInput(280, 900, overlayStyle.MaximumWidth, 20, 0);
        marginInput = CreateNumberInput(0, 120, overlayStyle.Margin, 2, 0);
        maximumWidthInput.Name = "OverlayMaximumWidth";
        marginInput.Name = "OverlayScreenMargin";
        overlayPositionInput = new Ui.Select
        {
            Name = "OverlayPosition", Size = new Size(174, 36), Radius = 7, List = true, WheelModifyEnabled = false
        };
        foreach (string name in PositionNames)
        {
            overlayPositionInput.Items.Add(name);
        }

        overlayPositionInput.SelectedIndex = (int)overlayStyle.Position;
        overlayPositionInput.SelectedIndexChanged += (_, _) => UpdateOverlayStyleFromControls();
        fontSizeInput.SuffixText = "pt";
        opacityInput.SuffixText = "%";
        maximumWidthInput.SuffixText = "px";
        marginInput.SuffixText = "px";
        Control opacityControls = CreateSliderInput(opacityInput, "OverlayOpacitySlider", "不透明度", out opacitySlider);
        Control widthControls = CreateSliderInput(maximumWidthInput, "OverlayMaximumWidthSlider", "最大宽度", out maximumWidthSlider);
        Control marginControls = CreateSliderInput(marginInput, "OverlayScreenMarginSlider", "屏幕边距", out marginSlider);

        backgroundColorButton.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();
        transparentBackgroundCheckBox.CheckedChanged += (_, _) => UpdateOverlayStyleFromControls();
        textColorButton.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();
        fontSizeInput.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();
        overlayFontInput.SelectedIndexChanged += (_, _) => UpdateOverlayStyleFromControls();
        opacityInput.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();
        maximumWidthInput.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();
        marginInput.ValueChanged += (_, _) => UpdateOverlayStyleFromControls();

        var settingsCard = new Panel
        {
            Dock = DockStyle.Fill,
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
            ("样式类型", overlayStyleTypeInput),
            ("透明背景", transparentBackgroundCheckBox),
            ("背景色", backgroundColorButton),
            ("文字色", textColorButton),
            ("字体", overlayFontInput),
            ("字号", fontSizeInput),
            ("不透明度", opacityControls)));
        settingsLayout.Controls.Add(CreateStyleSection("大小与位置",
            ("最大宽度", widthControls),
            ("屏幕边距", marginControls),
            ("位置", overlayPositionInput)));
        settingsCard.Controls.Add(settingsLayout);

        var previewCard = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = SurfaceColor,
            Margin = Padding.Empty,
            ColumnCount = 1,
            RowCount = 2
        };
        previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
        previewCard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        overlayPreview = new Panel
        {
            Name = "OverlayDesktopPreview",
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            BackColor = SurfaceColor,
            AccessibleName = "快捷键提示实时预览"
        };
        overlayPreview.Paint += PaintOverlayPreview;
        overlayPreview.Resize += (_, _) => overlayPreview.Invalidate();
        previewPositionTag = new Ui.Tag
        {
            Type = Ui.TTypeMini.Primary, BorderWidth = 0
        };
        previewCard.Controls.Add(CreateTaggedHeading("实时预览", previewPositionTag, 86, rightAligned: true), 0, 0);
        previewCard.Controls.Add(overlayPreview, 0, 1);

        layout.Controls.Add(CreateCard(settingsCard, new Padding(0, 0, 6, 0)), 0, 0);
        layout.Controls.Add(CreateCard(previewCard, new Padding(6, 0, 0, 0)), 1, 0);
        UpdateOverlayPreview();
        return layout;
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
        bool running = status.State == QuickKeyTipsDriverState.Running;
        driverStatusLabel.Text = status.Description;
        driverStateTag.Text = running ? "运行中" : "未运行";
        driverStateTag.Type = running ? Ui.TTypeMini.Success : Ui.TTypeMini.Default;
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
        LoadEditableSettings(imported);
        scannedHotkeys = Array.Empty<GlobalHotkeyScanItem>();
        occupiedHotkeysTable.DataSource = Array.Empty<GlobalHotkeyScanItem>();
        scanSourceTag.Visible = false;
        hotkeyScanStatusLabel.Text = "配置已导入，请重新扫描占用情况";
    }

    private void LoadEditableSettings(QuickKeyTipsSettings source)
    {
        QuickKeyTipsSettings normalized = source.Clone();
        updatedData = normalized.Shortcuts;
        updatedDisabledProcesses = normalized.DisabledProcesses;
        updatedToggleDisplayHotkey = normalized.ToggleDisplayHotkey;
        overlayStyle = normalized.OverlayStyle.Normalize();
        LoadApplications();
        toggleHotkeyBox.Text = updatedToggleDisplayHotkey;

        // 批量重设控件时，避免中间状态回写覆盖完整设置。
        updatingOverlayStyleControls = true;
        try
        {
            overlayStyleTypeInput.SelectIndex = (int)overlayStyle.StyleType;
            backgroundColorButton.Value = overlayStyle.GetBackgroundColor();
            textColorButton.Value = overlayStyle.GetTextColor();
            transparentBackgroundCheckBox.Checked = overlayStyle.TransparentBackground;
            SelectOverlayFont(overlayStyle.FontFamilyName);
            fontSizeInput.Value = (decimal)overlayStyle.FontSize;
            opacityInput.Value = (decimal)(overlayStyle.Opacity * 100);
            maximumWidthInput.Value = overlayStyle.MaximumWidth;
            marginInput.Value = overlayStyle.Margin;
            overlayPositionInput.SelectedIndex = (int)overlayStyle.Position;
            SyncStyleSliders();
        }
        finally
        {
            updatingOverlayStyleControls = false;
        }

        UpdateOverlayPreview();
    }

    private void ExportConfig_Click(object? sender, EventArgs e)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "导出已保存的配置",
            Filter = "JSON 配置文件 (*.json)|*.json",
            DefaultExt = "json",
            FileName = "QuickKeyTips-settings.json",
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            if (string.Equals(Path.GetFullPath(dialog.FileName), Path.GetFullPath(configPath), StringComparison.OrdinalIgnoreCase))
            {
                statusLabel.Text = "请选择其他导出路径。";
                return;
            }

            ExportSavedSettings(dialog.FileName);
            statusLabel.Text = "已导出上次保存的配置。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"无法导出配置：{ex.Message}", "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    internal void ExportSavedSettings(string path) => ShortcutConfigManager.SaveSettingsToFile(path, savedSettings);

    private void About_Click(object? sender, EventArgs e)
    {
        Version? version = typeof(ConfigForm).Assembly.GetName().Version;
        MessageBox.Show(
            $"QuickKeyTips {version?.ToString(3) ?? ""}\n\n" +
            "在活动应用所在显示器的指定角落显示快捷键提示。\n" +
            "支持全局启停、进程级开关、样式配置和系统热键占用扫描。",
            "关于 QuickKeyTips",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private TableLayoutPanel CreateStyleSection(string heading, params (string Label, Control Input)[] rows)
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
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 41));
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

    private Label CreateStyleHeading(string title)
    {
        return new Label
        {
            AutoSize = true,
            Text = title,
            ForeColor = HeaderColor,
            Font = headingFont,
            Margin = new Padding(0, 0, 0, 10)
        };
    }

    private static Ui.ColorPicker CreateColorButton(Color color)
    {
        return new Ui.ColorPicker
        {
            Size = new Size(132, 36),
            Radius = 7,
            ShowText = true,
            Value = color
        };
    }

    private Ui.Select CreateOverlayFontInput()
    {
        var selector = new Ui.Select
        {
            Name = "OverlayFontFamily",
            AccessibleDescription = "下拉列表关闭且字体框获得焦点时，可用滚轮切换字体。",
            Size = new Size(174, 36),
            Radius = 7,
            List = true,
            ListAutoWidth = true,
            MaxCount = 10,
            WheelModifyEnabled = false
        };
        void UpdateWheelBehavior() => selector.WheelModifyEnabled = selector.Focused && !selector.ExpandDrop;
        selector.GotFocus += (_, _) => UpdateWheelBehavior();
        selector.LostFocus += (_, _) => UpdateWheelBehavior();
        selector.ExpandDropChanged += (_, _) => UpdateWheelBehavior();
        selector.Items.Add("系统默认");
        overlayFontNames.Add(string.Empty);
        using var installed = new InstalledFontCollection();
        var families = new List<string>();
        foreach (FontFamily family in installed.Families)
        {
            using (family)
            {
                if (family.IsStyleAvailable(FontStyle.Regular) && !family.Name.StartsWith('@'))
                {
                    families.Add(family.Name);
                }
            }
        }

        families.Sort(StringComparer.CurrentCultureIgnoreCase);
        foreach (string family in families)
        {
            overlayFontNames.Add(family);
            selector.Items.Add(family);
        }

        SelectOverlayFont(selector, overlayStyle.FontFamilyName);
        return selector;
    }

    private void SelectOverlayFont(string fontName) => SelectOverlayFont(overlayFontInput, fontName);

    private void SelectOverlayFont(Ui.Select selector, string fontName)
    {
        int index = overlayFontNames.FindIndex(name => string.Equals(name, fontName, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            index = overlayFontNames.Count;
            overlayFontNames.Add(fontName);
            selector.Items.Add(fontName);
        }

        selector.SelectedIndex = index;
    }

    private static Ui.InputNumber CreateNumberInput(
        decimal minimum,
        decimal maximum,
        decimal value,
        decimal increment,
        int decimalPlaces)
    {
        return new Ui.InputNumber
        {
            Minimum = minimum,
            Maximum = maximum,
            Value = Math.Clamp(value, minimum, maximum),
            Increment = increment,
            DecimalPlaces = decimalPlaces,
            Width = 99,
            Height = 36,
            Radius = 7
        };
    }

    private void UpdateOverlayStyleFromControls()
    {
        if (updatingOverlayStyleControls)
        {
            return;
        }

        overlayStyle.StyleType = overlayStyleTypeInput.SelectIndex == 1 ? OverlayStyleType.Keycaps : OverlayStyleType.Compact;
        overlayStyle.TransparentBackground = transparentBackgroundCheckBox.Checked;
        overlayStyle.BackgroundColor = OverlayStyleSettings.ToHex(backgroundColorButton.Value);
        overlayStyle.TextColor = OverlayStyleSettings.ToHex(textColorButton.Value);
        overlayStyle.FontFamilyName = overlayFontInput.SelectedIndex >= 0 ? overlayFontNames[overlayFontInput.SelectedIndex] : string.Empty;
        overlayStyle.FontSize = (float)fontSizeInput.Value;
        overlayStyle.Opacity = (double)opacityInput.Value / 100;
        overlayStyle.MaximumWidth = (int)maximumWidthInput.Value;
        overlayStyle.Margin = (int)marginInput.Value;
        overlayStyle.Position = (OverlayPosition)overlayPositionInput.SelectedIndex;
        overlayStyle = overlayStyle.Normalize();
        updatingOverlayStyleControls = true;
        try
        {
            SyncStyleSliders();
        }
        finally
        {
            updatingOverlayStyleControls = false;
        }

        UpdateOverlayPreview();
    }

    private Control CreateSliderInput(Ui.InputNumber input, string name, string label, out Ui.Slider slider)
    {
        var range = new Ui.Slider
        {
            Name = name,
            AccessibleName = label,
            MinValue = (int)(input.Minimum ?? 0),
            MaxValue = (int)(input.Maximum ?? 100),
            Value = (int)Math.Round(input.Value),
            Size = new Size(92, 34)
        };
        range.ValueChanged += (_, _) =>
        {
            if (!updatingOverlayStyleControls)
            {
                input.Value = range.Value;
            }
        };

        input.Width = 74;
        input.AccessibleName = label;
        var controls = CreateActionRow();
        controls.Dock = DockStyle.None;
        controls.AutoSize = true;
        controls.Controls.Add(range);
        controls.Controls.Add(input);
        slider = range;
        return controls;
    }

    private void SyncStyleSliders()
    {
        opacitySlider.Value = (int)Math.Round(opacityInput.Value);
        maximumWidthSlider.Value = (int)maximumWidthInput.Value;
        marginSlider.Value = (int)marginInput.Value;
    }

    private void UpdateOverlayPreview()
    {
        backgroundColorButton.Enabled = !overlayStyle.TransparentBackground;
        previewPositionTag.Text = $"屏幕{PositionNames[(int)overlayStyle.Position]}";
        overlayPreview.Invalidate();
    }

    private void PaintOverlayPreview(object? sender, PaintEventArgs e)
    {
        Rectangle desktop = overlayPreview.ClientRectangle;
        if (desktop.Width < 40 || desktop.Height < 40)
        {
            return;
        }

        Graphics graphics = e.Graphics;
        Color textColor = overlayStyle.GetTextColor();
        bool darkTextOnDesktop = overlayStyle.TransparentBackground && textColor.GetBrightness() < 0.45F;
        Color desktopBottom = darkTextOnDesktop ? Color.FromArgb(165, 191, 226) : Color.FromArgb(87, 120, 172);
        using var desktopBrush = new LinearGradientBrush(desktop,
            Color.FromArgb(202, 225, 251), desktopBottom, LinearGradientMode.Vertical);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath desktopShape = OverlayTipLayout.CreateRoundedRectangle(desktop, ScaleLogicalPixels(10)))
        {
            graphics.FillPath(desktopBrush, desktopShape);
            GraphicsState backdrop = graphics.Save();
            graphics.SetClip(desktopShape);
            using var ribbon = new SolidBrush(Color.FromArgb(38, 71, 111, 176));
            graphics.FillEllipse(ribbon, desktop.Width * 2 / 5, desktop.Height / 10,
                desktop.Width * 4 / 5, desktop.Height * 11 / 10);
            graphics.FillEllipse(ribbon, desktop.Width * 3 / 5, desktop.Height / 5,
                desktop.Width * 3 / 5, desktop.Height);
            graphics.Restore(backdrop);
        }

        var appWindow = new Rectangle(desktop.Width * 22 / 100, desktop.Height / 7,
            desktop.Width * 56 / 100, desktop.Height * 54 / 100);
        int titleHeight = Math.Min(appWindow.Height, ScaleLogicalPixels(32));
        using var windowBrush = new SolidBrush(Color.FromArgb(247, 250, 253));
        using var titleBrush = new SolidBrush(Color.FromArgb(231, 239, 249));
        Rectangle shadow = appWindow;
        shadow.Offset(ScaleLogicalPixels(5), ScaleLogicalPixels(6));
        using var shadowBrush = new SolidBrush(Color.FromArgb(45, 29, 62, 110));
        using GraphicsPath shadowShape = OverlayTipLayout.CreateRoundedRectangle(shadow, ScaleLogicalPixels(8));
        using GraphicsPath windowShape = OverlayTipLayout.CreateRoundedRectangle(appWindow, ScaleLogicalPixels(8));
        graphics.FillPath(shadowBrush, shadowShape);
        graphics.FillPath(windowBrush, windowShape);
        var titleBar = new Rectangle(appWindow.X, appWindow.Y, appWindow.Width, titleHeight);
        GraphicsState titleClip = graphics.Save();
        graphics.SetClip(windowShape);
        graphics.FillRectangle(titleBrush, titleBar);
        graphics.Restore(titleClip);
        titleBar.Inflate(-ScaleLogicalPixels(10), 0);
        TextRenderer.DrawText(graphics, "记事本", Control.DefaultFont, titleBar, HeaderColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        using var documentBrush = new SolidBrush(Color.FromArgb(223, 233, 246));
        for (int index = 0; index < 4; index++)
        {
            int lineTop = appWindow.Y + titleHeight + ScaleLogicalPixels(19 + 15 * index);
            if (lineTop >= appWindow.Bottom - ScaleLogicalPixels(8))
            {
                break;
            }

            int lineWidth = appWindow.Width * (index % 2 == 0 ? 57 : 43) / 100;
            graphics.FillRectangle(documentBrush, appWindow.X + ScaleLogicalPixels(15), lineTop,
                lineWidth, ScaleLogicalPixels(3));
        }


        // 预览缩放整个工作区与提示，应用与桌面相同的不透明度合成。
        float scale = Math.Min(1F, Math.Min(desktop.Width / 760F, desktop.Height / 410F));
        int inset = ScaleLogicalPixels(8) + (int)Math.Round(overlayStyle.Margin * scale);
        int availableWidth = desktop.Width - inset * 2;
        if (availableWidth < 1)
        {
            return;
        }

        using Font font = overlayStyle.CreateFont(scale);
        const string sample = "Ctrl+S: 保存\nCtrl+O: 打开文件\nCtrl+Shift+S: 另存为";
        OverlayTipLayout layout = OverlayTipLayout.Measure(graphics, font, sample, overlayStyle, availableWidth, scale);
        if (layout.Size.Height > desktop.Height - inset * 2)
        {
            return;
        }

        using var surface = new Bitmap(layout.Size.Width, layout.Size.Height, PixelFormat.Format32bppPArgb);
        layout.DrawSurface(surface, new SizeF(graphics.DpiX, graphics.DpiY), font, overlayStyle);

        var target = new Rectangle(overlayStyle.GetLocation(desktop, layout.Size, inset), layout.Size);
        using var alpha = new ImageAttributes();
        alpha.SetColorMatrix(new ColorMatrix { Matrix33 = (float)overlayStyle.Opacity });
        graphics.DrawImage(surface, target, 0, 0, surface.Width, surface.Height, GraphicsUnit.Pixel, alpha);
    }

    private int ScaleLogicalPixels(int pixels) => (int)Math.Round(pixels * DeviceDpi / 96F);

    private Control CreateFooter()
    {
        var layout = CreateColumns(68);
        layout.BackColor = SurfaceColor;
        layout.Padding = new Padding(22, 9, 16, 6);
        statusLabel = CreateUiLabel(string.Empty, color: SecondaryColor);
        var actions = CreateActionRow(rightAligned: true);
        Ui.Button cancel = CreateAction("取消", 78);
        cancel.Click += RestoreSavedSettings_Click;
        saveButton = CreateAction("保存并应用", 120, primary: true);
        saveButton.Click += SaveButton_Click;
        actions.Controls.Add(saveButton);
        actions.Controls.Add(cancel);
        layout.Controls.Add(statusLabel, 0, 0);
        layout.Controls.Add(actions, 1, 0);
        CancelButton = cancel;
        cancel.DialogResult = DialogResult.None;
        return layout;
    }

    private void SaveButton_Click(object? sender, EventArgs e)
    {
        if (!TryCollectData(out Dictionary<string, string> data, out HashSet<string> disabled, out string error))
        {
            settingsTabs.SelectedIndex = 1;
            MessageBox.Show(this, error, "请检查应用配置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var candidate = new QuickKeyTipsSettings
        {
            Shortcuts = data,
            DisabledProcesses = disabled,
            ToggleDisplayHotkey = updatedToggleDisplayHotkey,
            OverlayStyle = GetUpdatedOverlayStyle()
        };
        try
        {
            if (!commitSettings(candidate))
            {
                settingsTabs.SelectedIndex = 0;
                MessageBox.Show(this, $"无法注册 {candidate.ToggleDisplayHotkey}。请选择其他组合后重试。",
                    "全局热键不可用", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"配置保存失败：{ex.Message}\n\n编辑内容已保留。",
                "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        savedSettings = candidate.Clone();
        updatedData = data;
        updatedDisabledProcesses = disabled;
        statusLabel.Text = "配置已保存并应用。";
    }

    private void RestoreSavedSettings_Click(object? sender, EventArgs e)
    {
        LoadEditableSettings(savedSettings);
        occupiedHotkeysTable.DataSource = scannedHotkeys.ToArray();
        statusLabel.Text = "已恢复上次保存的配置。";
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
            base.Dispose(true);
            foreach (Bitmap icon in pageIcons)
            {
                icon.Dispose();
            }
            pageTitleFont.Dispose();
            headingFont.Dispose();
            return;
        }

        base.Dispose(false);
    }
}
