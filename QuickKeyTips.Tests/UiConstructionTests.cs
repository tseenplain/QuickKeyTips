using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using Ui = AntdUI;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class UiConstructionTests
{
    [TestMethod]
    public void ConfigurationAndOverlayForms_ConstructOnStaThread()
    {
        Exception? capturedException = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var configForm = new ConfigForm(
                    new Dictionary<string, string> { ["notepad.exe"] = "Ctrl+S: 保存\nCtrl+O: 打开", ["explorer.exe"] = "F2: 重命名" },
                    @"C:\Temp\QuickKeyTips\shortcuts.json",
                    new OverlayStyleSettings
                    {
                        FontSize = 13F,
                        Margin = 28,
                        TransparentBackground = true
                    },
                    new[] { "notepad.exe" },
                    "Ctrl+Shift+K");
                using var processPickerForm = new ProcessPickerForm();
                using var overlayForm = new TestOverlayForm();

                Assert.AreEqual("QuickKeyTips 配置中心", configForm.Text);
                Assert.IsTrue(configForm.MinimumSize.Width >= 760);
                Assert.IsTrue(configForm.Controls.Count > 0);
                Assert.IsNotNull(configForm.Icon);
                Ui.Tabs tabs = FindControl<Ui.Tabs>(configForm);
                CollectionAssert.AreEqual(
                    new[] { "全局快捷键", "快捷键显示", "快捷键样式" },
                    tabs.Pages.Cast<Ui.TabPage>().Select(page => page.Text).ToArray());
                MenuStrip menu = FindControl<MenuStrip>(configForm);
                CollectionAssert.AreEqual(
                    new[] { "文件(&F)", "帮助(&H)" },
                    menu.Items.Cast<ToolStripItem>().Select(item => item.Text).ToArray());
                var fileMenu = (ToolStripMenuItem)menu.Items[0];
                Assert.IsTrue(fileMenu.DropDownItems
                    .Cast<ToolStripItem>()
                    .Any(item => item.Text?.Contains("导入配置", StringComparison.Ordinal) == true));
                Assert.IsTrue(fileMenu.DropDownItems.Cast<ToolStripItem>().Any(item => item.Text?.Contains("导出配置") == true));
                var helpMenu = (ToolStripMenuItem)menu.Items[1];
                Assert.IsTrue(helpMenu.DropDownItems
                    .Cast<ToolStripItem>()
                    .Any(item => item.Text?.Contains("关于 QuickKeyTips", StringComparison.Ordinal) == true));
                Assert.AreEqual(13F, configForm.GetUpdatedOverlayStyle().FontSize);
                Assert.AreEqual(28, configForm.GetUpdatedOverlayStyle().Margin);
                Assert.IsTrue(configForm.GetUpdatedOverlayStyle().TransparentBackground);
                AssertOverlayStylePage(configForm, tabs);
                Assert.IsTrue(configForm.GetUpdatedDisabledProcesses().Contains("notepad.exe"));
                Assert.AreEqual("Ctrl+Shift+K", configForm.GetUpdatedToggleDisplayHotkey());
                AssertApplicationEditor(configForm, tabs);
                AssertGlobalHotkeyTable(configForm, tabs);
                AssertToggleHotkeyEditor(configForm, tabs.SelectedTab!);
                configForm.Hide();
                Assert.AreEqual("选择本地运行进程", processPickerForm.Text);
                Assert.IsTrue(processPickerForm.Controls.Count > 0);
                Assert.IsNotNull(processPickerForm.Icon);
                ListView processList = FindControl<ListView>(processPickerForm);
                CollectionAssert.AreEqual(
                    new[] { "进程名", "窗口标题" },
                    processList.Columns.Cast<ColumnHeader>().Select(column => column.Text).ToArray());
                Assert.AreEqual(ColumnHeaderStyle.Clickable, processList.HeaderStyle);
                RaiseColumnClick(processList, 0);
                var processAscendingSorter = processList.ListViewItemSorter as ProcessListItemComparer;
                Assert.IsNotNull(processAscendingSorter);
                Assert.AreEqual(0, processAscendingSorter.ColumnIndex);
                Assert.AreEqual(SortOrder.Ascending, processAscendingSorter.Direction);
                RaiseColumnClick(processList, 0);
                var processDescendingSorter = processList.ListViewItemSorter as ProcessListItemComparer;
                Assert.IsNotNull(processDescendingSorter);
                Assert.AreEqual(SortOrder.Descending, processDescendingSorter.Direction);
                RaiseColumnClick(processList, 1);
                var processColumnSorter = processList.ListViewItemSorter as ProcessListItemComparer;
                Assert.IsNotNull(processColumnSorter);
                Assert.AreEqual(1, processColumnSorter.ColumnIndex);
                Assert.AreEqual(SortOrder.Ascending, processColumnSorter.Direction);
                using var mainForm = new MainForm();
                using var existingConfigForm = new ConfigForm(
                    new Dictionary<string, string>(),
                    @"C:\Temp\QuickKeyTips\shortcuts.json");
                FieldInfo openConfigField = typeof(MainForm).GetField(
                    "openConfigForm",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                MethodInfo editConfig = typeof(MainForm).GetMethod(
                    "EditConfig_Click",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                openConfigField.SetValue(mainForm, existingConfigForm);
                editConfig.Invoke(mainForm, new object?[] { null, EventArgs.Empty });
                editConfig.Invoke(mainForm, new object?[] { null, EventArgs.Empty });
                Assert.IsFalse(existingConfigForm.IsDisposed);
                openConfigField.SetValue(mainForm, null);
                Assert.IsTrue(overlayForm.DoesShowWithoutActivation);
                Assert.IsNotNull(overlayForm.Icon);
                Assert.AreNotEqual(0, overlayForm.ExtendedStyle & 0x08000000);
                Assert.AreNotEqual(0, overlayForm.ExtendedStyle & 0x00080000);
                Size compact = AssertLayeredOverlay(overlayForm, new OverlayStyleSettings { TransparentBackground = true });
                Size keycaps = AssertLayeredOverlay(overlayForm,
                    new OverlayStyleSettings { StyleType = OverlayStyleType.Keycaps, TransparentBackground = true });
                Assert.IsTrue(keycaps.Height > compact.Height, "桌面提示应切换到带键帽的布局。");
                AssertLayeredOverlay(overlayForm, new OverlayStyleSettings { FontFamilyName = "Consolas" });
                foreach (OverlayPosition position in Enum.GetValues<OverlayPosition>())
                {
                    AssertLayeredOverlay(overlayForm, new OverlayStyleSettings { Position = position });
                }
            }
            catch (Exception ex)
            {
                capturedException = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(10)), "UI 构造测试超时。");

        if (capturedException is not null)
        {
            ExceptionDispatchInfo.Capture(capturedException).Throw();
        }
    }

    private static void AssertApplicationEditor(ConfigForm form, Ui.Tabs tabs)
    {
        tabs.SelectedIndex = 1;
        Control page = tabs.SelectedTab!;
        var process = (Ui.Input)page.Controls.Find("ApplicationProcessName", true).Single();
        var notes = (TextBox)page.Controls.Find("ApplicationShortcutNotes", true).Single();
        var search = (Ui.Input)page.Controls.Find("ApplicationSearch", true).Single();
        var mode = (Ui.Segmented)page.Controls.Find("ShortcutInputMode", true).Single();
        Assert.AreEqual("explorer.exe", process.Text);
        notes.Text = "F3: 搜索";

        search.Text = "notepad";
        var select = (Ui.Button)page.Controls.Find("SelectApplication", true).Single();
        select.PerformClick();
        Assert.AreEqual("notepad.exe", process.Text);
        Assert.AreEqual("Ctrl+S: 保存" + Environment.NewLine + "Ctrl+O: 打开", notes.Text);
        var toggle = (Ui.Switch)page.Controls.Find("ApplicationDisplaySwitch", true).Single();
        Assert.IsFalse(toggle.Checked);
        toggle.Checked = true;

        mode.SelectIndex = 1;
        Assert.IsFalse(notes.ShortcutsEnabled);
        MethodInfo capture = notes.GetType().GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.IsTrue((bool)capture.Invoke(notes, new object[] { new Message(), Keys.Control | Keys.V })!);
        StringAssert.EndsWith(notes.Text, "Ctrl+V");
        mode.SelectIndex = 0;
        Assert.IsTrue(notes.ShortcutsEnabled);
        Assert.IsTrue(notes.Multiline);

        search.Text = string.Empty;
        ((Ui.Button)page.Controls.Find("SelectApplication", true).Single(row => row.Text == "explorer.exe")).PerformClick();
        Assert.AreEqual("F3: 搜索", notes.Text);
        MethodInfo collect = typeof(ConfigForm).GetMethod("TryCollectData", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var arguments = new object?[3];
        Assert.IsTrue((bool)collect.Invoke(form, arguments)!);
        StringAssert.EndsWith(((Dictionary<string, string>)arguments[0]!)["notepad.exe"], "Ctrl+V");
        Assert.IsFalse(((HashSet<string>)arguments[1]!).Contains("notepad.exe"));
    }

    private static void AssertGlobalHotkeyTable(ConfigForm form, Ui.Tabs tabs)
    {
        tabs.SelectedIndex = 0;
        var table = (Ui.Table)tabs.SelectedTab!.Controls.Find("SystemHotkeyResults", true).Single();
        CollectionAssert.AreEqual(new[] { "快捷键", "进程", "PID", "TID", "窗口句柄", "获取方式" },
            table.Columns.Cast<Ui.Column>().Select(column => column.Title).ToArray());
        Assert.IsTrue(table.Columns.Cast<Ui.Column>().All(column => column.SortOrder));
        var items = new[]
        {
            new GlobalHotkeyScanItem("Ctrl+Shift+K", "QuickKeyTips.exe", 42, 51, 21, "驱动枚举"),
            new GlobalHotkeyScanItem("Ctrl+Shift+V", "example.exe", 120, 61, 31, "驱动枚举"),
            new GlobalHotkeyScanItem("Ctrl+Shift+T", "another.exe", 3, 41, 81, "驱动枚举")
        };
        MethodInfo show = typeof(ConfigForm).GetMethod("ShowHotkeyScanResult", BindingFlags.Instance | BindingFlags.NonPublic)!;
        show.Invoke(form, new object[] { new GlobalHotkeyScanResult(GlobalHotkeyScanMode.QuickKeyTipsDriver, items, 0, string.Empty) });
        CollectionAssert.AreEqual(items, (GlobalHotkeyScanItem[])table.DataSource!);
        table.Columns[2].SortMode = Ui.SortMode.ASC;
        table.Sort(table.Columns[2]);
        CollectionAssert.AreEqual(new uint?[] { 3, 42, 120 },
            table.SortList().OfType<GlobalHotkeyScanItem>().Select(item => item.ProcessId).ToArray());
    }

    private static void AssertOverlayStylePage(ConfigForm form, Ui.Tabs tabs)
    {
        form.Opacity = 0;
        form.ShowInTaskbar = false;
        form.Show();
        tabs.SelectTab(2);
        Application.DoEvents();
        Control page = tabs.SelectedTab!;
        var preview = (Panel)page.Controls.Find("OverlayDesktopPreview", true).Single();
        var transparent = (Ui.Switch)page.Controls.Find("OverlayTransparentBackground", true).Single();
        var background = (Ui.ColorPicker)page.Controls.Find("OverlayBackgroundColor", true).Single();
        var margin = (Ui.InputNumber)page.Controls.Find("OverlayScreenMargin", true).Single();
        var width = (Ui.InputNumber)page.Controls.Find("OverlayMaximumWidth", true).Single();
        var widthSlider = (Ui.Slider)page.Controls.Find("OverlayMaximumWidthSlider", true).Single();
        var marginSlider = (Ui.Slider)page.Controls.Find("OverlayScreenMarginSlider", true).Single();
        var position = (Ui.Select)page.Controls.Find("OverlayPosition", true).Single();
        var opacity = (Ui.Slider)page.Controls.Find("OverlayOpacitySlider", true).Single();
        var styleType = (Ui.Segmented)page.Controls.Find("OverlayStyleType", true).Single();
        var font = (Ui.Select)page.Controls.Find("OverlayFontFamily", true).Single();
        Assert.AreEqual(0, styleType.SelectIndex);
        Assert.AreEqual(0, font.SelectedIndex);
        Assert.IsTrue(transparent.Checked);
        Assert.IsFalse(background.Enabled);

        MethodInfo applyImport = typeof(ConfigForm).GetMethod(
            "ApplyImportedSettings", BindingFlags.Instance | BindingFlags.NonPublic)!;
        applyImport.Invoke(form, new object[]
        {
            new QuickKeyTipsSettings
            {
                Shortcuts = form.GetUpdatedData(),
                DisabledProcesses = form.GetUpdatedDisabledProcesses(),
                ToggleDisplayHotkey = form.GetUpdatedToggleDisplayHotkey(),
                OverlayStyle = new OverlayStyleSettings
                {
                    StyleType = OverlayStyleType.Keycaps,
                    FontFamilyName = "Consolas",
                    BackgroundColor = "#182332",
                    FontSize = 18F,
                    Opacity = 1,
                    MaximumWidth = 420,
                    Margin = 12
                }
            }
        });

        OverlayStyleSettings importedStyle = form.GetUpdatedOverlayStyle();
        Assert.AreEqual(1, styleType.SelectIndex);
        Assert.AreEqual(OverlayStyleType.Keycaps, importedStyle.StyleType);
        Assert.AreEqual("Consolas", importedStyle.FontFamilyName);
        Assert.AreEqual("Consolas", font.Text);
        using (Font applied = importedStyle.CreateFont())
        {
            Assert.AreEqual("Consolas", applied.Name);
        }

        font.SelectedIndex = 0;
        Assert.AreEqual(string.Empty, form.GetUpdatedOverlayStyle().FontFamilyName);
        AssertFontWheelRequiresFocus(form, font);
        using (Font fallback = new OverlayStyleSettings { FontFamilyName = "QuickKeyTips-Missing-Font" }.CreateFont())
        {
            Assert.AreEqual(Control.DefaultFont.Name, fallback.Name);
        }
        Assert.IsFalse(transparent.Checked);
        Assert.IsTrue(background.Enabled);
        Assert.AreEqual(18F, importedStyle.FontSize);
        Assert.AreEqual(1D, importedStyle.Opacity);
        Assert.AreEqual(420, importedStyle.MaximumWidth);
        Assert.AreEqual(420, widthSlider.Value);
        widthSlider.Value = 470;
        Assert.AreEqual(470M, width.Value);
        Assert.AreEqual(470, form.GetUpdatedOverlayStyle().MaximumWidth);
        width.Value = 420;
        Assert.AreEqual(420, widthSlider.Value);
        Assert.AreEqual(12, importedStyle.Margin);
        Assert.AreEqual(12, marginSlider.Value);
        Assert.IsTrue(preview.Width > 200 && preview.Height > 120, $"预览尺寸为 {preview.Size}。");

        Color backdrop = importedStyle.GetBackgroundColor();
        int initialLeft = FindPreviewBackgroundLeft(preview, backdrop);
        Assert.IsTrue(initialLeft >= 0, "未绘制提示背景。");
        margin.Value = 60;
        Assert.AreEqual(60, marginSlider.Value);
        Assert.AreEqual(60, form.GetUpdatedOverlayStyle().Margin);
        Assert.IsTrue(FindPreviewBackgroundLeft(preview, backdrop) > initialLeft, "屏幕边距未移动预览中的提示。");
        marginSlider.Value = 12;
        Assert.AreEqual(12M, margin.Value);
        position.SelectedIndex = (int)OverlayPosition.BottomRight;
        Assert.AreEqual(OverlayPosition.BottomRight, form.GetUpdatedOverlayStyle().Position);
        Assert.IsTrue(FindPreviewBackgroundLeft(preview, backdrop) > preview.Width / 2, "选择右下角后，预览应移动到右侧。");
        transparent.Checked = true;
        Assert.IsFalse(background.Enabled);
        Assert.AreEqual(-1, FindPreviewBackgroundLeft(preview, backdrop));
        opacity.Value = 68;
        Assert.AreEqual(0.68, form.GetUpdatedOverlayStyle().Opacity, 0.001);
        styleType.SelectIndex = 0;
        Assert.AreEqual(OverlayStyleType.Compact, form.GetUpdatedOverlayStyle().StyleType);
    }

    private static void AssertFontWheelRequiresFocus(ConfigForm form, Ui.Select font)
    {
        MethodInfo mouseWheel = typeof(Ui.Select).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void Scroll(int delta) => mouseWheel.Invoke(font, new object[] { new HandledMouseEventArgs(MouseButtons.None, 0, 0, 0, delta) });

        Assert.IsTrue(((Control)form.CancelButton!).Focus());
        Scroll(-120);
        Assert.AreEqual(0, font.SelectedIndex);

        Assert.IsTrue(font.Focus());
        Scroll(-120);
        Assert.AreEqual(1, font.SelectedIndex);
        Assert.AreEqual(font.Text, form.GetUpdatedOverlayStyle().FontFamilyName);
        Scroll(120);
        Assert.AreEqual(0, font.SelectedIndex);
        Assert.AreEqual(string.Empty, form.GetUpdatedOverlayStyle().FontFamilyName);
    }

    private static void AssertToggleHotkeyEditor(ConfigForm form, Control page)
    {
        var editor = (Button)page.Controls.Find("ToggleHotkeyInput", true).Single();
        Assert.AreEqual(0, editor.Controls.Count, "显示和录入应由同一个控件绘制。");
        MethodInfo handleKey = editor.GetType().GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)!;
        PropertyInfo recording = editor.GetType().GetProperty("IsRecording", BindingFlags.Instance | BindingFlags.NonPublic)!;
        bool IsRecording() => (bool)recording.GetValue(editor)!;
        bool SendKey(Keys key) => (bool)handleKey.Invoke(editor, new object[] { new Message(), key })!;

        Assert.IsTrue(editor.Focus());
        Assert.IsFalse(IsRecording());
        Assert.IsTrue(SendKey(Keys.Enter));
        Assert.IsTrue(IsRecording());
        Assert.IsTrue(SendKey(Keys.Q));
        Assert.AreEqual("Ctrl+Shift+K", editor.Text);
        Assert.IsTrue(IsRecording());
        Assert.IsTrue(SendKey(Keys.Escape));
        Assert.IsFalse(IsRecording());
        Assert.AreEqual(DialogResult.None, form.DialogResult);

        editor.PerformClick();
        Assert.IsTrue(IsRecording());
        Assert.IsTrue(SendKey(Keys.Control | Keys.Alt | Keys.Shift | Keys.F10));
        Assert.IsFalse(IsRecording());
        Assert.AreEqual("Ctrl+Alt+Shift+F10", editor.Text);
        Assert.AreEqual(editor.Text, form.GetUpdatedToggleDisplayHotkey());

        editor.PerformClick();
        Assert.IsTrue(IsRecording());
        Assert.IsTrue(((Control)form.CancelButton!).Focus());
        Assert.IsFalse(IsRecording());
    }

    private static int FindPreviewBackgroundLeft(Panel preview, Color background)
    {
        using var bitmap = new Bitmap(preview.Width, preview.Height);
        preview.DrawToBitmap(bitmap, preview.ClientRectangle);
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = bitmap.Height / 2; y < bitmap.Height; y++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() == background.ToArgb())
                {
                    return x;
                }
            }
        }

        return -1;
    }

    private static void RaiseColumnClick(ListView listView, int columnIndex)
    {
        MethodInfo? method = typeof(ListView).GetMethod(
            "OnColumnClick",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method);
        method.Invoke(listView, new object[] { new ColumnClickEventArgs(columnIndex) });
    }

    private static TControl FindControl<TControl>(Control parent)
        where TControl : Control
    {
        TControl? match = parent.Controls
            .Cast<Control>()
            .Select(control => control as TControl ?? FindControlOrDefault<TControl>(control))
            .FirstOrDefault(control => control is not null);
        return match ?? throw new AssertFailedException($"未找到控件 {typeof(TControl).Name}。");
    }

    private static TControl? FindControlOrDefault<TControl>(Control parent)
        where TControl : Control
    {
        foreach (Control child in parent.Controls)
        {
            if (child is TControl match)
            {
                return match;
            }

            TControl? nested = FindControlOrDefault<TControl>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static Size AssertLayeredOverlay(OverlayForm overlayForm, OverlayStyleSettings style)
    {
        const string text = "Ctrl+Alt+Y: 小写";
        var workingArea = new Rectangle(0, 0, 1920, 1080);
        overlayForm.ApplyStyle(style);
        overlayForm.ShowTips(text, workingArea);
        try
        {
            Assert.IsTrue(overlayForm.Visible, "逐像素透明提示未成功显示。");
            using Font font = style.CreateFont();
            using Graphics windowsGraphics = overlayForm.CreateGraphics();
            OverlayTipLayout layout = OverlayTipLayout.Measure(windowsGraphics, font, text, style, workingArea.Width - style.Margin * 2);
            Assert.AreEqual(layout.Size, overlayForm.ClientSize);
            Rectangle frame = overlayForm.Bounds;
            switch (style.Position)
            {
                case OverlayPosition.TopLeft:
                    Assert.AreEqual(new Point(style.Margin, style.Margin), frame.Location);
                    break;
                case OverlayPosition.BottomLeft:
                    Assert.AreEqual(style.Margin, frame.Left);
                    Assert.AreEqual(workingArea.Bottom - style.Margin, frame.Bottom);
                    break;
                case OverlayPosition.TopRight:
                    Assert.AreEqual(workingArea.Right - style.Margin, frame.Right);
                    Assert.AreEqual(style.Margin, frame.Top);
                    break;
                case OverlayPosition.BottomRight:
                    Assert.AreEqual(workingArea.Right - style.Margin, frame.Right);
                    Assert.AreEqual(workingArea.Bottom - style.Margin, frame.Bottom);
                    break;
            }
            using var bitmap = new Bitmap(layout.Size.Width, layout.Size.Height, PixelFormat.Format32bppPArgb);
            layout.DrawSurface(bitmap, new SizeF(windowsGraphics.DpiX, windowsGraphics.DpiY), font, style);
            bool containsAntialiasedPixel = false;
            bool containsTransparentPixel = false;

            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    Color pixel = bitmap.GetPixel(x, y);
                    containsTransparentPixel |= pixel.A == 0;
                    containsAntialiasedPixel |= pixel.A is > 0 and < 255;
                    if (style.TransparentBackground && pixel.A > 0)
                    {
                        Assert.IsTrue(pixel.R == pixel.G && pixel.G == pixel.B, "透明白字的边缘应没有偏色。");
                    }
                }
            }

            Assert.IsTrue(containsTransparentPixel);
            Assert.IsTrue(containsAntialiasedPixel, "图层应包含半透明的抗锯齿像素。");
            return bitmap.Size;
        }
        finally
        {
            overlayForm.HideTips();
        }
    }

    private sealed class TestOverlayForm : OverlayForm
    {
        public bool DoesShowWithoutActivation => ShowWithoutActivation;

        public int ExtendedStyle => CreateParams.ExStyle;
    }
}
