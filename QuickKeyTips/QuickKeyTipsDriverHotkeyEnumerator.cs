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
    public const ushort ProtocolVersion = 1;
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
            var output = new byte[ResponseHeaderSize + (MaximumItemCount * ItemSize)];
            if (!DeviceIoControl(
                driver,
                IoctlEnumerateHotkeys,
                IntPtr.Zero,
                0,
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
                unavailableReason = "QuickKeyTipsDrv 未确认热键表位置";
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
        IntPtr inputBuffer,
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
