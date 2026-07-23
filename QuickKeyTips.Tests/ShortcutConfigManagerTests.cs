using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;

namespace QuickKeyTips.Tests;

[TestClass]
public sealed class ShortcutConfigManagerTests
{
    private string temporaryDirectory = null!;

    [TestInitialize]
    public void Initialize()
    {
        temporaryDirectory = Path.Combine(
            Path.GetTempPath(),
            "QuickKeyTips.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporaryDirectory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(temporaryDirectory))
        {
            Directory.Delete(temporaryDirectory, true);
        }
    }

    [TestMethod]
    public void Load_WhenFileDoesNotExist_CreatesDefaultConfig()
    {
        var manager = new ShortcutConfigManager(temporaryDirectory);

        Dictionary<string, string> result = manager.Load();

        Assert.IsTrue(File.Exists(manager.ConfigPath));
        Assert.IsTrue(result.ContainsKey("NOTEPAD.EXE"));
        Assert.AreEqual(4, result.Count);
    }

    [TestMethod]
    public void SaveAndLoad_NormalizesNamesAndUsesCaseInsensitiveLookup()
    {
        var manager = new ShortcutConfigManager(temporaryDirectory);
        var input = new Dictionary<string, string>
        {
            ["  MyEditor  "] = "Ctrl+S: 保存"
        };

        manager.Save(input);
        Dictionary<string, string> result = manager.Load();

        Assert.AreEqual("Ctrl+S: 保存", result["MYEDITOR.EXE"]);
        Assert.AreEqual(0, Directory.GetFiles(temporaryDirectory, "*.tmp").Length);
    }

    [TestMethod]
    public void Load_WhenJsonIsInvalid_PreservesOriginalFile()
    {
        var manager = new ShortcutConfigManager(temporaryDirectory);
        const string invalidJson = "{ invalid json";
        File.WriteAllText(manager.ConfigPath, invalidJson);

        Assert.ThrowsException<InvalidDataException>(() => manager.Load());
        Assert.AreEqual(invalidJson, File.ReadAllText(manager.ConfigPath));
    }

    [TestMethod]
    public void NormalizeProcessName_AppendsExtensionOnlyOnce()
    {
        Assert.AreEqual("notepad.exe", ShortcutConfigManager.NormalizeProcessName(" notepad "));
        Assert.AreEqual("NOTEPAD.EXE", ShortcutConfigManager.NormalizeProcessName("NOTEPAD.EXE"));
    }
}
