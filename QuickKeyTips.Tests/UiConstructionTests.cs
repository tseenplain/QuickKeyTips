using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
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
                    @"C:\Temp\QuickKeyTips\shortcuts.json",
                    new OverlayStyleSettings
                    {
                        FontSize = 13F,
                        Margin = 28,
                        TransparentBackground = true
                    });
                using var processPickerForm = new ProcessPickerForm();
                using var overlayForm = new TestOverlayForm();

                Assert.AreEqual("QuickKeyTips 配置中心", configForm.Text);
                Assert.IsTrue(configForm.MinimumSize.Width >= 760);
                Assert.IsTrue(configForm.Controls.Count > 0);
                Assert.IsNotNull(configForm.Icon);
                Assert.AreEqual(13F, configForm.GetUpdatedOverlayStyle().FontSize);
                Assert.AreEqual(28, configForm.GetUpdatedOverlayStyle().Margin);
                Assert.IsTrue(configForm.GetUpdatedOverlayStyle().TransparentBackground);
                Assert.AreEqual("选择本地运行进程", processPickerForm.Text);
                Assert.IsTrue(processPickerForm.Controls.Count > 0);
                Assert.IsNotNull(processPickerForm.Icon);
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
            throw capturedException;
        }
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
