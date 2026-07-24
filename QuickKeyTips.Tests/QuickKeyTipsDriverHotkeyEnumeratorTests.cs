using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class QuickKeyTipsDriverHotkeyEnumeratorTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [TestCategory("DriverIntegration")]
    public void TryEnumerate_LoadedDriver_ExecutesRealLocator()
    {
        if (!string.Equals(
            Environment.GetEnvironmentVariable("QKT_DRIVER_INTEGRATION"),
            "1",
            StringComparison.Ordinal))
        {
            return;
        }

        bool success = QuickKeyTipsDriverHotkeyEnumerator.TryEnumerate(
            out var entries,
            out string reason,
            out QuickKeyTipsDriverEnumerationMode mode);
        TestContext.WriteLine(
            $"success={success}; mode={mode}; count={entries.Count}; reason={reason}");
        foreach (QuickKeyTipsDriverHotkeyEntry entry in entries)
        {
            TestContext.WriteLine(
                $"{QuickKeyTipsDriverHotkeyEnumerator.FormatShortcut(entry.Modifiers, entry.VirtualKey)} | {entry.ProcessName} | PID={entry.ProcessId} | TID={entry.ThreadId} | HWND=0x{entry.WindowHandle:X}");
        }

        Assert.IsTrue(success, reason);
        Assert.AreEqual(QuickKeyTipsDriverEnumerationMode.OpenArkCompatible, mode);
        Assert.IsTrue(entries.Count > 0, "驱动已定位热键表，但没有返回任何真实占用项。");
        Assert.IsTrue(entries.All(entry => entry.VirtualKey <= byte.MaxValue));
        Assert.IsTrue(
            entries.Any(entry =>
                entry.ProcessId != 0 &&
                !string.IsNullOrWhiteSpace(entry.ProcessName)),
            "驱动返回了热键，但没有解析到任何占用进程。");
    }

    [TestMethod]
    public void CreateRequest_EncodesProtocolAndRegisteredSlotBitmap()
    {
        byte[] request = QuickKeyTipsDriverHotkeyEnumerator.CreateRequest(new[] { 1, 5, 128 });

        Assert.AreEqual(QuickKeyTipsDriverHotkeyEnumerator.RequestSize, request.Length);
        Assert.AreEqual(QuickKeyTipsDriverHotkeyEnumerator.ProtocolMagic, BitConverter.ToUInt32(request, 0));
        Assert.AreEqual(QuickKeyTipsDriverHotkeyEnumerator.ProtocolVersion, BitConverter.ToUInt16(request, 4));
        Assert.AreEqual((ushort)QuickKeyTipsDriverHotkeyEnumerator.RequestSize, BitConverter.ToUInt16(request, 6));
        Assert.AreEqual((uint)QuickKeyTipsDriverHotkeyEnumerator.PlaceholderIdentifierBase, BitConverter.ToUInt32(request, 8));
        Assert.AreEqual((byte)0x23, request[16]);
        Assert.IsTrue(request.AsSpan(17).ToArray().All(value => value == 0));
    }

    [TestMethod]
    public void CreateRequest_OpenArkMode_EncodesOriginalIdentifierBase()
    {
        byte[] request = QuickKeyTipsDriverHotkeyEnumerator.CreateRequest(
            new[] { 5, 10, 45 },
            QuickKeyTipsDriverHotkeyEnumerator.OpenArkPlaceholderIdentifierBase);

        Assert.AreEqual(
            QuickKeyTipsDriverHotkeyEnumerator.OpenArkPlaceholderIdentifierBase,
            BitConverter.ToUInt32(request, 8));
        Assert.AreEqual((byte)0x20, request[16]);
        Assert.AreEqual((byte)0x04, request[17]);
        Assert.AreEqual((byte)0x20, request[21]);
    }

    [TestMethod]
    public void IoctlValues_UseAdjacentProtocolFunctions()
    {
        Assert.AreEqual(0x83376000u, QuickKeyTipsDriverHotkeyEnumerator.IoctlEnumerateHotkeys);
        Assert.AreEqual(0x83376004u, QuickKeyTipsDriverHotkeyEnumerator.IoctlEnumerateHotkeysOpenArk);
    }

    [TestMethod]
    public void CombineModeFailures_LabelsBothLocatorResults()
    {
        string reason = QuickKeyTipsDriverHotkeyEnumerator.CombineModeFailures(
            "固定样本不匹配",
            "动态偏移不匹配");

        StringAssert.Contains(reason, "OpenArk 兼容路径：固定样本不匹配");
        StringAssert.Contains(reason, "增强路径：动态偏移不匹配");
    }

    [TestMethod]
    public void CreateRequest_OutOfRangeVirtualKey_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            QuickKeyTipsDriverHotkeyEnumerator.CreateRequest(new[] { 129 }));
    }

    [DataTestMethod]
    [DataRow(0u, "win32k 模块")]
    [DataRow(0x00000004u, "数据节")]
    [DataRow(0x0000000Cu, "内部布局可能已变化")]
    [DataRow(0x0000001Cu, "候选指针表")]
    [DataRow(0x00000084u, "HKInsertHashElement")]
    [DataRow(0x00000184u, "当前会话热键哈希表")]
    [DataRow(0x00000384u, "VK 偏移 0x24")]
    [DataRow(0x0800003Cu, "偏移 0x24")]
    [DataRow(0xE000003Cu, "偏移 0xFC")]
    public void DescribeLocationFailure_ReportsFailedLocatorStage(uint flags, string expectedText)
    {
        string reason = QuickKeyTipsDriverHotkeyEnumerator.DescribeLocationFailure(flags, 37, 22631);

        StringAssert.Contains(reason, expectedText);
        StringAssert.Contains(reason, "22631");
    }

    [DataTestMethod]
    [DataRow(0x0000004Cu, "连续 128 个内核指针")]
    [DataRow(0x0000005Cu, "VK 偏移 0x1C")]
    public void DescribeLocationFailure_OpenArkMode_ReportsOriginalAlgorithmStage(
        uint flags,
        string expectedText)
    {
        string reason = QuickKeyTipsDriverHotkeyEnumerator.DescribeLocationFailure(flags, 126, 22631);

        StringAssert.Contains(reason, expectedText);
        StringAssert.Contains(reason, "22631");
    }

    [TestMethod]
    public void ParseResponse_ValidVersionedItem_ReturnsAllFields()
    {
        byte[] response = CreateResponse(1, flags: 1, windowsBuild: 26100);
        Span<byte> item = response.AsSpan(
            QuickKeyTipsDriverHotkeyEnumerator.ResponseHeaderSize,
            QuickKeyTipsDriverHotkeyEnumerator.ItemSize);
        BitConverter.GetBytes((ushort)0x0003).CopyTo(item);
        BitConverter.GetBytes((ushort)0x4000).CopyTo(item[2..]);
        BitConverter.GetBytes((uint)'Q').CopyTo(item[4..]);
        BitConverter.GetBytes(17u).CopyTo(item[8..]);
        BitConverter.GetBytes(1234u).CopyTo(item[12..]);
        BitConverter.GetBytes(5678u).CopyTo(item[16..]);
        BitConverter.GetBytes(0x0000000012345678ul).CopyTo(item[20..]);
        Encoding.ASCII.GetBytes("notepad.exe").CopyTo(item[28..]);

        QuickKeyTipsDriverHotkeyResponse parsed =
            QuickKeyTipsDriverHotkeyEnumerator.ParseResponse(response);
        QuickKeyTipsDriverHotkeyEntry entry = parsed.Entries[0];

        Assert.AreEqual(26100u, parsed.WindowsBuildNumber);
        Assert.AreEqual(1u, parsed.Flags);
        Assert.AreEqual("notepad.exe", entry.ProcessName);
        Assert.AreEqual(0x0000000012345678ul, entry.WindowHandle);
        Assert.AreEqual((ushort)0x0003, entry.Modifiers);
        Assert.AreEqual((ushort)0x4000, entry.AdditionalModifiers);
        Assert.AreEqual((uint)'Q', entry.VirtualKey);
        Assert.AreEqual(17u, entry.Identifier);
        Assert.AreEqual(1234u, entry.ProcessId);
        Assert.AreEqual(5678u, entry.ThreadId);
    }

    [DataTestMethod]
    [DataRow(0x0003u, 0x51u, "Ctrl+Alt+Q")]
    [DataRow(0x000Cu, 0x7Bu, "Win+Shift+F12")]
    [DataRow(0x0002u, 0xBFu, "Ctrl+/")]
    public void FormatShortcut_FormatsDriverModifiers(uint modifiers, uint virtualKey, string expected)
    {
        Assert.AreEqual(
            expected,
            QuickKeyTipsDriverHotkeyEnumerator.FormatShortcut(modifiers, virtualKey));
    }

    [TestMethod]
    public void ParseResponse_WrongMagic_ThrowsInvalidDataException()
    {
        byte[] response = CreateResponse(0, flags: 1, windowsBuild: 26100);
        response[0] = 0;

        Assert.ThrowsException<InvalidDataException>(() =>
            QuickKeyTipsDriverHotkeyEnumerator.ParseResponse(response));
    }

    [TestMethod]
    public void ParseResponse_IncompatibleVersion_ThrowsInvalidDataException()
    {
        byte[] response = CreateResponse(0, flags: 1, windowsBuild: 26100);
        BitConverter.GetBytes((ushort)(QuickKeyTipsDriverHotkeyEnumerator.ProtocolVersion + 1))
            .CopyTo(response, 4);

        Assert.ThrowsException<InvalidDataException>(() =>
            QuickKeyTipsDriverHotkeyEnumerator.ParseResponse(response));
    }

    [TestMethod]
    public void ParseResponse_TruncatedItem_ThrowsInvalidDataException()
    {
        byte[] response = CreateResponse(1, flags: 1, windowsBuild: 26100)[..^1];

        Assert.ThrowsException<InvalidDataException>(() =>
            QuickKeyTipsDriverHotkeyEnumerator.ParseResponse(response));
    }

    [TestMethod]
    public void ParseResponse_ExcessiveCount_ThrowsInvalidDataException()
    {
        byte[] response = CreateResponse(0, flags: 1, windowsBuild: 26100);
        BitConverter.GetBytes(1025u).CopyTo(response, 12);

        Assert.ThrowsException<InvalidDataException>(() =>
            QuickKeyTipsDriverHotkeyEnumerator.ParseResponse(response));
    }

    private static byte[] CreateResponse(uint count, uint flags, uint windowsBuild)
    {
        var response = new byte[
            QuickKeyTipsDriverHotkeyEnumerator.ResponseHeaderSize +
            (count * QuickKeyTipsDriverHotkeyEnumerator.ItemSize)];
        BitConverter.GetBytes(QuickKeyTipsDriverHotkeyEnumerator.ProtocolMagic).CopyTo(response, 0);
        BitConverter.GetBytes(QuickKeyTipsDriverHotkeyEnumerator.ProtocolVersion).CopyTo(response, 4);
        BitConverter.GetBytes((ushort)QuickKeyTipsDriverHotkeyEnumerator.ResponseHeaderSize).CopyTo(response, 6);
        BitConverter.GetBytes((uint)QuickKeyTipsDriverHotkeyEnumerator.ItemSize).CopyTo(response, 8);
        BitConverter.GetBytes(count).CopyTo(response, 12);
        BitConverter.GetBytes(flags).CopyTo(response, 16);
        BitConverter.GetBytes(windowsBuild).CopyTo(response, 20);
        return response;
    }
}
