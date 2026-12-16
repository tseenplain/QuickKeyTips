using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Ui = AntdUI;

namespace QuickKeyTips;

public partial class ConfigForm
{
    private ShortcutCaptureBox toggleHotkeyBox = null!;
    private Ui.Table occupiedHotkeysTable = null!;
    private Label hotkeyScanStatusLabel = null!;
    private Ui.Button hotkeyScanButton = null!;
    private Control driverControls = null!;
    private Label driverStatusLabel = null!;
    private Ui.Tag driverStateTag = null!;
    private Ui.Tag scanSourceTag = null!;
    private FlowLayoutPanel toggleKeycaps = null!;
    private IReadOnlyList<GlobalHotkeyScanItem> scannedHotkeys = Array.Empty<GlobalHotkeyScanItem>();

    private Ui.TabPage CreateGlobalHotkeyPage()
    {
        var layout = CreateRows(124, -1);
        var top = CreateColumns(42);
        top.Controls.Add(CreateCard(CreateGlobalHotkeyEditor(), new Padding(0, 0, 6, 10)), 0, 0);
        driverControls = CreateDriverControls();
        top.Controls.Add(CreateCard(driverControls, new Padding(6, 0, 0, 10)), 1, 0);
        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(CreateCard(CreateHotkeyScannerPanel()), 0, 1);
        return CreatePage("全局快捷键", "设置提示开关，并扫描系统已注册的快捷键。", layout);
    }

    private Control CreateGlobalHotkeyEditor()
    {
        var layout = CreateRows(23, 23, -1);
        layout.Controls.Add(CreateUiLabel("提示开关热键", headingFont), 0, 0);
        layout.Controls.Add(CreateUiLabel("点击录入框，再按下要绑定的组合键。", color: SecondaryColor), 0, 1);
        toggleHotkeyBox = new ShortcutCaptureBox
        {
            AccessibleName = "提示开关热键",
            Name = "ToggleHotkeyInput",
            Text = updatedToggleDisplayHotkey.Replace("+", "  +  ", StringComparison.Ordinal),
            Dock = DockStyle.Fill,
            TextAlign = HorizontalAlignment.Center,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            ForeColor = InkColor,
            ReadOnly = true,
            ShortcutsEnabled = false,
            CaptureKey = CaptureToggleHotkey
        };
        var outline = new Ui.Panel
        {
            Dock = DockStyle.Left,
            Width = 180,
            Margin = Padding.Empty,
            Padding = new Padding(8, 7, 8, 2),
            Back = Color.White,
            BackColor = Color.White,
            BorderColor = AccentColor,
            BorderWidth = 1,
            Radius = 7
        };
        toggleKeycaps = CreateActionRow();
        toggleKeycaps.BackColor = Color.White;
        toggleKeycaps.Click += (_, _) => toggleHotkeyBox.Focus();
        toggleHotkeyBox.Enter += (_, _) => toggleHotkeyBox.BringToFront();
        toggleHotkeyBox.Leave += (_, _) => toggleKeycaps.BringToFront();
        outline.Controls.Add(toggleHotkeyBox);
        outline.Controls.Add(toggleKeycaps);
        toggleKeycaps.BringToFront();
        RefreshToggleKeycaps();
        layout.Controls.Add(outline, 0, 2);
        return layout;
    }

    private void RefreshToggleKeycaps()
    {
        foreach (Control cap in toggleKeycaps.Controls.Cast<Control>().ToArray())
        {
            cap.Dispose();
        }

        foreach (string key in updatedToggleDisplayHotkey.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var cap = new Ui.Tag
            {
                Text = key, Radius = 4, BorderWidth = 1, Height = 22,
                Width = TextRenderer.MeasureText(key, Font).Width + 8,
                Margin = new Padding(0, 0, 3, 0), Cursor = Cursors.Hand
            };
            cap.Click += (_, _) => toggleHotkeyBox.Focus();
            toggleKeycaps.Controls.Add(cap);
        }
    }

    private Control CreateDriverControls()
    {
        var layout = CreateRows(23, 23, -1);
        driverStateTag = new Ui.Tag { BorderWidth = 0 };
        layout.Controls.Add(CreateTaggedHeading("自有驱动", driverStateTag, 62), 0, 0);
        driverStatusLabel = CreateUiLabel(string.Empty, color: SecondaryColor);
        layout.Controls.Add(driverStatusLabel, 0, 1);
        var buttons = CreateActionRow();
        Ui.Button load = CreateAction("加载驱动");
        Ui.Button unload = CreateAction("卸载驱动");
        load.Click += LoadDriver_Click;
        unload.Click += UnloadDriver_Click;
        buttons.Controls.Add(load);
        buttons.Controls.Add(unload);
        layout.Controls.Add(buttons, 0, 2);
        UpdateDriverStatus();
        return layout;
    }

    private Control CreateHotkeyScannerPanel()
    {
        var layout = CreateRows(42, -1, 26);
        var header = CreateColumns(70);
        scanSourceTag = new Ui.Tag { Visible = false, BorderWidth = 0, Type = Ui.TTypeMini.Primary };
        header.Controls.Add(CreateTaggedHeading("系统全局快捷键", scanSourceTag, 78), 0, 0);
        var actions = CreateActionRow(rightAligned: true);
        hotkeyScanButton = CreateAction("扫描快捷键", 115, primary: true);
        hotkeyScanButton.Click += ScanGlobalHotkeys_Click;
        actions.Controls.Add(hotkeyScanButton);
        header.Controls.Add(actions, 1, 0);
        layout.Controls.Add(header, 0, 0);

        occupiedHotkeysTable = new Ui.Table
        {
            Name = "SystemHotkeyResults",
            Dock = DockStyle.Fill,
            Back = Color.White,
            ColumnBack = PageColor,
            ColumnFore = SecondaryColor,
            ColumnFont = headingFont,
            AutoSizeColumnsMode = Ui.ColumnsMode.Fill,
            EmptyText = "点击“扫描快捷键”查看系统热键",
            Columns = new Ui.ColumnCollection
            {
                new Ui.Column(nameof(GlobalHotkeyScanItem.Shortcut), "快捷键")
                {
                    Width = "24%", SortOrder = true, Wrap = true,
                    Render = (value, _, _) => ((string?)value ?? string.Empty)
                        .Split('+', StringSplitOptions.RemoveEmptyEntries)
                        .Select(key => new Ui.CellTag(key, Ui.TTypeMini.Default) { Back = PageColor })
                        .ToArray()
                },
                new Ui.Column(nameof(GlobalHotkeyScanItem.ProcessName), "进程") { Width = "22%", SortOrder = true, Ellipsis = true },
                new Ui.Column(nameof(GlobalHotkeyScanItem.ProcessId), "PID") { Width = "9%", SortOrder = true },
                new Ui.Column(nameof(GlobalHotkeyScanItem.ThreadId), "TID") { Width = "9%", SortOrder = true },
                new Ui.Column(nameof(GlobalHotkeyScanItem.WindowHandle), "窗口句柄")
                {
                    Width = "21%", SortOrder = true,
                    Render = (value, _, _) => value is ulong handle ? $"0x{handle:X16}" : string.Empty
                },
                new Ui.Column(nameof(GlobalHotkeyScanItem.Source), "获取方式")
                {
                    Width = "13%", SortOrder = true,
                    Render = (value, row, _) =>
                    {
                        bool current = row is GlobalHotkeyScanItem item && IsConfiguredHotkey(item.Shortcut);
                        return new Ui.CellTag(current ? "当前设置" : value?.ToString() ?? string.Empty,
                            current ? Ui.TTypeMini.Primary : Ui.TTypeMini.Default);
                    }
                }
            }
        };
        layout.Controls.Add(occupiedHotkeysTable, 0, 1);
        hotkeyScanStatusLabel = CreateUiLabel("尚未扫描 · 点击列标题排序", color: SecondaryColor);
        layout.Controls.Add(hotkeyScanStatusLabel, 0, 2);
        return layout;
    }

    private bool IsConfiguredHotkey(string shortcut)
    {
        return GlobalHotkey.TryParse(shortcut, out GlobalHotkeyBinding detected) &&
            GlobalHotkey.TryParse(updatedToggleDisplayHotkey, out GlobalHotkeyBinding current) && detected == current;
    }

    private void CaptureToggleHotkey(Keys key)
    {
        if (!ShortcutKeyFormatter.TryFormat(key, out string shortcut))
        {
            return;
        }

        if (!GlobalHotkey.TryParse(shortcut, out _))
        {
            statusLabel.Text = "全局开关热键需要包含修饰键。";
            return;
        }

        updatedToggleDisplayHotkey = shortcut;
        toggleHotkeyBox.Text = shortcut.Replace("+", "  +  ", StringComparison.Ordinal);
        RefreshToggleKeycaps();
        occupiedHotkeysTable.DataSource = scannedHotkeys.ToArray();
        statusLabel.Text = $"全局开关热键已设为 {shortcut}";
    }

    private void ShowHotkeyScanResult(GlobalHotkeyScanResult result)
    {
        scannedHotkeys = result.Items;
        occupiedHotkeysTable.DataSource = scannedHotkeys.ToArray();
        scanSourceTag.Text = result.Mode == GlobalHotkeyScanMode.QuickKeyTipsDriver ? "驱动枚举" : "注册探测";
        scanSourceTag.Visible = true;
        hotkeyScanButton.Text = "重新扫描";
        hotkeyScanStatusLabel.Text = result.Mode == GlobalHotkeyScanMode.QuickKeyTipsDriver
            ? $"已枚举 {result.Items.Count} 个系统全局快捷键。{result.Detail}"
            : $"已探测 {result.CandidateCount} 个常用组合，发现 {result.Items.Count} 个不可用。{result.Detail}";
    }

    private sealed class ShortcutCaptureBox : TextBox
    {
        internal Action<Keys>? CaptureKey { get; set; }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (CaptureKey is not null && keyData is not Keys.Tab and not (Keys.Shift | Keys.Tab) and not Keys.Escape)
            {
                CaptureKey(keyData);
                return true;
            }

            return base.ProcessCmdKey(ref message, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (CaptureKey is not null)
            {
                CaptureKey(e.KeyData);
                e.SuppressKeyPress = true;
                e.Handled = true;
            }

            base.OnKeyDown(e);
        }
    }
}
