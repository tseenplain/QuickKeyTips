using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace QuickKeyTips;

public partial class ConfigForm : Form
{
    private static readonly Color AccentColor = Color.FromArgb(37, 99, 235);
    private static readonly Color HeaderColor = Color.FromArgb(30, 41, 59);
    private static readonly Color SurfaceColor = Color.White;

    private readonly string configPath;
    private Dictionary<string, string> updatedData;
    private DataGridView grid = null!;
    private TextBox searchBox = null!;
    private Label statusLabel = null!;
    private Button saveButton = null!;

    public ConfigForm(Dictionary<string, string> data, string configPath)
    {
        this.configPath = configPath;
        updatedData = new Dictionary<string, string>(data, StringComparer.OrdinalIgnoreCase);
        CreateControls();
        LoadDataToGrid(updatedData);
        UpdateStatus();
    }

    private void CreateControls()
    {
        Text = "QuickKeyTips 配置中心";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(760, 540);
        Size = new Size(900, 640);
        BackColor = Color.FromArgb(245, 247, 250);
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = true;

        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = Padding.Empty
        };
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));

        rootLayout.Controls.Add(CreateHeader(), 0, 0);
        rootLayout.Controls.Add(CreatePathBar(), 0, 1);
        rootLayout.Controls.Add(CreateToolBar(), 0, 2);
        rootLayout.Controls.Add(CreateGrid(), 0, 3);
        rootLayout.Controls.Add(CreateFooter(), 0, 4);
        Controls.Add(rootLayout);

        AcceptButton = saveButton;
    }

    private Control CreateHeader()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = HeaderColor,
            Padding = new Padding(24, 16, 24, 12)
        };
        var title = new Label
        {
            AutoSize = true,
            Font = new Font(Control.DefaultFont.FontFamily, 16, FontStyle.Bold),
            ForeColor = Color.White,
            Text = "快捷键配置中心",
            Location = new Point(24, 16)
        };
        var description = new Label
        {
            AutoSize = true,
            Font = Control.DefaultFont,
            ForeColor = Color.FromArgb(203, 213, 225),
            Text = "按应用维护快捷键提示；保存后立即生效。",
            Location = new Point(26, 54)
        };
        panel.Controls.Add(title);
        panel.Controls.Add(description);
        return panel;
    }

    private Control CreatePathBar()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = SurfaceColor,
            Padding = new Padding(18, 9, 18, 7),
            ColumnCount = 3,
            RowCount = 1
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var label = new Label
        {
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Text = "配置文件  ",
            ForeColor = Color.FromArgb(71, 85, 105)
        };
        var pathBox = new TextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            Text = configPath,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(248, 250, 252)
        };
        var openButton = CreateSecondaryButton("打开目录");
        openButton.AutoSize = true;
        openButton.Click += OpenConfigDirectory_Click;

        layout.Controls.Add(label, 0, 0);
        layout.Controls.Add(pathBox, 1, 0);
        layout.Controls.Add(openButton, 2, 0);
        return layout;
    }

    private Control CreateToolBar()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(245, 247, 250),
            Padding = new Padding(18, 8, 18, 5),
            ColumnCount = 2,
            RowCount = 1
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var actionFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = Padding.Empty
        };
        Button addButton = CreateSecondaryButton("＋ 新增应用");
        Button browseProcessesButton = CreateSecondaryButton("从运行中选择");
        Button deleteButton = CreateSecondaryButton("删除选中");
        addButton.Click += AddRow_Click;
        browseProcessesButton.Click += BrowseProcesses_Click;
        deleteButton.Click += DeleteSelectedRows_Click;
        actionFlow.Controls.Add(addButton);
        actionFlow.Controls.Add(browseProcessesButton);
        actionFlow.Controls.Add(deleteButton);

        var searchFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty
        };
        searchFlow.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "查找",
            ForeColor = Color.FromArgb(71, 85, 105),
            Margin = new Padding(0, 7, 7, 0)
        });
        searchBox = new TextBox { Width = 220, PlaceholderText = "进程名或快捷键" };
        searchBox.TextChanged += SearchBox_TextChanged;
        searchFlow.Controls.Add(searchBox);

        layout.Controls.Add(actionFlow, 0, 0);
        layout.Controls.Add(searchFlow, 1, 0);
        return layout;
    }

    private Control CreateGrid()
    {
        grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(18, 0, 18, 0),
            BackgroundColor = SurfaceColor,
            BorderStyle = BorderStyle.FixedSingle,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            AllowUserToResizeRows = true,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = true,
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            EnableHeadersVisualStyles = false
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(226, 232, 240);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
        grid.ColumnHeadersDefaultCellStyle.Font = new Font(Control.DefaultFont, FontStyle.Bold);
        grid.ColumnHeadersHeight = 38;
        grid.DefaultCellStyle.Padding = new Padding(6);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
        grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);
        grid.RowTemplate.MinimumHeight = 42;

        var processColumn = new DataGridViewTextBoxColumn
        {
            Name = "Process",
            HeaderText = "应用进程名",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            FillWeight = 34
        };
        var shortcutsColumn = new DataGridViewTextBoxColumn
        {
            Name = "Shortcuts",
            HeaderText = "快捷键说明（支持换行）",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            FillWeight = 66
        };
        shortcutsColumn.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.Columns.Add(processColumn);
        grid.Columns.Add(shortcutsColumn);
        grid.RowsAdded += (_, _) => UpdateStatus();
        grid.RowsRemoved += (_, _) => UpdateStatus();
        grid.EditingControlShowing += Grid_EditingControlShowing;
        return grid;
    }

    private void Grid_EditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
    {
        if (e.Control is TextBox editingBox)
        {
            bool isTipsColumn = grid.CurrentCell?.ColumnIndex == 1;
            editingBox.Multiline = isTipsColumn;
            editingBox.AcceptsReturn = isTipsColumn;
        }
    }

    private Control CreateFooter()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = SurfaceColor,
            Padding = new Padding(18, 12, 18, 10),
            ColumnCount = 2,
            RowCount = 1
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        statusLabel = new Label
        {
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = Color.FromArgb(71, 85, 105)
        };
        var buttonFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty
        };
        var cancelButton = CreateSecondaryButton("取消");
        cancelButton.DialogResult = DialogResult.Cancel;
        saveButton = CreatePrimaryButton("保存并应用");
        saveButton.Click += SaveButton_Click;
        buttonFlow.Controls.Add(cancelButton);
        buttonFlow.Controls.Add(saveButton);

        layout.Controls.Add(statusLabel, 0, 0);
        layout.Controls.Add(buttonFlow, 1, 0);
        CancelButton = cancelButton;
        return layout;
    }

    private static Button CreateSecondaryButton(string text)
    {
        return new Button
        {
            AutoSize = true,
            MinimumSize = new Size(92, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = SurfaceColor,
            ForeColor = Color.FromArgb(51, 65, 85),
            Text = text,
            Padding = new Padding(8, 2, 8, 2),
            Margin = new Padding(0, 0, 8, 0)
        };
    }

    private static Button CreatePrimaryButton(string text)
    {
        var button = CreateSecondaryButton(text);
        button.BackColor = AccentColor;
        button.ForeColor = Color.White;
        button.FlatAppearance.BorderColor = AccentColor;
        return button;
    }

    private void LoadDataToGrid(Dictionary<string, string> data)
    {
        foreach ((string processName, string tips) in data.OrderBy(pair => pair.Key))
        {
            grid.Rows.Add(processName, tips);
        }
    }

    private void AddRow_Click(object? sender, EventArgs e)
    {
        int rowIndex = grid.Rows.Add(string.Empty, string.Empty);
        grid.CurrentCell = grid.Rows[rowIndex].Cells[0];
        grid.BeginEdit(true);
    }

    private void BrowseProcesses_Click(object? sender, EventArgs e)
    {
        using var picker = new ProcessPickerForm();
        if (picker.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var existingNames = grid.Rows
            .Cast<DataGridViewRow>()
            .Where(row => !row.IsNewRow)
            .Select(row => row.Cells[0].Value?.ToString())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => ShortcutConfigManager.NormalizeProcessName(name!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int addedCount = 0;
        int firstAddedRowIndex = -1;
        foreach (string processName in picker.SelectedProcessNames)
        {
            if (!existingNames.Add(processName))
            {
                continue;
            }

            int rowIndex = grid.Rows.Add(processName, string.Empty);
            firstAddedRowIndex = firstAddedRowIndex < 0 ? rowIndex : firstAddedRowIndex;
            addedCount++;
        }

        if (firstAddedRowIndex >= 0)
        {
            grid.CurrentCell = grid.Rows[firstAddedRowIndex].Cells[1];
            grid.Rows[firstAddedRowIndex].Selected = true;
            grid.BeginEdit(true);
        }

        int skippedCount = picker.SelectedProcessNames.Count - addedCount;
        statusLabel.Text = skippedCount > 0
            ? $"已添加 {addedCount} 个进程，跳过 {skippedCount} 个已有进程"
            : $"已添加 {addedCount} 个进程，请填写快捷键说明";
    }

    private void DeleteSelectedRows_Click(object? sender, EventArgs e)
    {
        DataGridViewRow[] rows = grid.SelectedRows
            .Cast<DataGridViewRow>()
            .Where(row => !row.IsNewRow)
            .ToArray();
        foreach (DataGridViewRow row in rows)
        {
            grid.Rows.Remove(row);
        }
    }

    private void SearchBox_TextChanged(object? sender, EventArgs e)
    {
        string keyword = searchBox.Text.Trim();
        if (keyword.Length == 0)
        {
            return;
        }

        DataGridViewRow? match = grid.Rows
            .Cast<DataGridViewRow>()
            .FirstOrDefault(row =>
                !row.IsNewRow &&
                row.Cells.Cast<DataGridViewCell>().Any(cell =>
                    cell.Value?.ToString()?.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true));
        if (match is not null)
        {
            grid.ClearSelection();
            match.Selected = true;
            grid.CurrentCell = match.Cells[0];
            grid.FirstDisplayedScrollingRowIndex = match.Index;
        }
    }

    private void SaveButton_Click(object? sender, EventArgs e)
    {
        grid.EndEdit();
        if (!TryCollectData(out Dictionary<string, string> data, out string errorMessage))
        {
            MessageBox.Show(errorMessage, "请检查配置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        updatedData = data;
        DialogResult = DialogResult.OK;
        Close();
    }

    private bool TryCollectData(
        out Dictionary<string, string> data,
        out string errorMessage)
    {
        data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (DataGridViewRow row in grid.Rows)
        {
            row.ErrorText = string.Empty;
            if (row.IsNewRow)
            {
                continue;
            }

            string processName = row.Cells[0].Value?.ToString()?.Trim() ?? string.Empty;
            string tips = row.Cells[1].Value?.ToString()?.Trim() ?? string.Empty;
            if (processName.Length == 0 && tips.Length == 0)
            {
                continue;
            }

            if (processName.Length == 0)
            {
                row.ErrorText = "应用进程名不能为空。";
                errorMessage = $"第 {row.Index + 1} 行缺少应用进程名。";
                return false;
            }

            if (tips.Length == 0)
            {
                row.ErrorText = "快捷键说明不能为空。";
                errorMessage = $"第 {row.Index + 1} 行缺少快捷键说明。";
                return false;
            }

            string normalizedName = ShortcutConfigManager.NormalizeProcessName(processName);
            if (!data.TryAdd(normalizedName, tips))
            {
                row.ErrorText = "应用进程名重复。";
                errorMessage = $"进程名“{normalizedName}”重复，请合并后再保存。";
                return false;
            }
        }

        errorMessage = string.Empty;
        return true;
    }

    private void UpdateStatus()
    {
        if (statusLabel is null || grid is null)
        {
            return;
        }

        int count = grid.Rows.Cast<DataGridViewRow>().Count(row => !row.IsNewRow);
        statusLabel.Text = $"共 {count} 个应用 · 进程名会自动补全 .exe";
    }

    private void OpenConfigDirectory_Click(object? sender, EventArgs e)
    {
        try
        {
            string directory = Path.GetDirectoryName(configPath)!;
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo { FileName = directory, UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show($"无法打开配置目录：{ex.Message}", "打开失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    public Dictionary<string, string> GetUpdatedData()
    {
        return new Dictionary<string, string>(updatedData, StringComparer.OrdinalIgnoreCase);
    }
}
