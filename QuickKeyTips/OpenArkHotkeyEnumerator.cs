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
/// 读取已加载 OpenArkDrv 驱动公开的热键枚举接口。
/// 不负责安装或启动第三方驱动，驱动不可用时由调用方降级到注册探测。
/// </summary>
public static class OpenArkHotkeyEnumerator
{
    private const string DevicePath = @"\\.\OpenArkDrv";
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const int ErrorMoreData = 234;
    private const int HotkeyEnumOperation = 0;
    private const int PlaceholderIdentifier = unchecked((int)0x99887766);
    private const int MaximumVirtualKey = 0x80;
    private const int ItemSize = 96;
    private const int MaximumItemCount = 1024;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private const uint IoctlArkHotkey = (41827u << 16) | (0x900u << 2);

    public static bool TryEnumerate(
        out IReadOnlyList<OpenArkHotkeyEntry> entries,
        out string unavailableReason)
    {
        entries = Array.Empty<OpenArkHotkeyEntry>();
        unavailableReason = string.Empty;

        using SafeFileHandle driver = CreateFile(
            DevicePath,
            GenericRead | GenericWrite,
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
                2 or 3 => "未检测到已加载的 OpenArkDrv 驱动",
                5 => "OpenArkDrv 已加载，但当前进程无权访问",
                _ => $"无法连接 OpenArkDrv：{new Win32Exception(error).Message}"
            };
            return false;
        }

        var registeredPlaceholders = new List<int>(MaximumVirtualKey);
        try
        {
            RegisterPlaceholders(registeredPlaceholders);
            byte[] input = BitConverter.GetBytes(HotkeyEnumOperation);
            bool firstCallSucceeded = DeviceIoControl(
                driver,
                IoctlArkHotkey,
                input,
                input.Length,
                null,
                0,
                out int requiredSize,
                IntPtr.Zero);
            int error = Marshal.GetLastWin32Error();
            if (!firstCallSucceeded && error != ErrorMoreData)
            {
                unavailableReason = $"OpenArkDrv 枚举失败：{new Win32Exception(error).Message}";
                return false;
            }

            if (requiredSize == 0)
            {
                entries = Array.Empty<OpenArkHotkeyEntry>();
                return true;
            }

            int maximumResponseSize = sizeof(uint) + (MaximumItemCount * ItemSize);
            if (requiredSize < sizeof(uint) || requiredSize > maximumResponseSize)
            {
                unavailableReason = $"OpenArkDrv 返回了异常的缓冲区大小：{requiredSize}";
                return false;
            }

            var output = new byte[requiredSize];
            if (!DeviceIoControl(
                driver,
                IoctlArkHotkey,
                input,
                input.Length,
                output,
                output.Length,
                out int returnedSize,
                IntPtr.Zero))
            {
                error = Marshal.GetLastWin32Error();
                unavailableReason = $"OpenArkDrv 读取失败：{new Win32Exception(error).Message}";
                return false;
            }

            if (returnedSize < sizeof(uint) || returnedSize > output.Length)
            {
                unavailableReason = $"OpenArkDrv 返回了异常的数据长度：{returnedSize}";
                return false;
            }

            entries = ParseResponse(output.AsSpan(0, returnedSize));
            return true;
        }
        catch (InvalidDataException ex)
        {
            unavailableReason = $"OpenArkDrv 返回数据无效：{ex.Message}";
            return false;
        }
        finally
        {
            foreach (int virtualKey in registeredPlaceholders)
            {
                UnregisterHotKey(IntPtr.Zero, PlaceholderIdentifier + virtualKey);
            }
        }
    }

    /// <summary>
    /// 解析 OpenArk HOTKEY_INFO 的 pack(1) 二进制布局。
    /// 此方法保持公开，以便不依赖内核驱动执行本地单元测试。
    /// </summary>
    public static IReadOnlyList<OpenArkHotkeyEntry> ParseResponse(ReadOnlySpan<byte> response)
    {
        if (response.Length < sizeof(uint))
        {
            throw new InvalidDataException("响应缺少条目数量。");
        }

        uint count = BitConverter.ToUInt32(response[..sizeof(uint)]);
        if (count > MaximumItemCount)
        {
            throw new InvalidDataException($"条目数量 {count} 超过上限 {MaximumItemCount}。");
        }

        int expectedSize = checked(sizeof(uint) + ((int)count * ItemSize));
        if (response.Length < expectedSize)
        {
            throw new InvalidDataException($"响应被截断，需要 {expectedSize} 字节，实际 {response.Length} 字节。");
        }

        var entries = new List<OpenArkHotkeyEntry>((int)count);
        for (int index = 0; index < count; index++)
        {
            ReadOnlySpan<byte> item = response.Slice(sizeof(uint) + (index * ItemSize), ItemSize);
            int nameLength = item[..64].IndexOf((byte)0);
            if (nameLength < 0)
            {
                nameLength = 64;
            }

            string processName = Encoding.ASCII.GetString(item[..nameLength]);
            entries.Add(new OpenArkHotkeyEntry(
                processName,
                BitConverter.ToUInt32(item.Slice(64, 4)),
                BitConverter.ToUInt16(item.Slice(68, 2)),
                BitConverter.ToUInt16(item.Slice(70, 2)),
                BitConverter.ToUInt32(item.Slice(72, 4)),
                BitConverter.ToUInt32(item.Slice(76, 4)),
                BitConverter.ToUInt32(item.Slice(80, 4)),
                BitConverter.ToUInt32(item.Slice(84, 4)),
                BitConverter.ToUInt64(item.Slice(88, 8))));
        }

        return entries;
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
                PlaceholderIdentifier + virtualKey,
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
        byte[]? outputBuffer,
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

public readonly record struct OpenArkHotkeyEntry(
    string ProcessName,
    uint WindowHandle,
    ushort Modifiers,
    ushort AdditionalModifiers,
    uint VirtualKey,
    uint Identifier,
    uint ProcessId,
    uint ThreadId,
    ulong KernelObject);
