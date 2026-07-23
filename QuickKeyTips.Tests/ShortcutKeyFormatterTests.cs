using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Windows.Forms;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class ShortcutKeyFormatterTests
{
    [TestMethod]
    public void TryFormat_Combination_ReturnsReadableShortcut()
    {
        bool formatted = ShortcutKeyFormatter.TryFormat(
            Keys.Control | Keys.Shift | Keys.S,
            out string shortcut);

        Assert.IsTrue(formatted);
        Assert.AreEqual("Ctrl+Shift+S", shortcut);
    }

    [DataTestMethod]
    [DataRow(Keys.Control | Keys.D7, "Ctrl+7")]
    [DataRow(Keys.Alt | Keys.NumPad3, "Alt+Num3")]
    [DataRow(Keys.Control | Keys.OemQuestion, "Ctrl+/")]
    public void TryFormat_NumberAndOemKeys_ReturnExpectedText(Keys keyData, string expected)
    {
        Assert.IsTrue(ShortcutKeyFormatter.TryFormat(keyData, out string shortcut));
        Assert.AreEqual(expected, shortcut);
    }

    [DataTestMethod]
    [DataRow(Keys.ControlKey)]
    [DataRow(Keys.ShiftKey)]
    [DataRow(Keys.Menu)]
    public void TryFormat_ModifierOnly_ReturnsFalse(Keys keyData)
    {
        Assert.IsFalse(ShortcutKeyFormatter.TryFormat(keyData, out string shortcut));
        Assert.AreEqual(string.Empty, shortcut);
    }
}
