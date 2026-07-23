using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Text;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class OpenArkHotkeyEnumeratorTests
{
    [TestMethod]
    public void ParseResponse_ValidPackedItem_ReturnsAllFields()
    {
        byte[] response = CreateResponse(1);
        Span<byte> item = response.AsSpan(4, 96);
        Encoding.ASCII.GetBytes("notepad.exe").CopyTo(item);
        BitConverter.GetBytes(0x00123456u).CopyTo(item[64..]);
        BitConverter.GetBytes((ushort)0x0003).CopyTo(item[68..]);
        BitConverter.GetBytes((ushort)0x4000).CopyTo(item[70..]);
        BitConverter.GetBytes((uint)'Q').CopyTo(item[72..]);
        BitConverter.GetBytes(17u).CopyTo(item[76..]);
        BitConverter.GetBytes(1234u).CopyTo(item[80..]);
        BitConverter.GetBytes(5678u).CopyTo(item[84..]);
        BitConverter.GetBytes(0xFFFF800012345678ul).CopyTo(item[88..]);

        OpenArkHotkeyEntry entry = OpenArkHotkeyEnumerator.ParseResponse(response)[0];

        Assert.AreEqual("notepad.exe", entry.ProcessName);
        Assert.AreEqual(0x00123456u, entry.WindowHandle);
        Assert.AreEqual((ushort)0x0003, entry.Modifiers);
        Assert.AreEqual((ushort)0x4000, entry.AdditionalModifiers);
        Assert.AreEqual((uint)'Q', entry.VirtualKey);
        Assert.AreEqual(17u, entry.Identifier);
        Assert.AreEqual(1234u, entry.ProcessId);
        Assert.AreEqual(5678u, entry.ThreadId);
        Assert.AreEqual(0xFFFF800012345678ul, entry.KernelObject);
    }

    [DataTestMethod]
    [DataRow(0x0003u, 0x51u, "Ctrl+Alt+Q")]
    [DataRow(0x000Cu, 0x7Bu, "Win+Shift+F12")]
    [DataRow(0x0002u, 0xBFu, "Ctrl+/")]
    public void FormatShortcut_FormatsOpenArkModifiers(uint modifiers, uint virtualKey, string expected)
    {
        Assert.AreEqual(expected, OpenArkHotkeyEnumerator.FormatShortcut(modifiers, virtualKey));
    }

    [TestMethod]
    public void ParseResponse_TruncatedItem_ThrowsInvalidDataException()
    {
        byte[] response = CreateResponse(1)[..99];

        Assert.ThrowsException<InvalidDataException>(() =>
            OpenArkHotkeyEnumerator.ParseResponse(response));
    }

    [TestMethod]
    public void ParseResponse_ExcessiveCount_ThrowsInvalidDataException()
    {
        byte[] response = BitConverter.GetBytes(1025u);

        Assert.ThrowsException<InvalidDataException>(() =>
            OpenArkHotkeyEnumerator.ParseResponse(response));
    }

    private static byte[] CreateResponse(uint count)
    {
        var response = new byte[4 + (count * 96)];
        BitConverter.GetBytes(count).CopyTo(response, 0);
        return response;
    }
}
