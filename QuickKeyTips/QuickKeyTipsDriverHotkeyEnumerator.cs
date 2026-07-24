using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace QuickKeyTips;

public enum QuickKeyTipsDriverEnumerationMode
{
    None,
    OpenArkCompatible,
    Enhanced
}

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
    public const uint OpenArkPlaceholderIdentifierBase = 0x99887766;
    public const int MaximumVirtualKey = 0x80;
    public const uint IoctlEnumerateHotkeys = (0x8337u << 16) | (1u << 14) | (0x800u << 2);
    public const uint IoctlEnumerateHotkeysOpenArk = (0x8337u << 16) | (1u << 14) | (0x801u << 2);
    public const uint ResponseFlagOpenArkCompatible = 0x00000040;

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
    private const uint ResponseFlagTableFound = 0x00000001;
    private const uint ResponseFlagModuleFound = 0x00000004;
    private const uint ResponseFlagSectionFound = 0x00000008;
    private const uint ResponseFlagPointerTableFound = 0x00000010;
    private const uint ResponseFlagDynamicVirtualKeyFound = 0x00000020;
    private const uint ResponseFlagSessionExportFound = 0x00000080;
    private const uint ResponseFlagHkPatternFound = 0x00000100;
    private const uint ResponseFlagSessionTableCandidate = 0x00000200;
    private const int ResponseNodeShiftBits = 24;
    private const int MinimumPlaceholderCount = 12;

    public static bool TryEnumerate(
        out IReadOnlyList<QuickKeyTipsDriverHotkeyEntry> entries,
        out string unavailableReason)
    {
        return TryEnumerate(out entries, out unavailableReason, out _);
    }

    public static bool TryEnumerate(
        out IReadOnlyList<QuickKeyTipsDriverHotkeyEntry> entries,
        out string unavailableReason,
        out QuickKeyTipsDriverEnumerationMode mode)
    {
        entries = Array.Empty<QuickKeyTipsDriverHotkeyEntry>();
        unavailableReason = string.Empty;
        mode = QuickKeyTipsDriverEnumerationMode.None;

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

        if (TryEnumerateMode(
            driver,
            IoctlEnumerateHotkeysOpenArk,
            OpenArkPlaceholderIdentifierBase,
            requireOpenArkFlag: true,
            out entries,
            out string openArkReason))
        {
            mode = QuickKeyTipsDriverEnumerationMode.OpenArkCompatible;
            return true;
        }

        if (TryEnumerateMode(
            driver,
            IoctlEnumerateHotkeys,
            PlaceholderIdentifierBase,
            requireOpenArkFlag: false,
            out entries,
            out string enhancedReason))
        {
            mode = QuickKeyTipsDriverEnumerationMode.Enhanced;
            return true;
        }

        unavailableReason = CombineModeFailures(openArkReason, enhancedReason);
        return false;
    }

    public static string CombineModeFailures(string openArkReason, string enhancedReason)
    {
        return $"OpenArk 兼容路径：{openArkReason}；增强路径：{enhancedReason}";
    }

    private static bool TryEnumerateMode(
        SafeFileHandle driver,
        uint controlCode,
        uint placeholderIdentifierBase,
        bool requireOpenArkFlag,
        out IReadOnlyList<QuickKeyTipsDriverHotkeyEntry> entries,
        out string unavailableReason)
    {
        entries = Array.Empty<QuickKeyTipsDriverHotkeyEntry>();
        unavailableReason = string.Empty;
        var registeredPlaceholders = new List<int>(MaximumVirtualKey);
        try
        {
            RegisterPlaceholders(registeredPlaceholders, placeholderIdentifierBase);
            if (registeredPlaceholders.Count < MinimumPlaceholderCount)
            {
                unavailableReason =
                    $"仅注册成功 {registeredPlaceholders.Count} 个占位热键，少于定位所需的 {MinimumPlaceholderCount} 个";
                return false;
            }

            byte[] request = CreateRequest(registeredPlaceholders, placeholderIdentifierBase);
            var output = new byte[ResponseHeaderSize + (MaximumItemCount * ItemSize)];
            if (!DeviceIoControl(
                driver,
                controlCode,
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
                    1 or 50 when requireOpenArkFlag => "当前驱动不支持 OpenArk 兼容测试 IOCTL，请更新驱动",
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
            if (requireOpenArkFlag && (response.Flags & ResponseFlagOpenArkCompatible) == 0)
            {
                unavailableReason = "驱动响应缺少 OpenArk 兼容标志，请更新驱动";
                return false;
            }

            if ((response.Flags & ResponseFlagTableFound) == 0)
            {
                unavailableReason =
                    $"{DescribeLocationFailure(
                        response.Flags,
                        registeredPlaceholders.Count,
                        response.WindowsBuildNumber)}（本路径注册成功 {registeredPlaceholders.Count} 个占位热键）";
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
                UnregisterHotKey(
                    IntPtr.Zero,
                    ToHotkeyIdentifier(placeholderIdentifierBase, virtualKey));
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
        return CreateRequest(registeredVirtualKeys, PlaceholderIdentifierBase);
    }

    public static byte[] CreateRequest(
        IReadOnlyCollection<int> registeredVirtualKeys,
        uint placeholderIdentifierBase)
    {
        if (placeholderIdentifierBase != PlaceholderIdentifierBase &&
            placeholderIdentifierBase != OpenArkPlaceholderIdentifierBase)
        {
            throw new ArgumentOutOfRangeException(
                nameof(placeholderIdentifierBase),
                "占位热键 ID 基址必须使用 QuickKeyTips 或 OpenArk 兼容值。");
        }

        var request = new byte[RequestSize];
        BitConverter.GetBytes(ProtocolMagic).CopyTo(request, 0);
        BitConverter.GetBytes(ProtocolVersion).CopyTo(request, 4);
        BitConverter.GetBytes((ushort)RequestSize).CopyTo(request, 6);
        BitConverter.GetBytes(placeholderIdentifierBase).CopyTo(request, 8);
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
        bool openArkCompatible = (flags & ResponseFlagOpenArkCompatible) != 0;
        if ((flags & ResponseFlagModuleFound) == 0)
        {
            return $"驱动未在当前会话找到 win32k 模块（Windows Build {windowsBuild}）";
        }

        if ((flags & ResponseFlagSessionTableCandidate) != 0)
        {
            return $"驱动已通过 win32ksgd 获取当前会话状态，并由 HKInsertHashElement 指令特征定位到热键哈希表，但已注册占位节点未按 Windows 11 布局（VK 偏移 0x24、Next 偏移 0x30）匹配；当前 Windows Build {windowsBuild}";
        }

        if ((flags & ResponseFlagSessionExportFound) != 0 &&
            (flags & ResponseFlagHkPatternFound) == 0)
        {
            return $"驱动已找到 win32ksgd!SGDGetUserSessionState，但未在 win32kfull 可执行节唯一匹配 HKInsertHashElement 指令特征；当前 Windows Build {windowsBuild}";
        }

        if ((flags & ResponseFlagHkPatternFound) != 0)
        {
            return $"驱动已匹配 HKInsertHashElement 指令特征，但未能读取当前会话热键哈希表；当前 Windows Build {windowsBuild}";
        }

        if ((flags & ResponseFlagSectionFound) == 0)
        {
            return $"驱动已找到 win32k 模块，但未找到可扫描的数据节（Windows Build {windowsBuild}）";
        }

        if ((flags & ResponseFlagPointerTableFound) != 0)
        {
            if (openArkCompatible)
            {
                return $"驱动已找到连续 128 槽内核指针候选表，但 OpenArk 的 9 个固定样本未在 VK 偏移 0x1C 匹配；当前 Windows Build {windowsBuild}";
            }

            if ((flags & ResponseFlagDynamicVirtualKeyFound) != 0)
            {
                uint nodeShift = flags >> ResponseNodeShiftBits;
                uint virtualKeyOffset = 0x1Cu + nodeShift;
                return $"驱动已在节点偏移 0x{virtualKeyOffset:X} 找到 VK 字段，但候选表的占位 ID 或链指针布局仍不匹配；当前 Windows Build {windowsBuild}";
            }

            return $"驱动已找到 128 槽候选指针表，但样本节点的 VK 字段不匹配；当前 Windows Build {windowsBuild} 的节点布局可能已变化";
        }

        if (openArkCompatible)
        {
            return $"驱动已找到 win32k 数据节，但 OpenArk 的连续 128 个内核指针特征未匹配；已注册 {placeholderCount} 个占位热键，当前 Windows Build {windowsBuild}";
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

    private static void RegisterPlaceholders(
        List<int> registeredVirtualKeys,
        uint placeholderIdentifierBase)
    {
        for (int virtualKey = 1; virtualKey <= MaximumVirtualKey; virtualKey++)
        {
            if (RegisterHotKey(
                IntPtr.Zero,
                ToHotkeyIdentifier(placeholderIdentifierBase, virtualKey),
                ModAlt | ModNoRepeat,
                (uint)virtualKey))
            {
                registeredVirtualKeys.Add(virtualKey);
            }
        }
    }

    private static int ToHotkeyIdentifier(uint placeholderIdentifierBase, int virtualKey)
    {
        return unchecked((int)(placeholderIdentifierBase + (uint)virtualKey));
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
