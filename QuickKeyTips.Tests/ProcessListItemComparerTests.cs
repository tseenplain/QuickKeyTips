using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Windows.Forms;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class ProcessListItemComparerTests
{
    [TestMethod]
    public void Compare_ProcessName_UsesRequestedDirection()
    {
        ListViewItem alpha = CreateItem("alpha.exe", "Alpha window");
        ListViewItem beta = CreateItem("Beta.exe", "Beta window");

        var ascending = new ProcessListItemComparer(0, SortOrder.Ascending);
        var descending = new ProcessListItemComparer(0, SortOrder.Descending);

        Assert.IsTrue(ascending.Compare(alpha, beta) < 0);
        Assert.IsTrue(descending.Compare(alpha, beta) > 0);
    }

    [TestMethod]
    public void Compare_WindowTitle_UsesProcessNameAsTieBreaker()
    {
        ListViewItem beta = CreateItem("Beta.exe", "同一个窗口");
        ListViewItem alpha = CreateItem("alpha.exe", "同一个窗口");

        var comparer = new ProcessListItemComparer(1, SortOrder.Ascending);

        Assert.IsTrue(comparer.Compare(beta, alpha) > 0);
    }

    [TestMethod]
    public void Compare_MissingSubItem_SortsAsEmptyText()
    {
        var missing = new ListViewItem("alpha.exe");
        ListViewItem known = CreateItem("beta.exe", "窗口");

        var comparer = new ProcessListItemComparer(1, SortOrder.Ascending);

        Assert.IsTrue(comparer.Compare(missing, known) < 0);
    }

    [TestMethod]
    public void Constructor_InvalidColumnOrDirection_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => new ProcessListItemComparer(-1, SortOrder.Ascending));
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => new ProcessListItemComparer(ProcessListItemComparer.ColumnCount, SortOrder.Ascending));
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => new ProcessListItemComparer(0, SortOrder.None));
    }

    private static ListViewItem CreateItem(string processName, string windowTitle)
    {
        return new ListViewItem(new[] { processName, windowTitle });
    }
}
