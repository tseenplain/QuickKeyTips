using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Windows.Forms;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class GlobalHotkeyTests
{
    [DataTestMethod]
    [DataRow("Ctrl+Alt+Q", Keys.Q)]
    [DataRow("Ctrl+Shift+7", Keys.D7)]
    [DataRow("Alt+Num3", Keys.NumPad3)]
    [DataRow("Ctrl+/", Keys.OemQuestion)]
    [DataRow("Win+L", Keys.L)]
    public void TryParse_ValidShortcut_ReturnsBinding(string shortcut, Keys expectedKey)
    {
        Assert.IsTrue(GlobalHotkey.TryParse(shortcut, out GlobalHotkeyBinding binding));
        Assert.AreEqual(expectedKey, binding.Key);
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("Q")]
    [DataRow("Ctrl")]
    [DataRow("Ctrl+Ctrl+Q")]
    [DataRow("Meta+Q")]
    [DataRow("Ctrl+LControlKey")]
    public void TryParse_InvalidShortcut_ReturnsFalse(string shortcut)
    {
        Assert.IsFalse(GlobalHotkey.TryParse(shortcut, out _));
    }
}
