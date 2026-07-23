using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Threading;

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
                    @"C:\Temp\QuickKeyTips\shortcuts.json");
                using var processPickerForm = new ProcessPickerForm();
                using var overlayForm = new TestOverlayForm();

                Assert.AreEqual("QuickKeyTips 配置中心", configForm.Text);
                Assert.IsTrue(configForm.MinimumSize.Width >= 760);
                Assert.IsTrue(configForm.Controls.Count > 0);
                Assert.AreEqual("选择本地运行进程", processPickerForm.Text);
                Assert.IsTrue(processPickerForm.Controls.Count > 0);
                Assert.IsTrue(overlayForm.DoesShowWithoutActivation);
                Assert.AreNotEqual(0, overlayForm.ExtendedStyle & 0x08000000);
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
            throw capturedException;
        }
    }

    private sealed class TestOverlayForm : OverlayForm
    {
        public bool DoesShowWithoutActivation => ShowWithoutActivation;

        public int ExtendedStyle => CreateParams.ExStyle;
    }
}
