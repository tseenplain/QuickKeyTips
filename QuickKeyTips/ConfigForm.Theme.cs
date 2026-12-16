using System;
using System.Drawing;
using System.Windows.Forms;
using Ui = AntdUI;

namespace QuickKeyTips;

public partial class ConfigForm
{
    private static readonly Color PageColor = Color.FromArgb(244, 247, 251);
    private static readonly Color InkColor = Color.FromArgb(24, 34, 53);
    private static readonly Color SecondaryColor = Color.FromArgb(83, 98, 119);
    private static readonly Color CardBorder = Color.FromArgb(226, 233, 243);
    private static readonly Color LightBlue = Color.FromArgb(233, 243, 255);
    private readonly Font pageTitleFont = new(SystemFonts.MessageBoxFont!.FontFamily, 17F, FontStyle.Bold);
    private readonly Font headingFont = new(SystemFonts.MessageBoxFont!.FontFamily, 10F, FontStyle.Bold);

    private static TableLayoutPanel CreateRows(params float[] rowHeights)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = rowHeights.Length,
            Margin = Padding.Empty
        };
        foreach (float height in rowHeights)
        {
            layout.RowStyles.Add(height < 0
                ? new RowStyle(SizeType.Percent, 100)
                : new RowStyle(SizeType.Absolute, height));
        }

        return layout;
    }

    private static TableLayoutPanel CreateColumns(float leftPercent)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, leftPercent));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 - leftPercent));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return layout;
    }

    private static Ui.Panel CreateCard(Control content, Padding? margin = null)
    {
        content.BackColor = Color.White;
        var panel = new Ui.Panel
        {
            Dock = DockStyle.Fill,
            Margin = margin ?? Padding.Empty,
            Padding = new Padding(16, 12, 16, 12),
            Back = Color.White,
            BackColor = PageColor,
            BorderColor = CardBorder,
            BorderWidth = 1,
            Radius = 12
        };
        panel.Controls.Add(content);
        return panel;
    }

    private static Label CreateUiLabel(string text, Font? font = null, Color? color = null)
    {
        return new Label
        {
            Text = text,
            Font = font ?? SystemFonts.MessageBoxFont,
            ForeColor = color ?? InkColor,
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            AutoEllipsis = true
        };
    }

    private Ui.TabPage CreatePage(string title, string description, Control content)
    {
        var page = new Ui.TabPage { Text = title, BackColor = PageColor, Font = SystemFonts.MessageBoxFont };
        var layout = CreateRows(34, 30, -1);
        layout.Padding = new Padding(22, 10, 22, 12);
        layout.Controls.Add(CreateUiLabel(title, pageTitleFont), 0, 0);
        layout.Controls.Add(CreateUiLabel(description, color: SecondaryColor), 0, 1);
        layout.Controls.Add(content, 0, 2);
        page.Controls.Add(layout);
        return page;
    }

    private Control CreateTaggedHeading(string title, Ui.Tag tag, int tagWidth, bool rightAligned = false)
    {
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty
        };
        header.ColumnStyles.Add(rightAligned ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, tagWidth));
        header.ColumnStyles.Add(rightAligned ? new ColumnStyle(SizeType.Absolute, 0) : new ColumnStyle(SizeType.Percent, 100));
        Label label = CreateUiLabel(title, headingFont);
        label.AutoSize = !rightAligned;
        label.Margin = new Padding(0, 0, 8, 0);
        tag.Height = 23;
        tag.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        tag.Margin = new Padding(0, 2, 0, 2);
        tag.Radius = 5;
        header.Controls.Add(label, 0, 0);
        header.Controls.Add(tag, 1, 0);
        return header;
    }

    private void AddSettingsTab(Ui.TabPage page)
    {
        var icon = new Bitmap(20, 20);
        using Graphics graphics = Graphics.FromImage(icon);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var pen = new Pen(AccentColor, 1.5F);
        switch (settingsTabs.Pages.Count)
        {
            case 0:
                graphics.DrawRectangle(pen, 2, 5, 15, 10);
                graphics.DrawLine(pen, 6, 11, 13, 11);
                graphics.DrawLine(pen, 6, 8, 14, 8);
                break;
            case 1:
                graphics.DrawRectangle(pen, 2, 3, 15, 11);
                graphics.DrawLine(pen, 9, 14, 9, 17);
                graphics.DrawLine(pen, 5, 17, 13, 17);
                break;
            default:
                for (int row = 0; row < 3; row++)
                {
                    int y = 5 + row * 5;
                    graphics.DrawLine(pen, 2, y, 17, y);
                    graphics.DrawLine(pen, 6 + row * 3, y - 2, 6 + row * 3, y + 2);
                }
                break;
        }

        pageIcons.Add(icon);
        page.Icon = icon;
        settingsTabs.Pages.Add(page);
    }

    private static Ui.Button CreateAction(string text, int width = 96, bool primary = false)
    {
        return new Ui.Button
        {
            Text = text,
            Width = width,
            Height = 36,
            Radius = 7,
            Type = primary ? Ui.TTypeMini.Primary : Ui.TTypeMini.Default,
            BorderWidth = 1,
            Margin = new Padding(0, 0, 6, 0)
        };
    }

    private static FlowLayoutPanel CreateActionRow(bool rightAligned = false)
    {
        return new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = Padding.Empty,
            FlowDirection = rightAligned ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
    }

    private static Ui.Input CreateInput(string placeholder, string name)
    {
        return new Ui.Input
        {
            Dock = DockStyle.Fill,
            PlaceholderText = placeholder,
            Name = name,
            AccessibleName = placeholder,
            Radius = 7,
            Margin = Padding.Empty
        };
    }
}
