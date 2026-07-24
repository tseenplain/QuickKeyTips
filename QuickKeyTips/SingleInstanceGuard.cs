using System;
using System.Threading;

namespace QuickKeyTips;

public sealed class SingleInstanceGuard : IDisposable
{
    public const string ApplicationMutexName = @"Global\QuickKeyTips.SingleInstance";

    private readonly Mutex mutex;
    private bool ownsMutex;

    private SingleInstanceGuard(Mutex mutex)
    {
        this.mutex = mutex;
        ownsMutex = true;
    }

    public static bool TryAcquire(out SingleInstanceGuard? guard)
    {
        return TryAcquire(ApplicationMutexName, out guard);
    }

    public static bool TryAcquire(string mutexName, out SingleInstanceGuard? guard)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mutexName);

        // 命名互斥锁由首个进程持有，后续进程只保留临时句柄用于判断。
        var candidate = new Mutex(
            initiallyOwned: true,
            mutexName,
            out bool createdNew);
        if (!createdNew)
        {
            candidate.Dispose();
            guard = null;
            return false;
        }

        guard = new SingleInstanceGuard(candidate);
        return true;
    }

    public void Dispose()
    {
        if (!ownsMutex)
        {
            return;
        }

        ownsMutex = false;
        try
        {
            mutex.ReleaseMutex();
        }
        finally
        {
            mutex.Dispose();
        }
    }
}
