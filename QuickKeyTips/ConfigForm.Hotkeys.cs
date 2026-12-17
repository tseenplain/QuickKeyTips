using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Ui = AntdUI;

namespace QuickKeyTips;

public partial class ConfigForm
{
    private HotkeyCaptureButton toggleHotkeyBox = null!;
    private Ui.Table occupiedHotkeysTable = null!;
    private Label hotkeyScanStatusLabel = null!;
    private Ui.Button hotkeyScanButton = null!;
    private Control driverControls = null!;
    private Label driverStatusLabel = null!;
    private Ui.Tag driverStateTag = null!;
    private Ui.Tag scanSourceTag = null!;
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
        toggleHotkeyBox = new HotkeyCaptureButton(CaptureToggleHotkey)
        {
            AccessibleName = "提示开关热键",
            Name = "ToggleHotkeyInput",
            Text = updatedToggleDisplayHotkey,
            Dock = DockStyle.Left,
            Width = 218,
            Margin = Padding.Empty,
            BackColor = Color.White,
            ForeColor = InkColor
        };
        layout.Controls.Add(toggleHotkeyBox, 0, 2);
        return layout;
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

    private bool CaptureToggleHotkey(Keys key)
    {
        if (!ShortcutKeyFormatter.TryFormat(key, out string shortcut))
        {
            return false;
        }

        if (!GlobalHotkey.TryParse(shortcut, out _))
        {
            statusLabel.Text = "全局开关热键需要包含修饰键。";
            return false;
        }

        updatedToggleDisplayHotkey = shortcut;
        toggleHotkeyBox.Text = shortcut;
        occupiedHotkeysTable.DataSource = scannedHotkeys.ToArray();
        statusLabel.Text = $"已录入 {shortcut}，点击“保存并应用”后生效。";
        return true;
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

    private sealed class HotkeyCaptureButton : Button
    {
        private const string RecordPrompt = "按下组合键 · Esc 取消";
        private readonly Func<Keys, bool> tryCapture;

        internal HotkeyCaptureButton(Func<Keys, bool> tryCapture)
        {
            this.tryCapture = tryCapture;
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
            AccessibleDescription = "按 Enter 或空格开始录入。";
        }

        internal bool IsRecording { get; private set; }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (Focused || Focus())
            {
                SetRecording(true);
            }
        }

        protected override void OnLostFocus(EventArgs e)
        {
            SetRecording(false);
            base.OnLostFocus(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!IsRecording)
            {
                if (keyData == Keys.Enter)
                {
                    OnClick(EventArgs.Empty);
                    return true;
                }

                return base.ProcessCmdKey(ref msg, keyData);
            }

            if (keyData is Keys.Tab or (Keys.Shift | Keys.Tab))
            {
                SetRecording(false);
                return base.ProcessCmdKey(ref msg, keyData);
            }

            Record(keyData);
            return true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (IsRecording)
            {
                Record(e.KeyData);
                e.SuppressKeyPress = true;
                return;
            }

            base.OnKeyDown(e);
        }

        private void Record(Keys keyData)
        {
            if (keyData == Keys.Escape || tryCapture(keyData))
            {
                SetRecording(false);
            }
        }

        private void SetRecording(bool isRecording)
        {
            IsRecording = isRecording;
            AccessibleDescription = isRecording ? RecordPrompt : "按 Enter 或空格开始录入。";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.White);
            Rectangle bounds = ClientRectangle;
            bounds.Width--;
            bounds.Height--;
            if (bounds.Width < 1 || bounds.Height < 3)
            {
                return;
            }

            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int radius = DeviceDpi * 7 / 96;
            using var outline = OverlayTipLayout.CreateRoundedRectangle(bounds, radius);
            using var border = new Pen(IsRecording || Focused ? AccentColor : CardBorder);
            e.Graphics.DrawPath(border, outline);

            if (IsRecording)
            {
                DrawCentered(e.Graphics, RecordPrompt, bounds, AccentColor);
                return;
            }

            string[] keys = Text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            int padding = DeviceDpi * 10 / 96;
            int gap = Math.Max(2, DeviceDpi * 4 / 96);
            int[] widths = keys.Select(key => TextRenderer.MeasureText(e.Graphics, key, Font, Size.Empty,
                TextFormatFlags.NoPadding).Width + padding).ToArray();
            if (widths.Sum() + gap * (widths.Length - 1) > bounds.Width - padding * 2)
            {
                bounds.Inflate(-padding, 0);
                DrawCentered(e.Graphics, Text, bounds, ForeColor);
                return;
            }

            int x = padding;
            int height = Math.Min(bounds.Height - 2, DeviceDpi * 23 / 96);
            using var capFill = new SolidBrush(PageColor);
            using var capBorder = new Pen(CardBorder);
            for (int i = 0; i < keys.Length; i++)
            {
                var cap = new Rectangle(x, (bounds.Height - height) / 2, widths[i], height);
                using var shape = OverlayTipLayout.CreateRoundedRectangle(cap, Math.Max(1, radius / 2));
                e.Graphics.FillPath(capFill, shape);
                e.Graphics.DrawPath(capBorder, shape);
                DrawCentered(e.Graphics, keys[i], cap, ForeColor);
                x = cap.Right + gap;
            }
        }

        private void DrawCentered(Graphics graphics, string text, Rectangle bounds, Color color) =>
            TextRenderer.DrawText(graphics, text, Font, bounds, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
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
