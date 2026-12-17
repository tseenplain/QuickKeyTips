using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace QuickKeyTips;

/// <summary>
/// 负责快捷键与提示样式配置的规范化、持久化和旧格式兼容。
/// </summary>
public sealed class ShortcutConfigManager
{
    private const string ConfigFileName = "shortcuts.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public ShortcutConfigManager(string? configDirectory = null)
    {
        ConfigDirectory = configDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "QuickKeyTips");
        ConfigPath = Path.Combine(ConfigDirectory, ConfigFileName);
    }

    public string ConfigDirectory { get; }

    public string ConfigPath { get; }

    /// <summary>加载完整设置；纯字典旧配置会自动映射到新模型。</summary>
    public QuickKeyTipsSettings LoadSettings()
    {
        if (!File.Exists(ConfigPath))
        {
            QuickKeyTipsSettings defaults = CreateDefaultSettings();
            Save(defaults);
            return defaults;
        }

        try
        {
            return LoadSettingsFromFile(ConfigPath);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException(
                $"配置文件格式错误，原文件已保留：{ConfigPath}",
                ex);
        }
    }

    /// <summary>读取指定配置文件，用于配置中心导入但不立即覆盖当前配置。</summary>
    public static QuickKeyTipsSettings LoadSettingsFromFile(string path)
    {
        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("配置根节点必须是 JSON 对象。");
            }

            bool isStructuredSettings = document.RootElement
                .EnumerateObject()
                .Any(property => property.Name.Equals(
                    "shortcuts",
                    StringComparison.OrdinalIgnoreCase));

            QuickKeyTipsSettings settings;
            if (isStructuredSettings)
            {
                settings = JsonSerializer.Deserialize<QuickKeyTipsSettings>(
                    json,
                    SerializerOptions) ?? throw new InvalidDataException("配置内容不能为空。");
            }
            else
            {
                Dictionary<string, string> shortcuts =
                    JsonSerializer.Deserialize<Dictionary<string, string>>(
                        json,
                        SerializerOptions) ?? throw new InvalidDataException("配置内容不能为空。");
                settings = new QuickKeyTipsSettings { Shortcuts = shortcuts };
            }

            return Normalize(settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(
                $"配置文件格式错误：{path}",
                ex);
        }
    }

    /// <summary>保留原快捷键字典读取接口。</summary>
    public Dictionary<string, string> Load()
    {
        return LoadSettings().Shortcuts;
    }

    /// <summary>保留原快捷键字典保存接口，使用默认提示样式。</summary>
    public void Save(IReadOnlyDictionary<string, string> data)
    {
        Save(new QuickKeyTipsSettings
        {
            Shortcuts = new Dictionary<string, string>(
                data,
                StringComparer.OrdinalIgnoreCase)
        });
    }

    /// <summary>使用同目录临时文件保存，避免写入中断留下半个 JSON 文件。</summary>
    public void Save(QuickKeyTipsSettings settings)
    {
        SaveSettingsToFile(ConfigPath, settings);
    }

    internal static void SaveSettingsToFile(string path, QuickKeyTipsSettings settings)
    {
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        QuickKeyTipsSettings normalized = Normalize(settings);
        string json = JsonSerializer.Serialize(normalized, SerializerOptions);
        string temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));
            File.Move(temporaryPath, path, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public static QuickKeyTipsSettings CreateDefaultSettings()
    {
        return new QuickKeyTipsSettings
        {
            Shortcuts = CreateDefaults(),
            OverlayStyle = new OverlayStyleSettings()
        };
    }

    public static Dictionary<string, string> CreateDefaults()
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["notepad.exe"] = "Ctrl+S: 保存\nCtrl+O: 打开",
            ["explorer.exe"] = "Alt+D: 地址栏\nF2: 重命名",
            ["chrome.exe"] = "Ctrl+T: 新标签页\nCtrl+W: 关闭标签",
            ["msedge.exe"] = "Ctrl+T: 新标签页\nCtrl+Shift+T: 恢复关闭标签"
        };
    }

    public static string NormalizeProcessName(string processName)
    {
        string normalized = processName.Trim();
        return normalized.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : normalized + ".exe";
    }

    private static QuickKeyTipsSettings Normalize(QuickKeyTipsSettings settings)
    {
        Dictionary<string, string> shortcuts = NormalizeShortcuts(
            settings.Shortcuts ?? new Dictionary<string, string>());
        return new QuickKeyTipsSettings
        {
            Shortcuts = shortcuts,
            DisabledProcesses = NormalizeDisabledProcesses(
                settings.DisabledProcesses,
                shortcuts),
            ToggleDisplayHotkey = NormalizeToggleDisplayHotkey(settings.ToggleDisplayHotkey),
            OverlayStyle = (settings.OverlayStyle ?? new OverlayStyleSettings()).Normalize()
        };
    }

    private static HashSet<string> NormalizeDisabledProcesses(
        IEnumerable<string>? disabledProcesses,
        IReadOnlyDictionary<string, string> shortcuts)
    {
        return (disabledProcesses ?? Array.Empty<string>())
            .Where(processName => !string.IsNullOrWhiteSpace(processName))
            .Select(NormalizeProcessName)
            .Where(shortcuts.ContainsKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static string NormalizeToggleDisplayHotkey(string? shortcut)
    {
        return GlobalHotkey.TryParse(shortcut, out _)
            ? shortcut!.Trim()
            : QuickKeyTipsSettings.DefaultToggleDisplayHotkey;
    }

    private static Dictionary<string, string> NormalizeShortcuts(
        IEnumerable<KeyValuePair<string, string>> data)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string processName, string tips) in data)
        {
            if (!string.IsNullOrWhiteSpace(processName))
            {
                result[NormalizeProcessName(processName)] = tips ?? string.Empty;
            }
        }

        return result;
    }
}
