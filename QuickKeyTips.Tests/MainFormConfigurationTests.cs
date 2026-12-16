using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class MainFormConfigurationTests
{
    private const int ProbeId = 0x7040;

    [TestMethod]
    public void Startup_WithMalformedConfiguration_KeepsOriginalFileAndCreatesTrayWindow()
    {
        WithTemporaryConfiguration(manager =>
        {
            const string malformed = "{\"shortcuts\":";
            File.WriteAllText(manager.ConfigPath, malformed);

            using var mainForm = new MainForm(manager);

            Assert.IsTrue(mainForm.IsHandleCreated);
            Assert.AreEqual(malformed, File.ReadAllText(manager.ConfigPath));
        });
    }

    [TestMethod]
    public void ApplySettings_WithOccupiedHotkey_KeepsPreviousBindingAndSavedSettings()
    {
        WithTemporaryConfiguration(manager =>
        {
            const string original = "Ctrl+Alt+Shift+F6";
            const string replacement = "Ctrl+Alt+Shift+F7";
            manager.Save(new QuickKeyTipsSettings { ToggleDisplayHotkey = original });
            using var mainForm = new MainForm(manager);
            AssertHotkeyRegistered(original);

            var candidate = new QuickKeyTipsSettings { ToggleDisplayHotkey = replacement };
            Assert.IsTrue(GlobalHotkey.Register(IntPtr.Zero, ProbeId, replacement));
            try
            {
                Assert.IsFalse(mainForm.TryApplySettings(candidate, save: true));
                Assert.AreEqual(original, manager.LoadSettings().ToggleDisplayHotkey);
                AssertHotkeyRegistered(original);
            }
            finally
            {
                GlobalHotkey.Unregister(IntPtr.Zero, ProbeId);
            }

            Assert.IsTrue(mainForm.TryApplySettings(candidate, save: true));
            Assert.AreEqual(replacement, manager.LoadSettings().ToggleDisplayHotkey);
            AssertHotkeyRegistered(replacement);
            AssertHotkeyAvailable(original);
        });
    }

    [TestMethod]
    public void ApplySettings_WhenSaveFails_ReleasesNewBindingAndKeepsPreviousBinding()
    {
        WithTemporaryConfiguration(manager =>
        {
            const string original = "Ctrl+Alt+Shift+F8";
            const string replacement = "Ctrl+Alt+Shift+F9";
            manager.Save(new QuickKeyTipsSettings { ToggleDisplayHotkey = original });
            using var mainForm = new MainForm(manager);
            AssertHotkeyRegistered(original);

            // 用同名目录阻止文件替换，验证新热键注册成功后的保存失败路径。
            File.Delete(manager.ConfigPath);
            Directory.CreateDirectory(manager.ConfigPath);
            var candidate = new QuickKeyTipsSettings { ToggleDisplayHotkey = replacement };
            try
            {
                mainForm.TryApplySettings(candidate, save: true);
                Assert.Fail("配置写入应失败。");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AssertHotkeyRegistered(original);
                AssertHotkeyAvailable(replacement);
            }
        });
    }

    private static void AssertHotkeyRegistered(string shortcut)
    {
        bool available = GlobalHotkey.Register(IntPtr.Zero, ProbeId + 1, shortcut);
        if (available)
        {
            GlobalHotkey.Unregister(IntPtr.Zero, ProbeId + 1);
        }

        Assert.IsFalse(available, $"{shortcut} 应保留注册。");
    }

    private static void AssertHotkeyAvailable(string shortcut)
    {
        Assert.IsTrue(GlobalHotkey.Register(IntPtr.Zero, ProbeId + 1, shortcut), $"{shortcut} 应可重新注册。");
        GlobalHotkey.Unregister(IntPtr.Zero, ProbeId + 1);
    }

    private static void WithTemporaryConfiguration(Action<ShortcutConfigManager> test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                DirectoryInfo directory = Directory.CreateTempSubdirectory("QuickKeyTipsTests-");
                try
                {
                    test(new ShortcutConfigManager(directory.FullName));
                }
                finally
                {
                    directory.Delete(recursive: true);
                }
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(10)), "配置测试超时。");
        failure?.Throw();
    }
}
