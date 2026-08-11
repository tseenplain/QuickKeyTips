using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuickKeyTips;

/// <summary>
/// 显示本机运行进程，支持搜索、刷新和多选添加。
/// </summary>
public sealed class ProcessPickerForm : Form
{
    private static readonly Color AccentColor = Color.FromArgb(37, 99, 235);

    private readonly HashSet<string> checkedProcessNames = new(StringComparer.OrdinalIgnoreCase);
    private TextBox searchBox = null!;
    private ListView processList = null!;
    private Label statusLabel = null!;
    private IReadOnlyList<LocalProcessInfo> allProcesses = Array.Empty<LocalProcessInfo>();
    private bool isLoading;
    private int processSortColumn = -1;
    private SortOrder processSortDirection = SortOrder.None;

    public ProcessPickerForm()
    {
        CreateControls();
        Shown += async (_, _) => await LoadProcessesAsync();
    }

    public IReadOnlyList<string> SelectedProcessNames { get; private set; } = Array.Empty<string>();

    private void CreateControls()
    {
        Text = "选择本地运行进程";
        Icon = AppIconProvider.ApplicationIcon;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(620, 460);
        Size = new Size(760, 560);
        BackColor = Color.FromArgb(245, 247, 250);
        AutoScaleMode = AutoScaleMode.Dpi;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(18)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

        root.Controls.Add(CreateHeader(), 0, 0);
        root.Controls.Add(CreateSearchBar(), 0, 1);
        root.Controls.Add(CreateProcessList(), 0, 2);
        root.Controls.Add(CreateFooter(), 0, 3);
        Controls.Add(root);
    }

    private static Control CreateHeader()
    {
        var panel = new Panel { Dock = DockStyle.Fill, Height = 62 };
        panel.Controls.Add(new Label
        {
            AutoSize = true,
            Font = new Font(Control.DefaultFont.FontFamily, 14, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59),
            Text = "从运行中的应用添加",
            Location = new Point(0, 0)
        });
        panel.Controls.Add(new Label
        {
            AutoSize = true,
            ForeColor = Color.FromArgb(71, 85, 105),
            Text = "可按进程名或窗口标题搜索，并一次选择多个应用；点击列标题排序。",
            Location = new Point(2, 34)
        });
        return panel;
    }

    private Control CreateSearchBar()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 4, 0, 6)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        searchBox = new TextBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = "搜索进程名或窗口标题"
        };
        searchBox.TextChanged += (_, _) => RefreshList();

        var refreshButton = new Button
        {
            AutoSize = true,
            MinimumSize = new Size(86, 30),
            FlatStyle = FlatStyle.Flat,
            Text = "刷新进程",
            Margin = new Padding(8, 0, 0, 0)
        };
        refreshButton.Click += async (_, _) => await LoadProcessesAsync();

        layout.Controls.Add(searchBox, 0, 0);
        layout.Controls.Add(refreshButton, 1, 0);
        return layout;
    }

    private Control CreateProcessList()
    {
        processList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            CheckBoxes = true,
            FullRowSelect = true,
            GridLines = true,
            HideSelection = false,
            MultiSelect = true,
            HeaderStyle = ColumnHeaderStyle.Clickable
        };
        processList.Columns.Add("进程名", 220);
        processList.Columns.Add("窗口标题", 470);
        processList.ColumnClick += ProcessList_ColumnClick;
        processList.DoubleClick += (_, _) => ToggleFocusedItem();
        return processList;
    }

    private Control CreateFooter()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(0, 12, 0, 0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        statusLabel = new Label
        {
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = Color.FromArgb(71, 85, 105)
        };

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            Margin = Padding.Empty
        };
        var cancelButton = new Button
        {
            AutoSize = true,
            MinimumSize = new Size(84, 32),
            FlatStyle = FlatStyle.Flat,
            Text = "取消",
            DialogResult = DialogResult.Cancel
        };
        var addButton = new Button
        {
            AutoSize = true,
            MinimumSize = new Size(108, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = AccentColor,
            ForeColor = Color.White,
            Text = "添加已选择"
        };
        addButton.FlatAppearance.BorderColor = AccentColor;
        addButton.Click += AddSelected_Click;
        buttons.Controls.Add(cancelButton);
        buttons.Controls.Add(addButton);

        layout.Controls.Add(statusLabel, 0, 0);
        layout.Controls.Add(buttons, 1, 0);
        CancelButton = cancelButton;
        AcceptButton = addButton;
        return layout;
    }

    private async Task LoadProcessesAsync()
    {
        if (isLoading)
        {
            return;
        }

        isLoading = true;
        CaptureCheckedProcesses();
        Cursor previousCursor = Cursor;
        Cursor = Cursors.WaitCursor;
        processList.Enabled = false;
        statusLabel.Text = "正在获取本机运行进程…";
        try
        {
            IReadOnlyList<LocalProcessInfo> processes = await Task.Run(
                LocalProcessCatalog.GetRunningProcesses);
            if (IsDisposed)
            {
                return;
            }

            allProcesses = processes;
            checkedProcessNames.IntersectWith(
                allProcesses.Select(process => process.ProcessName));
            RefreshList();
        }
        finally
        {
            isLoading = false;
            if (!IsDisposed)
            {
                processList.Enabled = true;
                Cursor = previousCursor;
            }
        }
    }

    private void RefreshList()
    {
        CaptureCheckedProcesses();
        IReadOnlyList<LocalProcessInfo> matches = LocalProcessCatalog.Search(
            allProcesses,
            searchBox.Text);

        processList.BeginUpdate();
        try
        {
            processList.Items.Clear();
            foreach (LocalProcessInfo process in matches)
            {
                var item = new ListViewItem(process.ProcessName)
                {
                    Checked = checkedProcessNames.Contains(process.ProcessName),
                    Tag = process.ProcessName
                };
                item.SubItems.Add(process.WindowTitle);
                processList.Items.Add(item);
            }
        }
        finally
        {
            processList.EndUpdate();
        }

        ApplyProcessListSort();
        statusLabel.Text = $"显示 {matches.Count} / {allProcesses.Count} 个进程";
    }

    private void ProcessList_ColumnClick(object? sender, ColumnClickEventArgs e)
    {
        if (e.Column == processSortColumn)
        {
            processSortDirection = processSortDirection == SortOrder.Ascending
                ? SortOrder.Descending
                : SortOrder.Ascending;
        }
        else
        {
            processSortColumn = e.Column;
            processSortDirection = SortOrder.Ascending;
        }

        ApplyProcessListSort();
    }

    private void ApplyProcessListSort()
    {
        if (processSortColumn < 0 || processSortDirection == SortOrder.None)
        {
            return;
        }

        processList.ListViewItemSorter = new ProcessListItemComparer(
            processSortColumn,
            processSortDirection);
        processList.Sort();
    }

    private void CaptureCheckedProcesses()
    {
        if (processList is null)
        {
            return;
        }

        foreach (ListViewItem item in processList.Items)
        {
            if (item.Tag is not string processName)
            {
                continue;
            }

            if (item.Checked)
            {
                checkedProcessNames.Add(processName);
            }
            else
            {
                checkedProcessNames.Remove(processName);
            }
        }
    }

    private void ToggleFocusedItem()
    {
        if (processList.FocusedItem is not null)
        {
            processList.FocusedItem.Checked = !processList.FocusedItem.Checked;
        }
    }

    private void AddSelected_Click(object? sender, EventArgs e)
    {
        CaptureCheckedProcesses();
        if (checkedProcessNames.Count == 0)
        {
            MessageBox.Show(
                "请至少选择一个进程。",
                "尚未选择",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        SelectedProcessNames = checkedProcessNames
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        DialogResult = DialogResult.OK;
        Close();
    }
}
