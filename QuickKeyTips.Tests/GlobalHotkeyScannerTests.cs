using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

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
}
