using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class GlobalHotkeyScannerTests
{
    [TestMethod]
    public void GetCommonCandidates_ReturnsUniqueExpectedCombinations()
    {
        var candidates = GlobalHotkeyScanner.GetCommonCandidates();

        Assert.IsTrue(candidates.Contains("Ctrl+A"));
        Assert.IsTrue(candidates.Contains("Ctrl+Alt+Q"));
        Assert.IsTrue(candidates.Contains("Alt+Shift+F12"));
        Assert.IsTrue(candidates.Contains("Ctrl+Shift+Delete"));
        Assert.IsTrue(candidates.Contains("Win+L"));
        Assert.IsTrue(candidates.Contains("Win+Shift+F12"));
        Assert.AreEqual(
            candidates.Count,
            candidates.Distinct(System.StringComparer.OrdinalIgnoreCase).Count());
    }

    [TestMethod]
    public async Task ScanAsync_ReturnsResultsForConcurrentRequests()
    {
        var results = await Task.WhenAll(GlobalHotkeyScanner.ScanAsync(), GlobalHotkeyScanner.ScanAsync())
            .WaitAsync(TimeSpan.FromSeconds(15));

        foreach (GlobalHotkeyScanResult result in results)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(result.Detail));
            if (result.Mode == GlobalHotkeyScanMode.RegistrationProbe)
            {
                Assert.AreEqual(GlobalHotkeyScanner.GetCommonCandidates().Count, result.CandidateCount);
            }
        }
    }
}
