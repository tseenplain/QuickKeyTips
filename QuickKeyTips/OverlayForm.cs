using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace QuickKeyTips;

public partial class OverlayForm : Form
{
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExLayered = 0x00080000;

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
        ApplyStyle(style);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= WsExNoActivate | WsExToolWindow | WsExTransparent | WsExLayered;
            return parameters;
        }
    }

    public void ApplyStyle(OverlayStyleSettings settings)
    {
        style = settings.Normalize();
        Font nextFont = style.CreateFont();
        configuredFont?.Dispose();
        configuredFont = nextFont;
        if (currentText is not null)
        {
            PresentTips(currentText, currentWorkingArea);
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

        if (!PresentTips(text, workingArea))
        {
            return;
        }

        currentText = text;
        currentWorkingArea = workingArea;

        if (!Visible)
        {
            Show();
        }
    }

    private bool PresentTips(string text, Rectangle workingArea)
    {
        using Graphics graphics = CreateGraphics();
        int width = Math.Max(1, workingArea.Width - style.Margin * 2);
        Font font = configuredFont!;
        OverlayTipLayout layout = OverlayTipLayout.Measure(graphics, font, text, style, width);
        Point position = style.GetLocation(workingArea, layout.Size, style.Margin);
        try
        {
            OverlayLayeredWindow.Present(Handle, position, layout, new SizeF(graphics.DpiX, graphics.DpiY), font, style);
            return true;
        }
        catch (Win32Exception ex)
        {
            Debug.WriteLine($"快捷键提示窗口更新失败：{ex.Message}");
            HideTips();
            return false;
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
            configuredFont?.Dispose();
        }

        base.Dispose(disposing);
    }

}
