using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;

using Microsoft.Win32; // 用于注册表

namespace QuickKeyTips
{
    public partial class MainForm : Form
    {
        private NotifyIcon notifyIcon;
        private ContextMenuStrip contextMenu;
        private OverlayForm overlay;
        private Timer checkTimer;
        private Dictionary<string, string> shortcutMap = new();
        private const string ConfigFile = "shortcuts.json";

        public MainForm()
        {
            InitializeComponent();
            SetupNotifyIcon();
            LoadConfig();
            overlay = new OverlayForm();
            checkTimer = new Timer { Interval = 300 };
            checkTimer.Tick += CheckActiveWindow;
            checkTimer.Start();

            this.WindowState = FormWindowState.Minimized;
            this.ShowInTaskbar = false;
            this.Visible = false;
        }

        private void InitializeComponent()
        {
            SuspendLayout();
            // 
            // MainForm
            // 
            ClientSize = new Size(120, 1);
            Name = "MainForm";
            Text = "QuickKeyTips";
            ResumeLayout(false);
        }

        //后台操作
        private void SetupNotifyIcon()
        {
            contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("编辑快捷键", null, EditConfig_Click);
            contextMenu.Items.Add("退出", null, Exit_Click);

            notifyIcon = new NotifyIcon
            {
                Icon = SystemIcons.Information,
                Text = "快捷键提示",
                Visible = true,
                ContextMenuStrip = contextMenu
            };

            notifyIcon.DoubleClick += (s, e) => EditConfig_Click(null, null);
        }

        private void LoadConfig()
        {
            if (File.Exists(ConfigFile))
            {
                try
                {
                    string json = File.ReadAllText(ConfigFile);
                    shortcutMap = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"配置文件格式错误：{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    shortcutMap = new();
                    SaveDefaultConfig();
                }
            }
            else
            {
                SaveDefaultConfig();
            }
        }

        private void SaveDefaultConfig()
        {
            var defaults = new Dictionary<string, string>
            {
                ["notepad.exe"] = "Ctrl+S: 保存\nCtrl+O: 打开",
                ["explorer.exe"] = "Alt+D: 地址栏\nF2: 重命名",
                ["chrome.exe"] = "Ctrl+T: 新标签页\nCtrl+W: 关闭标签",
                ["msedge.exe"] = "Ctrl+T: 新标签页\nCtrl+Shift+T: 恢复关闭标签"
            };
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(ConfigFile, JsonSerializer.Serialize(defaults, options));
            shortcutMap = defaults;
        }
        private void SaveConfigToFile(Dictionary<string, string> data)
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(ConfigFile, JsonSerializer.Serialize(data, options));
        }

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        public static string GetActiveProcessName()
        {
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return null;

                uint pid = 0;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0) return null;

                Process process = Process.GetProcessById((int)pid);
                return process.ProcessName + ".exe";
            }
            catch
            {
                return null;
            }
        }

        private void CheckActiveWindow(object sender, EventArgs e)
        {
            string proc = GetActiveProcessName();
            if (!string.IsNullOrEmpty(proc) && shortcutMap.TryGetValue(proc, out string tips))
            {
                overlay.SetText(tips);
            }
            else
            {
                overlay.SetText(null);
            }
        }

        private void EditConfig_Click(object? sender, EventArgs? e)
        {
            var configForm = new ConfigForm(shortcutMap);
            if (configForm.ShowDialog() == DialogResult.OK)
            {
                shortcutMap = configForm.GetUpdatedData();
                SaveConfigToFile(shortcutMap);
            }
        }

        private void Exit_Click(object? sender, EventArgs? e)
        {
            overlay?.Close();
            notifyIcon?.Dispose();
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // 阻止关闭主窗体（只通过托盘退出）
            if (e.CloseReason != CloseReason.ApplicationExitCall)
            {
                e.Cancel = true;
                this.Hide();
            }
            base.OnFormClosing(e);
        }
    }
}