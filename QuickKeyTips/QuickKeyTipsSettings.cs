using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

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

public enum OverlayStyleType
{
    Compact,
    Keycaps
}

public enum OverlayPosition
{
    TopLeft,
    BottomLeft,
    TopRight,
    BottomRight
}

public sealed class OverlayStyleSettings
{
    public const string DefaultBackgroundColor = "#181B22";
    public const string DefaultTextColor = "#FFFFFF";

    public OverlayStyleType StyleType { get; set; } = OverlayStyleType.Compact;

    public string BackgroundColor { get; set; } = DefaultBackgroundColor;

    public bool TransparentBackground { get; set; }

    public string TextColor { get; set; } = DefaultTextColor;

    public string FontFamilyName { get; set; } = string.Empty;

    public float FontSize { get; set; } = 9F;

    public double Opacity { get; set; } = 0.94;

    public int MaximumWidth { get; set; } = 520;

    public int Margin { get; set; } = 16;

    public OverlayPosition Position { get; set; } = OverlayPosition.BottomLeft;

    public OverlayStyleSettings Clone()
    {
        return new OverlayStyleSettings
        {
            StyleType = StyleType,
            BackgroundColor = BackgroundColor,
            TransparentBackground = TransparentBackground,
            TextColor = TextColor,
            FontFamilyName = FontFamilyName,
            FontSize = FontSize,
            Opacity = Opacity,
            MaximumWidth = MaximumWidth,
            Margin = Margin,
            Position = Position
        };
    }

    public OverlayStyleSettings Normalize()
    {
        return new OverlayStyleSettings
        {
            StyleType = StyleType == OverlayStyleType.Keycaps ? OverlayStyleType.Keycaps : OverlayStyleType.Compact,
            BackgroundColor = NormalizeColor(BackgroundColor, DefaultBackgroundColor),
            TransparentBackground = TransparentBackground,
            TextColor = NormalizeColor(TextColor, DefaultTextColor),
            FontFamilyName = FontFamilyName?.Trim() ?? string.Empty,
            FontSize = Math.Clamp(FontSize, 8F, 32F),
            Opacity = Math.Clamp(Opacity, 0.3, 1.0),
            MaximumWidth = Math.Clamp(MaximumWidth, 280, 900),
            Margin = Math.Clamp(Margin, 0, 120),
            Position = Enum.IsDefined(Position) ? Position : OverlayPosition.BottomLeft
        };
    }

    // 预览和桌面提示使用同一条边距与工作区定位规则。
    internal Point GetLocation(Rectangle workingArea, Size size, int margin)
    {
        bool right = Position is OverlayPosition.TopRight or OverlayPosition.BottomRight;
        bool top = Position is OverlayPosition.TopLeft or OverlayPosition.TopRight;
        return new Point(
            right ? workingArea.Right - margin - size.Width : workingArea.Left + margin,
            top ? workingArea.Top + margin : workingArea.Bottom - margin - size.Height);
    }

    public Color GetBackgroundColor()
    {
        return ParseColor(BackgroundColor, Color.FromArgb(24, 27, 34));
    }

    public Color GetTextColor()
    {
        return ParseColor(TextColor, Color.White);
    }

    internal Font CreateFont(float scale = 1F)
    {
        float size = FontSize * scale;
        if (!string.IsNullOrWhiteSpace(FontFamilyName))
        {
            try
            {
                using var family = new FontFamily(FontFamilyName);
                if (family.IsStyleAvailable(FontStyle.Regular))
                {
                    return new Font(family, size);
                }
            }
            catch (ArgumentException)
            {
                // 配置可以来自另一台电脑，找不到指定字体时使用系统字体。
            }
        }

        return new Font(Control.DefaultFont.FontFamily, size);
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
