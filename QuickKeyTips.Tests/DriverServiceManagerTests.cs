using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class DriverServiceManagerTests
{
    [TestMethod]
    public void GetDriverPath_UsesApplicationDirectoryAndExpectedFileName()
    {
        string path = DriverServiceManager.GetDriverPath();

        Assert.AreEqual(
            DriverServiceManager.DriverFileName,
            Path.GetFileName(path),
            StringComparer.OrdinalIgnoreCase);
        Assert.AreEqual(
            Path.GetFullPath(AppContext.BaseDirectory),
            Path.GetDirectoryName(path) + Path.DirectorySeparatorChar,
            StringComparer.OrdinalIgnoreCase);
    }

    [TestMethod]
    public void GetStatus_ReturnsStableDescriptionWithoutChangingService()
    {
        QuickKeyTipsDriverStatus status = DriverServiceManager.GetStatus();

        Assert.IsFalse(string.IsNullOrWhiteSpace(status.Description));
        Assert.AreEqual(DriverServiceManager.GetDriverPath(), status.DriverPath);
    }

    [DataTestMethod]
    [DataRow(577, "测试签名模式")]
    [DataRow(1275, "安全策略阻止")]
    [DataRow(2, "（2）")]
    public void FormatDriverStartError_ReturnsActionableMessage(int error, string expectedText)
    {
        StringAssert.Contains(DriverServiceManager.FormatDriverStartError(error), expectedText);
    }
}
