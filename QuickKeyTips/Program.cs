using System;
using System.Windows.Forms;

namespace QuickKeyTips
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            if (!SingleInstanceGuard.TryAcquire(out SingleInstanceGuard? instanceGuard))
            {
                MessageBox.Show(
                    "应用程序已启动",
                    "QuickKeyTips",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            using (instanceGuard)
            {
                Application.Run(new MainForm());
            }
        }
    }
}