using System;
using System.Collections.Generic;
using System.Drawing;

namespace QuickKeyTips;

public sealed class QuickKeyTipsSettings
{
    public const string DefaultToggleDisplayHotkey = "Ctrl+Alt+Q";

    public Dictionary<string, string> Shortcuts { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> DisabledProcesses { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public string ToggleDisplayHotkey { get; set; } = DefaultToggleDisplayHotkey;

    public OverlayStyleSettings OverlayStyle { get; set; } = new();

    public QuickKeyTipsSettings Clone()
    {
        return new QuickKeyTipsSettings
        {
            Shortcuts = new Dictionary<string, string>(
                Shortcuts,
                StringComparer.OrdinalIgnoreCase),
            DisabledProcesses = new HashSet<string>(
                DisabledProcesses,
                StringComparer.OrdinalIgnoreCase),
            ToggleDisplayHotkey = ToggleDisplayHotkey,
            OverlayStyle = OverlayStyle.Clone()
        };
    }
}

public sealed class OverlayStyleSettings
{
    public const string DefaultBackgroundColor = "#181B22";
    public const string DefaultTextColor = "#FFFFFF";

    public string BackgroundColor { get; set; } = DefaultBackgroundColor;

    public bool TransparentBackground { get; set; }

    public string TextColor { get; set; } = DefaultTextColor;

    public float FontSize { get; set; } = 9F;

    public double Opacity { get; set; } = 0.94;

    public int MaximumWidth { get; set; } = 520;

    public int Margin { get; set; } = 16;

    public OverlayStyleSettings Clone()
    {
        return new OverlayStyleSettings
        {
            BackgroundColor = BackgroundColor,
            TransparentBackground = TransparentBackground,
            TextColor = TextColor,
            FontSize = FontSize,
            Opacity = Opacity,
            MaximumWidth = MaximumWidth,
            Margin = Margin
        };
    }

    public OverlayStyleSettings Normalize()
    {
        return new OverlayStyleSettings
        {
            BackgroundColor = NormalizeColor(BackgroundColor, DefaultBackgroundColor),
            TransparentBackground = TransparentBackground,
            TextColor = NormalizeColor(TextColor, DefaultTextColor),
            FontSize = Math.Clamp(FontSize, 8F, 32F),
            Opacity = Math.Clamp(Opacity, 0.3, 1.0),
            MaximumWidth = Math.Clamp(MaximumWidth, 280, 900),
            Margin = Math.Clamp(Margin, 0, 120)
        };
    }

    public Color GetBackgroundColor()
    {
        return ParseColor(BackgroundColor, Color.FromArgb(24, 27, 34));
    }

    public Color GetTextColor()
    {
        return ParseColor(TextColor, Color.White);
    }

    public static string ToHex(Color color)
    {
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    private static string NormalizeColor(string? value, string fallback)
    {
        return ToHex(ParseColor(value, ColorTranslator.FromHtml(fallback)));
    }

    private static Color ParseColor(string? value, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        try
        {
            Color parsed = ColorTranslator.FromHtml(value);
            return Color.FromArgb(parsed.R, parsed.G, parsed.B);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            return fallback;
        }
    }
}
