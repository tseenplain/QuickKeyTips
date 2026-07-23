using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class LocalProcessCatalogTests
{
    [TestMethod]
    public void Search_MatchesNameAndWindowTitleAndRemovesDuplicates()
    {
        var processes = new List<LocalProcessInfo>
        {
            new("editor.exe", string.Empty),
            new("EDITOR.EXE", "Project Alpha"),
            new("browser.exe", "Documentation")
        };

        IReadOnlyList<LocalProcessInfo> all = LocalProcessCatalog.Search(processes, string.Empty);
        IReadOnlyList<LocalProcessInfo> titleMatches = LocalProcessCatalog.Search(processes, "alpha");

        Assert.AreEqual(2, all.Count);
        Assert.AreEqual("browser.exe", all[0].ProcessName);
        Assert.AreEqual("Project Alpha", all[1].WindowTitle);
        Assert.AreEqual(1, titleMatches.Count);
        Assert.AreEqual("Project Alpha", titleMatches[0].WindowTitle);
    }

    [TestMethod]
    public void GetRunningProcesses_ReturnsNormalizedUniqueNames()
    {
        IReadOnlyList<LocalProcessInfo> processes = LocalProcessCatalog.GetRunningProcesses();

        Assert.IsTrue(processes.Count > 0);
        Assert.IsTrue(processes.All(process => process.ProcessName.EndsWith(".exe")));
        Assert.AreEqual(
            processes.Count,
            processes.Select(process => process.ProcessName).Distinct(System.StringComparer.OrdinalIgnoreCase).Count());
    }
}
