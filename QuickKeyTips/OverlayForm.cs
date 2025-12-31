using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuickKeyTips
{
    public partial class OverlayForm : Form
    {
        private Label label;

        public OverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.TopMost = true;
            this.ShowInTaskbar = false;
            this.BackColor = Color.Black;
            this.Opacity = 0.75;
            this.StartPosition = FormStartPosition.Manual;
            this.Size = new Size(300, 100);

            label = new Label
            {
                ForeColor = Color.White,
                AutoSize = true,
                Font = new Font("微软雅黑", 9),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            };

            // 防止获得焦点
            this.SetStyle(ControlStyles.Selectable, false);
            label.Click += (s, e) => { };
            this.Controls.Add(label);
            this.Show();
            this.Hide(); // 初始隐藏
        }

        public void SetText(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                this.Hide();
                return;
            }

            label.Text = text;
            label.AutoSize = true;
            this.Size = new Size(Math.Max(label.Width + 20, 200), label.Height + 10);

            // 定位到主屏幕左下角（考虑任务栏）
            var workingArea = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point(10, workingArea.Bottom - this.Height - 10);

            this.Show();
        }
    }
}