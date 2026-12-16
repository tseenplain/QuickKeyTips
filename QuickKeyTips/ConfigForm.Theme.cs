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
        var page = new Ui.TabPage { Text = title, BackColor = PageColor };
        var layout = CreateRows(34, 30, -1);
        layout.Padding = new Padding(22, 10, 22, 12);
        layout.Controls.Add(CreateUiLabel(title, pageTitleFont), 0, 0);
        layout.Controls.Add(CreateUiLabel(description, color: SecondaryColor), 0, 1);
        layout.Controls.Add(content, 0, 2);
        page.Controls.Add(layout);
        return page;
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
