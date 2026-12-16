using Microsoft.Win32.SafeHandles;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace QuickKeyTips;

public enum QuickKeyTipsDriverState
{
    BinaryMissing,
    NotInstalled,
    Stopped,
    StartPending,
    StopPending,
    Running,
    AccessDenied,
    Unknown
}

public sealed record QuickKeyTipsDriverStatus(
    QuickKeyTipsDriverState State,
    string Description,
    string DriverPath);

/// <summary>
/// 使用 Windows 服务控制管理器按需加载和卸载自有内核驱动。
/// </summary>
public static class DriverServiceManager
{
    public const string ServiceName = "QuickKeyTipsDrv";
    public const string DriverFileName = "QuickKeyTipsDrv.sys";
    public const string WaitForProcessArgument = "--wait-for-process";

    private const uint ScManagerConnect = 0x0001;
    private const uint ScManagerCreateService = 0x0002;
    private const uint ServiceQueryStatus = 0x0004;
    private const uint ServiceStart = 0x0010;
    private const uint ServiceStop = 0x0020;
    private const uint Delete = 0x00010000;
    private const uint ServiceKernelDriver = 0x00000001;
    private const uint ServiceDemandStart = 0x00000003;
    private const uint ServiceErrorNormal = 0x00000001;
    private const uint ServiceControlStop = 0x00000001;
    private const uint ServiceStopped = 0x00000001;
    private const uint ServiceStartPending = 0x00000002;
    private const uint ServiceStopPending = 0x00000003;
    private const uint ServiceRunning = 0x00000004;
    private const int ErrorAccessDenied = 5;
    private const int ErrorServiceAlreadyRunning = 1056;
    private const int ErrorServiceDoesNotExist = 1060;
    private const int ErrorServiceNotActive = 1062;
    private const int ErrorServiceMarkedForDelete = 1072;
    private const int ErrorInvalidImageHash = 577;
    private const int ErrorDriverBlocked = 1275;

    public static string GetDriverPath()
    {
        return Path.Combine(AppContext.BaseDirectory, DriverFileName);
    }

    public static bool RestartAsAdministrator(out string message)
    {
        string? executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            message = "无法定位 QuickKeyTips 程序路径，无法请求管理员重启。";
            return false;
        }

        try
        {
            using Process currentProcess = Process.GetCurrentProcess();
            Process.Start(new ProcessStartInfo
            {
                FileName = executablePath,
                Arguments = $"{WaitForProcessArgument} {currentProcess.Id}",
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true,
                Verb = "runas"
            });
            message = "正在以管理员身份重启 QuickKeyTips。";
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            message = "已取消管理员重启。";
            return false;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            message = $"无法以管理员身份重启 QuickKeyTips：{ex.Message}";
            return false;
        }
    }

    public static bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static QuickKeyTipsDriverStatus GetStatus()
    {
        string driverPath = GetDriverPath();
        if (!File.Exists(driverPath))
        {
            return new QuickKeyTipsDriverStatus(
                QuickKeyTipsDriverState.BinaryMissing,
                $"未找到 {DriverFileName}",
                driverPath);
        }

        using SafeServiceHandle manager = OpenSCManager(null, null, ScManagerConnect);
        if (manager.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            return CreateErrorStatus(error, driverPath, "无法打开服务控制管理器");
        }

        using SafeServiceHandle service = OpenService(manager, ServiceName, ServiceQueryStatus);
        if (service.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            if (error == ErrorServiceDoesNotExist)
            {
                return new QuickKeyTipsDriverStatus(
                    QuickKeyTipsDriverState.NotInstalled,
                    "驱动尚未加载",
                    driverPath);
            }

            return CreateErrorStatus(error, driverPath, "无法查询驱动服务");
        }

        if (!QueryServiceStatus(service, out ServiceStatus status))
        {
            return CreateErrorStatus(Marshal.GetLastWin32Error(), driverPath, "无法读取驱动状态");
        }

        return status.CurrentState switch
        {
            ServiceStopped => new(QuickKeyTipsDriverState.Stopped, "驱动服务已停止", driverPath),
            ServiceStartPending => new(QuickKeyTipsDriverState.StartPending, "驱动正在启动", driverPath),
            ServiceStopPending => new(QuickKeyTipsDriverState.StopPending, "驱动正在停止", driverPath),
            ServiceRunning => new(QuickKeyTipsDriverState.Running, "驱动已加载", driverPath),
            _ => new(QuickKeyTipsDriverState.Unknown, $"驱动状态：{status.CurrentState}", driverPath)
        };
    }

    public static bool Load(out string message)
    {
        string driverPath = GetDriverPath();
        if (!File.Exists(driverPath))
        {
            message = $"未找到驱动文件：{driverPath}";
            return false;
        }

        if (!IsAdministrator())
        {
            message = "加载内核驱动需要以管理员身份运行 QuickKeyTips。";
            return false;
        }

        using SafeServiceHandle manager = OpenSCManager(
            null,
            null,
            ScManagerConnect | ScManagerCreateService);
        if (manager.IsInvalid)
        {
            message = FormatError("无法打开服务控制管理器", Marshal.GetLastWin32Error());
            return false;
        }

        using SafeServiceHandle service = OpenOrCreateService(manager, driverPath, out int error);
        if (service.IsInvalid)
        {
            message = FormatError("无法创建或打开驱动服务", error);
            return false;
        }

        if (!StartService(service, 0, IntPtr.Zero))
        {
            error = Marshal.GetLastWin32Error();
            if (error != ErrorServiceAlreadyRunning)
            {
                message = FormatDriverStartError(error);
                return false;
            }
        }

        message = "QuickKeyTipsDrv 已加载。";
        return true;
    }

    public static bool Unload(out string message)
    {
        if (!IsAdministrator())
        {
            message = "卸载内核驱动需要以管理员身份运行 QuickKeyTips。";
            return false;
        }

        using SafeServiceHandle manager = OpenSCManager(null, null, ScManagerConnect);
        if (manager.IsInvalid)
        {
            message = FormatError("无法打开服务控制管理器", Marshal.GetLastWin32Error());
            return false;
        }

        using SafeServiceHandle service = OpenService(
            manager,
            ServiceName,
            ServiceStop | ServiceQueryStatus | Delete);
        if (service.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            if (error == ErrorServiceDoesNotExist)
            {
                message = "驱动服务未安装。";
                return true;
            }

            message = FormatError("无法打开驱动服务", error);
            return false;
        }

        if (!ControlService(service, ServiceControlStop, out _))
        {
            int error = Marshal.GetLastWin32Error();
            if (error != ErrorServiceNotActive)
            {
                message = FormatError("驱动停止失败", error);
                return false;
            }
        }

        if (!DeleteService(service))
        {
            int error = Marshal.GetLastWin32Error();
            if (error != ErrorServiceMarkedForDelete)
            {
                message = FormatError("驱动服务清理失败", error);
                return false;
            }
        }

        message = "QuickKeyTipsDrv 已卸载并移除服务。";
        return true;
    }

    private static SafeServiceHandle OpenOrCreateService(
        SafeServiceHandle manager,
        string driverPath,
        out int error)
    {
        uint access = ServiceStart | ServiceStop | ServiceQueryStatus | Delete;
        SafeServiceHandle service = OpenService(manager, ServiceName, access);
        if (!service.IsInvalid)
        {
            error = 0;
            return service;
        }

        error = Marshal.GetLastWin32Error();
        if (error != ErrorServiceDoesNotExist)
        {
            return service;
        }

        service.Dispose();
        service = CreateService(
            manager,
            ServiceName,
            "QuickKeyTips Hotkey Enumerator Driver",
            access,
            ServiceKernelDriver,
            ServiceDemandStart,
            ServiceErrorNormal,
            driverPath,
            null,
            IntPtr.Zero,
            null,
            null,
            null);
        error = service.IsInvalid ? Marshal.GetLastWin32Error() : 0;
        return service;
    }

    private static QuickKeyTipsDriverStatus CreateErrorStatus(
        int error,
        string path,
        string operation)
    {
        QuickKeyTipsDriverState state = error == ErrorAccessDenied
            ? QuickKeyTipsDriverState.AccessDenied
            : QuickKeyTipsDriverState.Unknown;
        return new QuickKeyTipsDriverStatus(state, FormatError(operation, error), path);
    }

    private static string FormatError(string operation, int error)
    {
        return $"{operation}：{new Win32Exception(error).Message}（{error}）";
    }

    public static string FormatDriverStartError(int error)
    {
        return error switch
        {
            ErrorInvalidImageHash =>
                "驱动签名无法验证（577）。自用测试驱动需要受信任的测试证书、Windows 测试签名模式并重启。",
            ErrorDriverBlocked =>
                "驱动被 Windows 安全策略阻止（1275）。请检查内存完整性和易受攻击驱动阻止记录。",
            _ => FormatError("驱动启动失败", error)
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
    }

    private sealed class SafeServiceHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        private SafeServiceHandle()
            : base(true)
        {
        }

        protected override bool ReleaseHandle()
        {
            return CloseServiceHandle(handle);
        }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeServiceHandle OpenSCManager(
        string? machineName,
        string? databaseName,
        uint desiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeServiceHandle OpenService(
        SafeServiceHandle manager,
        string serviceName,
        uint desiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeServiceHandle CreateService(
        SafeServiceHandle manager,
        string serviceName,
        string displayName,
        uint desiredAccess,
        uint serviceType,
        uint startType,
        uint errorControl,
        string binaryPathName,
        string? loadOrderGroup,
        IntPtr tagId,
        string? dependencies,
        string? serviceStartName,
        string? password);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool StartService(
        SafeServiceHandle service,
        int argumentCount,
        IntPtr arguments);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ControlService(
        SafeServiceHandle service,
        uint control,
        out ServiceStatus status);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryServiceStatus(
        SafeServiceHandle service,
        out ServiceStatus status);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteService(SafeServiceHandle service);

    [DllImport("advapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr serviceHandle);
}
