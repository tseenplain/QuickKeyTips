using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace QuickKeyTips;

/// <summary>
/// 读取 QuickKeyTips 自有内核驱动返回的版本化热键快照。
/// </summary>
public static class QuickKeyTipsDriverHotkeyEnumerator
{
    public const uint ProtocolMagic = 0x48544B51;
    public const ushort ProtocolVersion = 2;
    public const int RequestSize = 32;
    public const int ResponseHeaderSize = 24;
    public const int ItemSize = 92;
    public const int MaximumItemCount = 1024;
    public const int PlaceholderIdentifierBase = 0x6200;
    public const int MaximumVirtualKey = 0x80;

    private const string DevicePath = @"\\.\QuickKeyTipsDrv";
    private const uint GenericRead = 0x80000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private const uint IoctlEnumerateHotkeys = (0x8337u << 16) | (1u << 14) | (0x800u << 2);
    private const uint ResponseFlagTableFound = 0x00000001;
    private const uint ResponseFlagModuleFound = 0x00000004;
    private const uint ResponseFlagSectionFound = 0x00000008;
    private const uint ResponseFlagPointerTableFound = 0x00000010;
    private const uint ResponseFlagDynamicVirtualKeyFound = 0x00000020;
    private const int ResponseNodeShiftBits = 24;
    private const int MinimumPlaceholderCount = 12;

    public static bool TryEnumerate(
        out IReadOnlyList<QuickKeyTipsDriverHotkeyEntry> entries,
        out string unavailableReason)
    {
        entries = Array.Empty<QuickKeyTipsDriverHotkeyEntry>();
        unavailableReason = string.Empty;

        using SafeFileHandle driver = CreateFile(
            DevicePath,
            GenericRead,
            FileShareRead | FileShareWrite,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero);
        if (driver.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            unavailableReason = error switch
            {
                2 or 3 => "QuickKeyTipsDrv 未加载",
                5 => "QuickKeyTipsDrv 已加载，但当前进程不是管理员或无权访问",
                _ => $"无法连接 QuickKeyTipsDrv：{new Win32Exception(error).Message}"
            };
            return false;
        }

        var registeredPlaceholders = new List<int>(MaximumVirtualKey);
        try
        {
            RegisterPlaceholders(registeredPlaceholders);
            if (registeredPlaceholders.Count < MinimumPlaceholderCount)
            {
                unavailableReason =
                    $"仅注册成功 {registeredPlaceholders.Count} 个占位热键，少于定位所需的 {MinimumPlaceholderCount} 个";
                return false;
            }

            byte[] request = CreateRequest(registeredPlaceholders);
            var output = new byte[ResponseHeaderSize + (MaximumItemCount * ItemSize)];
            if (!DeviceIoControl(
                driver,
                IoctlEnumerateHotkeys,
                request,
                request.Length,
                output,
                output.Length,
                out int returnedSize,
                IntPtr.Zero))
            {
                int error = Marshal.GetLastWin32Error();
                unavailableReason = error switch
                {
                    1168 => "驱动未能在当前 Windows 会话中定位热键表",
                    50 => "当前 Windows 版本不受自有驱动支持",
                    _ => $"QuickKeyTipsDrv 枚举失败：{new Win32Exception(error).Message}"
                };
                return false;
            }

            if (returnedSize < ResponseHeaderSize || returnedSize > output.Length)
            {
                unavailableReason = $"QuickKeyTipsDrv 返回了异常的数据长度：{returnedSize}";
                return false;
            }

            QuickKeyTipsDriverHotkeyResponse response = ParseResponse(output.AsSpan(0, returnedSize));
            if ((response.Flags & ResponseFlagTableFound) == 0)
            {
                unavailableReason = DescribeLocationFailure(
                    response.Flags,
                    registeredPlaceholders.Count,
                    response.WindowsBuildNumber);
                return false;
            }

            entries = response.Entries;
            return true;
        }
        catch (InvalidDataException ex)
        {
            unavailableReason = $"QuickKeyTipsDrv 返回数据无效：{ex.Message}";
            return false;
        }
        finally
        {
            foreach (int virtualKey in registeredPlaceholders)
            {
                UnregisterHotKey(IntPtr.Zero, PlaceholderIdentifierBase + virtualKey);
            }
        }
    }

    public static QuickKeyTipsDriverHotkeyResponse ParseResponse(ReadOnlySpan<byte> response)
    {
        if (response.Length < ResponseHeaderSize)
        {
            throw new InvalidDataException("响应缺少协议头。");
        }

        uint magic = BitConverter.ToUInt32(response[..4]);
        ushort version = BitConverter.ToUInt16(response.Slice(4, 2));
        ushort headerSize = BitConverter.ToUInt16(response.Slice(6, 2));
        uint itemSize = BitConverter.ToUInt32(response.Slice(8, 4));
        uint count = BitConverter.ToUInt32(response.Slice(12, 4));
        uint flags = BitConverter.ToUInt32(response.Slice(16, 4));
        uint windowsBuild = BitConverter.ToUInt32(response.Slice(20, 4));

        if (magic != ProtocolMagic)
        {
            throw new InvalidDataException($"协议 Magic 0x{magic:X8} 不匹配。");
        }

        if (version != ProtocolVersion || headerSize != ResponseHeaderSize || itemSize != ItemSize)
        {
            throw new InvalidDataException(
                $"协议结构不兼容：版本 {version}，头 {headerSize}，条目 {itemSize}。");
        }

        if (count > MaximumItemCount)
        {
            throw new InvalidDataException($"条目数量 {count} 超过上限 {MaximumItemCount}。");
        }

        int expectedSize = checked(ResponseHeaderSize + ((int)count * ItemSize));
        if (response.Length != expectedSize)
        {
            throw new InvalidDataException(
                $"响应长度不匹配，需要 {expectedSize} 字节，实际 {response.Length} 字节。");
        }

        var entries = new List<QuickKeyTipsDriverHotkeyEntry>((int)count);
        for (int index = 0; index < count; index++)
        {
            ReadOnlySpan<byte> item = response.Slice(ResponseHeaderSize + (index * ItemSize), ItemSize);
            int nameLength = item.Slice(28, 64).IndexOf((byte)0);
            if (nameLength < 0)
            {
                nameLength = 64;
            }

            entries.Add(new QuickKeyTipsDriverHotkeyEntry(
                Encoding.ASCII.GetString(item.Slice(28, nameLength)),
                BitConverter.ToUInt64(item.Slice(20, 8)),
                BitConverter.ToUInt16(item[..2]),
                BitConverter.ToUInt16(item.Slice(2, 2)),
                BitConverter.ToUInt32(item.Slice(4, 4)),
                BitConverter.ToUInt32(item.Slice(8, 4)),
                BitConverter.ToUInt32(item.Slice(12, 4)),
                BitConverter.ToUInt32(item.Slice(16, 4))));
        }

        return new QuickKeyTipsDriverHotkeyResponse(windowsBuild, flags, entries);
    }

    public static byte[] CreateRequest(IReadOnlyCollection<int> registeredVirtualKeys)
    {
        var request = new byte[RequestSize];
        BitConverter.GetBytes(ProtocolMagic).CopyTo(request, 0);
        BitConverter.GetBytes(ProtocolVersion).CopyTo(request, 4);
        BitConverter.GetBytes((ushort)RequestSize).CopyTo(request, 6);
        BitConverter.GetBytes((uint)PlaceholderIdentifierBase).CopyTo(request, 8);
        BitConverter.GetBytes((ushort)ModAlt).CopyTo(request, 12);
        BitConverter.GetBytes((ushort)ModNoRepeat).CopyTo(request, 14);
        foreach (int virtualKey in registeredVirtualKeys)
        {
            if (virtualKey < 1 || virtualKey > MaximumVirtualKey)
            {
                throw new ArgumentOutOfRangeException(
                   nameof(registeredVirtualKeys),
                    $"占位虚拟键必须位于 1 到 {MaximumVirtualKey}。");
            }

            int slot = virtualKey & 0x7F;
            request[16 + (slot >> 3)] |= (byte)(1 << (slot & 7));
        }

        return request;
    }

    public static string DescribeLocationFailure(uint flags, int placeholderCount, uint windowsBuild)
    {
        if ((flags & ResponseFlagModuleFound) == 0)
        {
            return $"驱动未在当前会话找到 win32k 模块（Windows Build {windowsBuild}）";
        }

        if ((flags & ResponseFlagSectionFound) == 0)
        {
            return $"驱动已找到 win32k 模块，但未找到可扫描的数据节（Windows Build {windowsBuild}）";
        }

        if ((flags & ResponseFlagPointerTableFound) != 0)
        {
            if ((flags & ResponseFlagDynamicVirtualKeyFound) != 0)
            {
                uint nodeShift = flags >> ResponseNodeShiftBits;
                uint virtualKeyOffset = 0x1Cu + nodeShift;
                return $"驱动已在节点偏移 0x{virtualKeyOffset:X} 找到 VK 字段，但候选表的占位 ID 或链指针布局仍不匹配；当前 Windows Build {windowsBuild}";
            }

            return $"驱动已找到 128 槽候选指针表，但样本节点的 VK 字段不匹配；当前 Windows Build {windowsBuild} 的节点布局可能已变化";
        }

        return $"驱动已找到 win32k 数据节，但 {placeholderCount} 个已注册占位热键未匹配内部表；当前 Windows Build {windowsBuild} 的内部布局可能已变化";
    }

    public static string FormatShortcut(uint modifiers, uint virtualKey)
    {
        Keys keyData = (Keys)(virtualKey & (uint)Keys.KeyCode);
        if ((modifiers & ModControl) != 0)
        {
            keyData |= Keys.Control;
        }

        if ((modifiers & ModAlt) != 0)
        {
            keyData |= Keys.Alt;
        }

        if ((modifiers & ModShift) != 0)
        {
            keyData |= Keys.Shift;
        }

        string keyText = ShortcutKeyFormatter.TryFormat(keyData, out string shortcut)
            ? shortcut
            : $"VK 0x{virtualKey:X2}";
        return (modifiers & ModWin) != 0 ? $"Win+{keyText}" : keyText;
    }

    private static void RegisterPlaceholders(List<int> registeredVirtualKeys)
    {
        for (int virtualKey = 1; virtualKey <= MaximumVirtualKey; virtualKey++)
        {
            if (RegisterHotKey(
                IntPtr.Zero,
                PlaceholderIdentifierBase + virtualKey,
                ModAlt | ModNoRepeat,
                (uint)virtualKey))
            {
                registeredVirtualKeys.Add(virtualKey);
            }
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle device,
        uint controlCode,
        byte[] inputBuffer,
        int inputBufferSize,
        byte[] outputBuffer,
        int outputBufferSize,
        out int bytesReturned,
        IntPtr overlapped);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(
        IntPtr windowHandle,
        int identifier,
        uint modifiers,
        uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr windowHandle, int identifier);
}

public sealed record QuickKeyTipsDriverHotkeyResponse(
    uint WindowsBuildNumber,
    uint Flags,
    IReadOnlyList<QuickKeyTipsDriverHotkeyEntry> Entries);

public readonly record struct QuickKeyTipsDriverHotkeyEntry(
    string ProcessName,
    ulong WindowHandle,
    ushort Modifiers,
    ushort AdditionalModifiers,
    uint VirtualKey,
    uint Identifier,
    uint ProcessId,
    uint ThreadId);
