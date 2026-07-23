using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace QuickKeyTips;

/// <summary>
/// 负责快捷键配置的规范化、持久化与默认值创建。
/// </summary>
public sealed class ShortcutConfigManager
{
    private const string ConfigFileName = "shortcuts.json";
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    public ShortcutConfigManager(string? configDirectory = null)
    {
        ConfigDirectory = configDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "QuickKeyTips");
        ConfigPath = Path.Combine(ConfigDirectory, ConfigFileName);
    }

    public string ConfigDirectory { get; }
    public string ConfigPath { get; }

    /// <summary>加载配置；格式错误时保留原文件并向调用方报告异常。</summary>
    public Dictionary<string, string> Load()
    {
        if (!File.Exists(ConfigPath))
        {
            Dictionary<string, string> defaults = CreateDefaults();
            Save(defaults);
            return defaults;
        }

        try
        {
            string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
            Dictionary<string, string>? data = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (data is null)
            {
                throw new InvalidDataException("配置内容不能为空。");
            }

            return Normalize(data);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"配置文件格式错误，原文件已保留：{ConfigPath}", ex);
        }
    }

    /// <summary>使用同目录临时文件保存，避免写入中断留下半个 JSON 文件。</summary>
    public void Save(IReadOnlyDictionary<string, string> data)
    {
        Directory.CreateDirectory(ConfigDirectory);
        Dictionary<string, string> normalized = Normalize(data);
        string json = JsonSerializer.Serialize(normalized, SerializerOptions);
        string temporaryPath = $"{ConfigPath}.{Guid.NewGuid():N}.tmp";

        try
        {
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));
            File.Move(temporaryPath, ConfigPath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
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

    private static Dictionary<string, string> Normalize(IEnumerable<KeyValuePair<string, string>> data)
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
