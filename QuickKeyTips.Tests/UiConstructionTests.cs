using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;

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
                    new Dictionary<string, string> { ["notepad.exe"] = "Ctrl+S: 保存" },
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
                TabControl tabs = FindControl<TabControl>(configForm);
                CollectionAssert.AreEqual(
                    new[] { "全局快捷键", "快捷键显示", "快捷键样式" },
                    tabs.TabPages.Cast<TabPage>().Select(page => page.Text).ToArray());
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
                DataGridView grid = FindControl<DataGridView>(configForm);
                Assert.AreEqual("Enabled", grid.Columns[2].Name);
                Assert.AreEqual(false, grid.Rows[0].Cells[2].Value);
                ComboBox inputModeBox = FindControl<ComboBox>(configForm);
                grid.CurrentCell = grid.Rows[0].Cells[1];
                MethodInfo configureEditingBox = typeof(ConfigForm).GetMethod(
                    "ConfigureTipsEditingBox",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                using var captureEditingBox = new TextBox();
                inputModeBox.SelectedIndex = 1;
                configureEditingBox.Invoke(configForm, new object[] { captureEditingBox });
                Assert.IsFalse(captureEditingBox.ShortcutsEnabled);
                Assert.IsFalse(captureEditingBox.Multiline);
                inputModeBox.SelectedIndex = 0;
                configureEditingBox.Invoke(configForm, new object[] { captureEditingBox });
                Assert.IsTrue(captureEditingBox.ShortcutsEnabled);
                Assert.IsTrue(captureEditingBox.Multiline);
                ListView hotkeyList = FindControl<ListView>(configForm);
                CollectionAssert.AreEqual(
                    new[] { "快捷键", "进程", "PID", "TID", "窗口句柄", "获取方式" },
                    hotkeyList.Columns.Cast<ColumnHeader>().Select(column => column.Text).ToArray());
                Assert.AreEqual(ColumnHeaderStyle.Clickable, hotkeyList.HeaderStyle);
                RaiseColumnClick(hotkeyList, 2);
                var ascendingSorter = hotkeyList.ListViewItemSorter as GlobalHotkeyListItemComparer;
                Assert.IsNotNull(ascendingSorter);
                Assert.AreEqual(2, ascendingSorter.ColumnIndex);
                Assert.AreEqual(SortOrder.Ascending, ascendingSorter.Direction);
                RaiseColumnClick(hotkeyList, 2);
                var descendingSorter = hotkeyList.ListViewItemSorter as GlobalHotkeyListItemComparer;
                Assert.IsNotNull(descendingSorter);
                Assert.AreEqual(2, descendingSorter.ColumnIndex);
                Assert.AreEqual(SortOrder.Descending, descendingSorter.Direction);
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

    private static void AssertOverlayStylePage(ConfigForm form, TabControl tabs)
    {
        form.Opacity = 0;
        form.ShowInTaskbar = false;
        tabs.SelectedIndex = 2;
        form.Show();
        Control page = tabs.SelectedTab!;
        var preview = (Panel)page.Controls.Find("OverlayDesktopPreview", true).Single();
        var transparent = (CheckBox)page.Controls.Find("OverlayTransparentBackground", true).Single();
        var background = (Button)page.Controls.Find("OverlayBackgroundColor", true).Single();
        var margin = (NumericUpDown)page.Controls.Find("OverlayScreenMargin", true).Single();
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
        tabs.SelectedIndex = 0;
        form.Hide();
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
