using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuickKeyTips;

public partial class OverlayForm : Form
{
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    private readonly Label tipsLabel;
    private string? currentText;
    private Rectangle currentWorkingArea;

    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(24, 27, 34);
        Opacity = 0.94;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        Padding = new Padding(14, 11, 14, 11);

        tipsLabel = new Label
        {
            AutoSize = true,
            ForeColor = Color.White,
            Font = SystemFonts.MessageBoxFont,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        Controls.Add(tipsLabel);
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

        int maximumTextWidth = Math.Clamp(workingArea.Width / 3, 280, 520);
        tipsLabel.MaximumSize = new Size(maximumTextWidth, 0);
        tipsLabel.Text = text;
        tipsLabel.Location = new Point(Padding.Left, Padding.Top);

        Size preferredSize = tipsLabel.GetPreferredSize(new Size(maximumTextWidth, 0));
        ClientSize = new Size(
            preferredSize.Width + Padding.Horizontal,
            preferredSize.Height + Padding.Vertical);
        Location = new Point(
            workingArea.Left + 16,
            workingArea.Bottom - Height - 16);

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
}
