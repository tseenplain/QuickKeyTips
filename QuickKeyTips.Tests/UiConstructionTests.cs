using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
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
                overlayForm.ApplyStyle(new OverlayStyleSettings { TransparentBackground = true });
                Assert.AreEqual(overlayForm.BackColor, overlayForm.TransparencyKey);
                AssertTransparentRenderingContainsNoBlendedColor(overlayForm);
                overlayForm.ApplyStyle(new OverlayStyleSettings { TransparentBackground = false });
                Assert.AreEqual(Color.Empty, overlayForm.TransparencyKey);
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
        var opacity = (Ui.Slider)page.Controls.Find("OverlayOpacitySlider", true).Single();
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
                    BackgroundColor = "#182332",
                    FontSize = 18F,
                    Opacity = 1,
                    MaximumWidth = 420,
                    Margin = 12
                }
            }
        });

        OverlayStyleSettings importedStyle = form.GetUpdatedOverlayStyle();
        Assert.IsFalse(transparent.Checked);
        Assert.IsTrue(background.Enabled);
        Assert.AreEqual(18F, importedStyle.FontSize);
        Assert.AreEqual(1D, importedStyle.Opacity);
        Assert.AreEqual(420, importedStyle.MaximumWidth);
        Assert.AreEqual(12, importedStyle.Margin);
        Assert.IsTrue(preview.Width > 200 && preview.Height > 120, $"预览尺寸为 {preview.Size}。");

        Color backdrop = importedStyle.GetBackgroundColor();
        int initialLeft = FindPreviewBackgroundLeft(preview, backdrop);
        Assert.IsTrue(initialLeft >= 0, "未绘制提示背景。");
        margin.Value = 60;
        Assert.AreEqual(60, form.GetUpdatedOverlayStyle().Margin);
        Assert.IsTrue(FindPreviewBackgroundLeft(preview, backdrop) > initialLeft, "屏幕边距未移动预览中的提示。");
        transparent.Checked = true;
        Assert.IsFalse(background.Enabled);
        Assert.AreEqual(-1, FindPreviewBackgroundLeft(preview, backdrop));
        opacity.Value = 68;
        Assert.AreEqual(0.68, form.GetUpdatedOverlayStyle().Opacity, 0.001);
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

    private static void AssertTransparentRenderingContainsNoBlendedColor(OverlayForm overlayForm)
    {
        overlayForm.ShowTips("Ctrl+Alt+Y: 小写", new Rectangle(0, 0, 1920, 1080));
        try
        {
            using var bitmap = new Bitmap(overlayForm.ClientSize.Width, overlayForm.ClientSize.Height);
            overlayForm.DrawToBitmap(bitmap, overlayForm.ClientRectangle);
            int transparentColor = overlayForm.TransparencyKey.ToArgb();
            int textColor = Color.White.ToArgb();

            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    int pixel = bitmap.GetPixel(x, y).ToArgb();
                    Assert.IsTrue(
                        pixel == transparentColor || pixel == textColor,
                        $"透明文字包含与色键混合的杂色像素：#{pixel & 0xFFFFFF:X6}");
                }
            }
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
