using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Text.RegularExpressions;

namespace QuickKeyTips;

/// <summary>桌面提示和设置预览共用的测量与绘制结果。</summary>
internal sealed class OverlayTipLayout
{
    private static readonly Regex ShortcutPrefix = new(@"^[^\s+：:]+(?:\s*\+\s*[^\s+：:]+)*");
    private readonly List<Row> rows;
    private readonly Size padding;
    private readonly int radius;
    private readonly int keyRadius;
    private readonly int keyGap;
    private readonly int keyHeight;

    private OverlayTipLayout(Size size, List<Row> rows, Size padding, int radius, int keyRadius, int keyGap, int keyHeight)
    {
        Size = size;
        this.rows = rows;
        this.padding = padding;
        this.radius = radius;
        this.keyRadius = keyRadius;
        this.keyGap = keyGap;
        this.keyHeight = keyHeight;
    }

    internal Size Size { get; }

    internal static OverlayTipLayout Measure(Graphics graphics, Font font, string text, OverlayStyleSettings style,
        int availableWidth, float scale = 1F)
    {
        float pixelScale = graphics.DpiX / 96F * scale;
        int Pixels(int value) => Math.Max(1, (int)Math.Round(value * pixelScale));
        bool keycaps = style.StyleType == OverlayStyleType.Keycaps;
        var padding = new Size(Pixels(keycaps ? 12 : 9), Pixels(keycaps ? 10 : 6));
        int maximumWidth = Math.Max(1, Math.Min((int)Math.Round(style.MaximumWidth * scale), availableWidth - padding.Width * 2));
        int lineHeight = (int)Math.Ceiling(font.GetHeight(graphics));
        int keyHeight = lineHeight + Pixels(6);
        int keyGap = Pixels(4);
        int descriptionGap = Pixels(12);
        int minimumDescriptionWidth = lineHeight * 2;
        var lines = new List<Line>();
        int descriptionStart = 0;

        foreach (string original in text.ReplaceLineEndings("\n").Split('\n'))
        {
            if (keycaps && TrySplitShortcut(original, out string[] keys, out string description))
            {
                Keycap[] caps = keys.Select(key => new Keycap(key,
                    (int)Math.Ceiling(graphics.MeasureString(key, font).Width) + Pixels(8))).ToArray();
                int width = caps.Sum(cap => cap.Width) + keyGap * (caps.Length - 1);
                if (width + (description.Length == 0 ? 0 : descriptionGap + minimumDescriptionWidth) <= maximumWidth)
                {
                    lines.Add(new Line(description, caps, width));
                    if (description.Length > 0)
                    {
                        descriptionStart = Math.Max(descriptionStart, width + descriptionGap);
                    }

                    continue;
                }
            }

            lines.Add(new Line(original, Array.Empty<Keycap>(), 0));
        }

        var rows = new List<Row>(lines.Count);
        int y = 0;
        int contentWidth = 1;
        foreach (Line line in lines)
        {
            int textStart = line.Caps.Length > 0 && line.Text.Length > 0 ? descriptionStart : 0;
            int textWidth = maximumWidth - textStart;
            SizeF measured = line.Text.Length == 0 ? SizeF.Empty : graphics.MeasureString(line.Text, font, textWidth);
            int usedWidth = Math.Min(textWidth, (int)Math.Ceiling(measured.Width));
            int height = Math.Max(line.Caps.Length > 0 ? keyHeight : lineHeight, (int)Math.Ceiling(measured.Height));
            int textTop = y + (height - (int)Math.Ceiling(measured.Height)) / 2;
            var textBounds = new Rectangle(textStart, textTop, textWidth, (int)Math.Ceiling(measured.Height));
            rows.Add(new Row(line, textBounds, y + (height - keyHeight) / 2));
            contentWidth = Math.Max(contentWidth, Math.Max(line.KeyWidth, textStart + usedWidth));
            y += height + Pixels(keycaps ? 4 : 1);
        }

        int contentHeight = y - Pixels(keycaps ? 4 : 1);
        return new OverlayTipLayout(new Size(contentWidth + padding.Width * 2, contentHeight + padding.Height * 2),
            rows, padding, Pixels(keycaps ? 8 : 5), Pixels(4), keyGap, keyHeight);
    }

    internal void DrawSurface(Bitmap surface, SizeF dpi, Font font, OverlayStyleSettings style)
    {
        surface.SetResolution(dpi.Width, dpi.Height);
        using Graphics graphics = Graphics.FromImage(surface);
        graphics.Clear(Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        // 灰度抗锯齿可和任意桌面底色合成，避免 ClearType 的彩色边缘。
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Color textColor = style.GetTextColor();
        Color backgroundColor = style.GetBackgroundColor();
        if (!style.TransparentBackground)
        {
            using GraphicsPath outline = CreateRoundedRectangle(new Rectangle(Point.Empty, Size), radius);
            using var background = new SolidBrush(backgroundColor);
            graphics.FillPath(background, outline);
        }

        graphics.TranslateTransform(padding.Width, padding.Height);
        using var ink = new SolidBrush(textColor);
        using var keyFill = new SolidBrush(Blend(backgroundColor, textColor, 0.14));
        using var keyBorder = new Pen(style.TransparentBackground ? textColor : Blend(backgroundColor, textColor, 0.34));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        foreach (Row row in rows)
        {
            int x = 0;
            foreach (Keycap cap in row.Line.Caps)
            {
                var bounds = new Rectangle(x, row.KeyY, cap.Width, keyHeight);
                using GraphicsPath shape = CreateRoundedRectangle(bounds, keyRadius);
                if (!style.TransparentBackground)
                {
                    graphics.FillPath(keyFill, shape);
                }

                graphics.DrawPath(keyBorder, shape);
                graphics.DrawString(cap.Text, font, ink, bounds, centered);
                x += cap.Width + keyGap;
            }

            if (row.Line.Text.Length > 0)
            {
                graphics.DrawString(row.Line.Text, font, ink, row.TextBounds);
            }
        }
    }

    internal static GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
    {
        int diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        var shape = new GraphicsPath();
        shape.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        shape.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        shape.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        shape.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        shape.CloseFigure();
        return shape;
    }

    private static bool TrySplitShortcut(string line, out string[] keys, out string description)
    {
        string text = line.Trim();
        Match match = ShortcutPrefix.Match(text);
        keys = Array.Empty<string>();
        description = string.Empty;
        if (!match.Success)
        {
            return false;
        }

        string shortcut = match.Value;
        string parseValue = shortcut.Contains('+') ? shortcut : $"Ctrl+{shortcut}";
        if (!GlobalHotkey.TryParse(parseValue, out _))
        {
            return false;
        }

        keys = shortcut.Split('+', StringSplitOptions.TrimEntries);
        description = text[match.Length..].TrimStart().TrimStart(':', '：').TrimStart();
        return true;
    }

    private static Color Blend(Color from, Color to, double amount) => Color.FromArgb(
        (int)Math.Round(from.R + (to.R - from.R) * amount),
        (int)Math.Round(from.G + (to.G - from.G) * amount),
        (int)Math.Round(from.B + (to.B - from.B) * amount));

    private sealed record Keycap(string Text, int Width);
    private sealed record Line(string Text, Keycap[] Caps, int KeyWidth);
    private sealed record Row(Line Line, Rectangle TextBounds, int KeyY);
}
