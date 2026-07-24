using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Windows.Forms;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class GlobalHotkeyListItemComparerTests
{
    [TestMethod]
    public void Compare_TextColumn_UsesRequestedDirection()
    {
        ListViewItem alpha = CreateItem("Alt+A", "alpha.exe", "20", "30", "0x10", "驱动");
        ListViewItem beta = CreateItem("Ctrl+B", "Beta.exe", "10", "40", "0x20", "探测");

        var ascending = new GlobalHotkeyListItemComparer(1, SortOrder.Ascending);
        var descending = new GlobalHotkeyListItemComparer(1, SortOrder.Descending);

        Assert.IsTrue(ascending.Compare(alpha, beta) < 0);
        Assert.IsTrue(descending.Compare(alpha, beta) > 0);
    }

    [TestMethod]
    public void Compare_ProcessAndThreadIds_UsesDecimalNumbers()
    {
        ListViewItem ten = CreateItem("Ctrl+A", "a.exe", "10", "10", "0x10", "驱动");
        ListViewItem two = CreateItem("Ctrl+B", "b.exe", "2", "2", "0x20", "驱动");

        Assert.IsTrue(new GlobalHotkeyListItemComparer(2, SortOrder.Ascending).Compare(ten, two) > 0);
        Assert.IsTrue(new GlobalHotkeyListItemComparer(3, SortOrder.Ascending).Compare(ten, two) > 0);
    }

    [TestMethod]
    public void Compare_WindowHandle_UsesHexadecimalNumber()
    {
        ListViewItem sixteen = CreateItem("Ctrl+A", "a.exe", "1", "1", "0x0000000000000010", "驱动");
        ListViewItem two = CreateItem("Ctrl+B", "b.exe", "2", "2", "0x0000000000000002", "驱动");

        var comparer = new GlobalHotkeyListItemComparer(4, SortOrder.Ascending);

        Assert.IsTrue(comparer.Compare(sixteen, two) > 0);
    }

    [TestMethod]
    public void Compare_MissingNumericValue_SortsBeforeNumberInAscendingOrder()
    {
        ListViewItem missing = CreateItem("Ctrl+A", "未知", string.Empty, string.Empty, string.Empty, "探测");
        ListViewItem known = CreateItem("Ctrl+B", "known.exe", "1", "2", "0x3", "驱动");

        var comparer = new GlobalHotkeyListItemComparer(2, SortOrder.Ascending);

        Assert.IsTrue(comparer.Compare(missing, known) < 0);
    }

    [TestMethod]
    public void Constructor_InvalidColumnOrDirection_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => new GlobalHotkeyListItemComparer(-1, SortOrder.Ascending));
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => new GlobalHotkeyListItemComparer(0, SortOrder.None));
    }

    private static ListViewItem CreateItem(
        string shortcut,
        string process,
        string processId,
        string threadId,
        string windowHandle,
        string source)
    {
        return new ListViewItem(new[]
        {
            shortcut,
            process,
            processId,
            threadId,
            windowHandle,
            source
        });
    }
}
