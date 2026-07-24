using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class SingleInstanceGuardTests
{
    [TestMethod]
    public void TryAcquire_WhenNameIsAlreadyHeld_ReturnsFalse()
    {
        string mutexName = CreateMutexName();

        Assert.IsTrue(SingleInstanceGuard.TryAcquire(mutexName, out SingleInstanceGuard? first));
        Assert.IsNotNull(first);
        using (first)
        {
            Assert.IsFalse(SingleInstanceGuard.TryAcquire(mutexName, out SingleInstanceGuard? second));
            Assert.IsNull(second);
        }
    }

    [TestMethod]
    public void Dispose_ReleasesNameForLaterAcquisition()
    {
        string mutexName = CreateMutexName();

        Assert.IsTrue(SingleInstanceGuard.TryAcquire(mutexName, out SingleInstanceGuard? first));
        Assert.IsNotNull(first);
        first.Dispose();
        first.Dispose();

        Assert.IsTrue(SingleInstanceGuard.TryAcquire(mutexName, out SingleInstanceGuard? second));
        Assert.IsNotNull(second);
        second.Dispose();
    }

    [TestMethod]
    public void TryAcquire_WhenNameIsBlank_ThrowsArgumentException()
    {
        Assert.ThrowsException<ArgumentException>(
            () => SingleInstanceGuard.TryAcquire(" ", out _));
    }

    private static string CreateMutexName()
    {
        return $@"Local\QuickKeyTips.Tests.{Guid.NewGuid():N}";
    }
}
