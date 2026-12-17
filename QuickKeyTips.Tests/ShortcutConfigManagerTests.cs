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

    [TestMethod]
    public void SaveAndLoadSettings_RoundTripsOverlayStyle()
    {
        var manager = new ShortcutConfigManager(temporaryDirectory);
        var input = new QuickKeyTipsSettings
        {
            Shortcuts = new Dictionary<string, string> { ["Editor"] = "Ctrl+Shift+S" },
            DisabledProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Editor" },
            ToggleDisplayHotkey = "Ctrl+Shift+K",
            OverlayStyle = new OverlayStyleSettings
            {
                StyleType = OverlayStyleType.Keycaps,
                BackgroundColor = "#123456",
                TransparentBackground = true,
                TextColor = "#FEDCBA",
                FontFamilyName = "  Consolas  ",
                FontSize = 12.5F,
                Opacity = 0.8,
                MaximumWidth = 640,
                Position = OverlayPosition.TopRight,
                Margin = 24
            }
        };

        manager.Save(input);
        QuickKeyTipsSettings result = manager.LoadSettings();

        Assert.AreEqual("Ctrl+Shift+S", result.Shortcuts["EDITOR.EXE"]);
        Assert.IsTrue(result.DisabledProcesses.Contains("EDITOR.EXE"));
        Assert.AreEqual("Ctrl+Shift+K", result.ToggleDisplayHotkey);
        Assert.AreEqual(OverlayStyleType.Keycaps, result.OverlayStyle.StyleType);
        Assert.AreEqual("#123456", result.OverlayStyle.BackgroundColor);
        Assert.IsTrue(result.OverlayStyle.TransparentBackground);
        Assert.AreEqual("#FEDCBA", result.OverlayStyle.TextColor);
        Assert.AreEqual("Consolas", result.OverlayStyle.FontFamilyName);
        Assert.AreEqual(12.5F, result.OverlayStyle.FontSize);
        Assert.AreEqual(0.8, result.OverlayStyle.Opacity);
        Assert.AreEqual(640, result.OverlayStyle.MaximumWidth);
        Assert.AreEqual(OverlayPosition.TopRight, result.OverlayStyle.Position);
        Assert.AreEqual(24, result.OverlayStyle.Margin);
    }

    [TestMethod]
    public void LoadSettings_WhenUsingLegacyDictionary_UsesDefaultOverlayStyle()
    {
        var manager = new ShortcutConfigManager(temporaryDirectory);
        File.WriteAllText(manager.ConfigPath, "{\"legacy\":\"Alt+L\"}");

        QuickKeyTipsSettings result = manager.LoadSettings();

        Assert.AreEqual("Alt+L", result.Shortcuts["LEGACY.EXE"]);
        Assert.AreEqual(OverlayStyleType.Compact, result.OverlayStyle.StyleType);
        Assert.AreEqual(OverlayPosition.BottomLeft, result.OverlayStyle.Position);
        Assert.AreEqual(string.Empty, result.OverlayStyle.FontFamilyName);
        Assert.AreEqual(OverlayStyleSettings.DefaultBackgroundColor, result.OverlayStyle.BackgroundColor);
        Assert.AreEqual(OverlayStyleSettings.DefaultTextColor, result.OverlayStyle.TextColor);
        Assert.IsFalse(result.OverlayStyle.TransparentBackground);
        Assert.AreEqual(0, result.DisabledProcesses.Count);
        Assert.AreEqual(QuickKeyTipsSettings.DefaultToggleDisplayHotkey, result.ToggleDisplayHotkey);
    }

    [TestMethod]
    public void LoadSettings_WhenHotkeyIsInvalid_UsesDefaultHotkey()
    {
        var manager = new ShortcutConfigManager(temporaryDirectory);
        manager.Save(new QuickKeyTipsSettings
        {
            Shortcuts = new Dictionary<string, string> { ["editor"] = "Ctrl+S" },
            ToggleDisplayHotkey = "invalid"
        });

        QuickKeyTipsSettings result = manager.LoadSettings();

        Assert.AreEqual(QuickKeyTipsSettings.DefaultToggleDisplayHotkey, result.ToggleDisplayHotkey);
    }

    [TestMethod]
    public void LoadSettingsFromFile_LoadsImportedSettingsWithoutChangingCurrentPath()
    {
        string importedPath = Path.Combine(temporaryDirectory, "imported.json");
        File.WriteAllText(
            importedPath,
            "{\"shortcuts\":{\"paint\":\"Ctrl+S\"},\"toggleDisplayHotkey\":\"Ctrl+Alt+P\"}");

        QuickKeyTipsSettings result = ShortcutConfigManager.LoadSettingsFromFile(importedPath);

        Assert.AreEqual("Ctrl+S", result.Shortcuts["PAINT.EXE"]);
        Assert.AreEqual("Ctrl+Alt+P", result.ToggleDisplayHotkey);
    }

    [TestMethod]
    public void OverlayStyleNormalize_ClampsValuesAndRepairsColors()
    {
        var input = new OverlayStyleSettings
        {
            BackgroundColor = "not-a-color",
            TextColor = "red",
            FontSize = 100F,
            Opacity = 0.1,
            MaximumWidth = 20,
            Margin = 999
        };

        OverlayStyleSettings result = input.Normalize();

        Assert.AreEqual(OverlayStyleSettings.DefaultBackgroundColor, result.BackgroundColor);
        Assert.AreEqual("#FF0000", result.TextColor);
        Assert.AreEqual(32F, result.FontSize);
        Assert.AreEqual(0.3, result.Opacity);
        Assert.AreEqual(280, result.MaximumWidth);
        Assert.AreEqual(120, result.Margin);
    }
}
