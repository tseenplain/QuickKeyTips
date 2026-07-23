using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuickKeyTips;

public partial class OverlayForm : Form
{
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private static readonly Color TransparentBackgroundKey = Color.FromArgb(255, 0, 255);

    private readonly Label tipsLabel;
    private OverlayStyleSettings style = new();
    private Font? configuredFont;
    private string? currentText;
    private Rectangle currentWorkingArea;

    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        Icon = AppIconProvider.ApplicationIcon;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        Padding = new Padding(14, 11, 14, 11);

        tipsLabel = new Label
        {
            AutoSize = true,
            Font = Control.DefaultFont,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        Controls.Add(tipsLabel);
        ApplyStyle(style);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= WsExNoActivate | WsExToolWindow | WsExTransparent;
            return parameters;
        }
    }

    public void ApplyStyle(OverlayStyleSettings settings)
    {
        style = settings.Normalize();
        if (style.TransparentBackground)
        {
            BackColor = TransparentBackgroundKey;
            TransparencyKey = TransparentBackgroundKey;
        }
        else
        {
            TransparencyKey = Color.Empty;
            BackColor = style.GetBackgroundColor();
        }
        tipsLabel.ForeColor = style.GetTextColor();
        Opacity = style.Opacity;

        tipsLabel.Font = Control.DefaultFont;
        configuredFont?.Dispose();
        configuredFont = new Font(
            Control.DefaultFont.FontFamily,
            style.FontSize,
            FontStyle.Regular,
            GraphicsUnit.Point);
        tipsLabel.Font = configuredFont;
        currentText = null;
    }

    public void ShowTips(string? text, Rectangle workingArea)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            HideTips();
            return;
        }

        if (string.Equals(currentText, text, StringComparison.Ordinal) &&
            currentWorkingArea == workingArea && Visible)
        {
            return;
        }

        currentText = text;
        currentWorkingArea = workingArea;

        int availableWidth = Math.Max(
            120,
            workingArea.Width - (style.Margin * 2) - Padding.Horizontal);
        int maximumTextWidth = Math.Min(style.MaximumWidth, availableWidth);
        tipsLabel.MaximumSize = new Size(maximumTextWidth, 0);
        tipsLabel.Text = text;
        tipsLabel.Location = new Point(Padding.Left, Padding.Top);

        Size preferredSize = tipsLabel.GetPreferredSize(new Size(maximumTextWidth, 0));
        ClientSize = new Size(
            preferredSize.Width + Padding.Horizontal,
            preferredSize.Height + Padding.Vertical);
        Location = new Point(
            workingArea.Left + style.Margin,
            workingArea.Bottom - Height - style.Margin);

        if (!Visible)
        {
            Show();
        }
    }

    public void HideTips()
    {
        currentText = null;
        currentWorkingArea = Rectangle.Empty;
        if (Visible)
        {
            Hide();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tipsLabel.Font = Control.DefaultFont;
            configuredFont?.Dispose();
        }

        base.Dispose(disposing);
    }
}
