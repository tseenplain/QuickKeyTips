using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Linq;
using System.Drawing;

namespace QuickKeyTips
{
    public partial class ConfigForm : Form
    {
        private Dictionary<string, string> originalData;
        private DataGridView grid;

        public ConfigForm(Dictionary<string, string> data)
        {
            originalData = new Dictionary<string, string>(data);
            CreateControls(); // ← 不再叫 InitializeComponent
            LoadDataToGrid(originalData);
        }

        // ✅ 改名为 CreateControls，避免与设计器冲突
        private void CreateControls()
        {
            this.Text = "快捷键配置";
            this.Size = new Size(600, 450);
            this.StartPosition = FormStartPosition.CenterParent;
            this.MaximizeBox = false;

            grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false
            };

            grid.Columns.Add("Process", "进程名 (如 notepad.exe)");
            grid.Columns.Add("Shortcuts", "快捷键说明 (支持换行)");

            var btnSave = new Button { Text = "保存", Dock = DockStyle.Bottom, Height = 30 };
            btnSave.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };

            var btnCancel = new Button { Text = "取消", Dock = DockStyle.Bottom, Height = 30 };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            this.Controls.Add(grid);
            this.Controls.Add(btnSave);
            this.Controls.Add(btnCancel);
        }

        private void LoadDataToGrid(Dictionary<string, string> data)
        {
            foreach (var kvp in data.OrderBy(k => k.Key))
            {
                grid.Rows.Add(kvp.Key, kvp.Value);
            }
        }

        public Dictionary<string, string> GetUpdatedData()
        {
            var result = new Dictionary<string, string>();
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.IsNewRow) continue;
                string proc = row.Cells[0].Value?.ToString()?.Trim();
                string tips = row.Cells[1].Value?.ToString();
                if (!string.IsNullOrEmpty(proc))
                {
                    // 确保以 .exe 结尾
                    if (!proc.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        proc += ".exe";
                    result[proc] = tips ?? "";
                }
            }
            return result;
        }
    }
}