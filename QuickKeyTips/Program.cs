using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace QuickKeyTips
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            WaitForPreviousProcess(args);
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

        private static void WaitForPreviousProcess(string[] args)
        {
            if (args.Length != 2 ||
                !args[0].Equals(DriverServiceManager.WaitForProcessArgument, StringComparison.Ordinal) ||
                !int.TryParse(args[1], out int processId) ||
                processId == Environment.ProcessId)
            {
                return;
            }

            try
            {
                using Process previousProcess = Process.GetProcessById(processId);
                if (!previousProcess.HasExited)
                {
                    previousProcess.WaitForExit(TimeSpan.FromSeconds(30));
                }
            }
            catch (ArgumentException)
            {
                // 上一个进程已经退出，无需等待。
            }
            catch (InvalidOperationException)
            {
                // 进程句柄在等待前失效，继续启动并由单实例互斥锁兜底。
            }
        }
    }
}
