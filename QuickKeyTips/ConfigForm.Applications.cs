using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Ui = AntdUI;

namespace QuickKeyTips;

public partial class ConfigForm
{
    private readonly List<ApplicationDraft> applications = new();
    private Ui.Input applicationSearch = null!;
    private Ui.Input processNameInput = null!;
    private ShortcutCaptureBox shortcutNotes = null!;
    private Ui.Segmented inputMode = null!;
    private Panel applicationList = null!;
    private Label applicationCount = null!;
    private Label editorHint = null!;
    private Ui.Tag editorState = null!;
    private Control applicationEditor = null!;
    private ApplicationDraft? selectedApplication;
    private bool populatingApplicationEditor;

    private Ui.TabPage CreateShortcutDisplayPage()
    {
        var layout = CreateColumns(46);
        layout.Controls.Add(CreateCard(CreateApplicationList(), new Padding(0, 0, 6, 0)), 0, 0);
        applicationEditor = CreateApplicationEditor();
        layout.Controls.Add(CreateCard(applicationEditor, new Padding(6, 0, 0, 0)), 1, 0);
        return CreatePage("快捷键显示", "选择每个应用要展示的快捷键，并设置是否显示提示。", layout);
    }

    private Control CreateApplicationList()
    {
        var layout = CreateRows(28, 40, 30, -1, 24);
        layout.Controls.Add(CreateUiLabel("应用列表", headingFont), 0, 0);
        var tools = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        applicationSearch = CreateInput("搜索进程名或快捷键", "ApplicationSearch");
        applicationSearch.TextChanged += (_, _) => RefreshApplicationList();
        tools.Controls.Add(applicationSearch, 0, 0);
        var actions = CreateActionRow();
        actions.AutoSize = true;
        Ui.Button browse = CreateAction("从运行中选择", 104);
        Ui.Button add = CreateAction("新增应用", 86, primary: true);
        browse.Click += BrowseProcesses_Click;
        add.Click += (_, _) => AddApplication();
        actions.Controls.Add(browse);
        actions.Controls.Add(add);
        tools.Controls.Add(actions, 1, 0);
        layout.Controls.Add(tools, 0, 1);
        var labels = CreateColumns(83);
        labels.BackColor = PageColor;
        labels.Padding = new Padding(6, 0, 0, 0);
        labels.Controls.Add(CreateUiLabel("应用进程名", color: SecondaryColor), 0, 0);
        labels.Controls.Add(CreateUiLabel("显示", color: SecondaryColor), 1, 0);
        layout.Controls.Add(labels, 0, 2);
        applicationList = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
        applicationList.Name = "ApplicationList";
        layout.Controls.Add(applicationList, 0, 3);
        applicationCount = CreateUiLabel(string.Empty, color: SecondaryColor);
        layout.Controls.Add(applicationCount, 0, 4);
        return layout;
    }

    private Control CreateApplicationEditor()
    {
        var layout = CreateRows(30, 23, 42, 42, 172, 27, -1);
        editorState = new Ui.Tag { BorderWidth = 0 };
        layout.Controls.Add(CreateTaggedHeading("编辑应用", editorState, 65), 0, 0);
        layout.Controls.Add(CreateUiLabel("进程名", color: SecondaryColor), 0, 1);
        var processRow = CreateColumns(75);
        processNameInput = CreateInput("应用进程名，例如 notepad.exe", "ApplicationProcessName");
        processNameInput.TextChanged += (_, _) =>
        {
            if (!populatingApplicationEditor && selectedApplication is not null)
            {
                selectedApplication.ProcessName = processNameInput.Text;
            }
        };
        processNameInput.Leave += (_, _) => UpdateSelectedApplicationLabel();
        processRow.Controls.Add(processNameInput, 0, 0);
        var actions = CreateActionRow(rightAligned: true);
        Ui.Button delete = CreateAction("删除此应用", 101);
        delete.Name = "DeleteApplication";
        delete.Click += (_, _) => DeleteApplication();
        actions.Controls.Add(delete);
        processRow.Controls.Add(actions, 1, 0);
        layout.Controls.Add(processRow, 0, 2);

        var modeRow = CreateColumns(54);
        modeRow.Controls.Add(CreateUiLabel("快捷键说明", headingFont), 0, 0);
        inputMode = new Ui.Segmented
        {
            Name = "ShortcutInputMode",
            Dock = DockStyle.Fill,
            BackColor = PageColor,
            BackActive = Color.White,
            ForeActive = AccentColor,
            Full = true,
            Radius = 7,
            Margin = new Padding(0, 2, 0, 4)
        };
        inputMode.Items.Add(new Ui.SegmentedItem { Text = "手动输入" });
        inputMode.Items.Add(new Ui.SegmentedItem { Text = "按键录入" });
        inputMode.SelectIndex = 0;
        inputMode.SelectIndexChanged += (_, _) => UpdateApplicationCaptureMode();
        modeRow.Controls.Add(inputMode, 1, 0);
        layout.Controls.Add(modeRow, 0, 3);
        shortcutNotes = new ShortcutCaptureBox
        {
            Name = "ApplicationShortcutNotes",
            AccessibleName = "快捷键说明",
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            ForeColor = InkColor,
            Multiline = true,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            PlaceholderText = "例如 Ctrl+S  保存"
        };
        shortcutNotes.TextChanged += (_, _) =>
        {
            if (!populatingApplicationEditor && selectedApplication is not null)
            {
                selectedApplication.Tips = shortcutNotes.Text;
            }
        };
        var notesFrame = new Ui.Panel
        {
            Dock = DockStyle.Fill,
            Back = Color.White,
            BackColor = Color.White,
            BorderColor = CardBorder,
            BorderWidth = 1,
            Radius = 8,
            Padding = new Padding(10, 8, 10, 8),
            Margin = Padding.Empty
        };
        shortcutNotes.Enter += (_, _) => notesFrame.BorderColor = AccentColor;
        shortcutNotes.Leave += (_, _) => notesFrame.BorderColor = CardBorder;
        notesFrame.Controls.Add(shortcutNotes);
        layout.Controls.Add(notesFrame, 0, 4);
        editorHint = CreateUiLabel(string.Empty, color: SecondaryColor);
        layout.Controls.Add(editorHint, 0, 5);
        return layout;
    }

    private void LoadApplications()
    {
        applications.Clear();
        foreach ((string name, string tips) in updatedData.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            applications.Add(new ApplicationDraft(name, tips, !updatedDisabledProcesses.Contains(name)));
        }

        SelectApplication(applications.FirstOrDefault());
        applicationSearch.Text = string.Empty;
        RefreshApplicationList();
    }

    private void RefreshApplicationList()
    {
        string keyword = applicationSearch.Text.Trim();
        ApplicationDraft[] visible = applications.Where(app => app.ProcessName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
            app.Tips.Contains(keyword, StringComparison.OrdinalIgnoreCase)).ToArray();
        applicationList.SuspendLayout();
        try
        {
            int scrollOffset = -applicationList.AutoScrollPosition.Y;
            foreach (Control previous in applicationList.Controls.Cast<Control>().ToArray())
            {
                previous.Dispose();
            }

            if (visible.Length == 0)
            {
                Label empty = CreateUiLabel(keyword.Length == 0 ? "暂无应用" : "没有匹配的应用", color: SecondaryColor);
                empty.TextAlign = ContentAlignment.MiddleCenter;
                applicationList.Controls.Add(empty);
            }
            else
            {
                foreach (ApplicationDraft app in visible.Reverse())
                {
                    applicationList.Controls.Add(CreateApplicationRow(app));
                }
            }

            applicationList.AutoScrollPosition = new Point(0, scrollOffset);
        }
        finally
        {
            applicationList.ResumeLayout();
        }

        UpdateApplicationStatus();
    }

    private Control CreateApplicationRow(ApplicationDraft app)
    {
        var row = CreateColumns(83);
        row.Tag = app;
        row.Dock = DockStyle.Top;
        row.Height = ScaleLogicalPixels(53);
        row.BackColor = ReferenceEquals(app, selectedApplication) ? LightBlue : SurfaceColor;
        var select = CreateAction(GetApplicationLabel(app));
        select.Name = "SelectApplication";
        select.Dock = DockStyle.Fill;
        select.Ghost = true;
        select.BorderWidth = 0;
        select.TextAlign = ContentAlignment.MiddleLeft;
        select.ForeColor = InkColor;
        select.Click += (_, _) => SelectApplication(app);
        var toggle = new Ui.Switch
        {
            Checked = app.Enabled,
            Name = "ApplicationDisplaySwitch",
            AccessibleName = $"显示 {GetApplicationLabel(app)} 的提示",
            Width = 42,
            Height = 25,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty
        };
        toggle.CheckedChanged += (_, _) =>
        {
            app.Enabled = toggle.Checked;
            UpdateApplicationStatus();
        };
        var appCell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        appCell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
        appCell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        appCell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var avatar = new Ui.Avatar
        {
            Name = "ApplicationAvatar",
            Text = GetApplicationInitial(app),
            Radius = 7,
            BackColor = GetApplicationAvatarColor(app),
            ForeColor = Color.White,
            Size = new Size(28, 28),
            Anchor = AnchorStyles.None,
            Margin = Padding.Empty
        };
        avatar.Click += (_, _) => SelectApplication(app);
        appCell.Controls.Add(avatar, 0, 0);
        string? detail = GetApplicationDetail(app);
        if (detail is null)
        {
            appCell.Controls.Add(select, 1, 0);
        }
        else
        {
            var identity = CreateRows(30, -1);
            select.Font = headingFont;
            select.Margin = Padding.Empty;
            var detailLabel = CreateUiLabel(detail, color: SecondaryColor);
            detailLabel.Padding = new Padding(7, 0, 0, 4);
            detailLabel.Click += (_, _) => SelectApplication(app);
            identity.Controls.Add(select, 0, 0);
            identity.Controls.Add(detailLabel, 0, 1);
            appCell.Controls.Add(identity, 1, 0);
        }
        row.Controls.Add(appCell, 0, 0);
        row.Controls.Add(toggle, 1, 0);
        return row;
    }

    private static string GetApplicationLabel(ApplicationDraft app) =>
        string.IsNullOrWhiteSpace(app.ProcessName) ? "未命名应用" : app.ProcessName.Trim();

    private static string GetApplicationInitial(ApplicationDraft app) =>
        string.IsNullOrWhiteSpace(app.ProcessName) ? "?" : char.ToUpperInvariant(app.ProcessName.Trim()[0]).ToString();

    private static string? GetApplicationDetail(ApplicationDraft app) => app.ProcessName.Trim().ToLowerInvariant() switch
    {
        "notepad.exe" => "记事本",
        "explorer.exe" => "文件资源管理器",
        "chrome.exe" => "Google Chrome",
        "msedge.exe" => "Microsoft Edge",
        "code.exe" => "Visual Studio Code",
        "windowsterminal.exe" => "Windows Terminal",
        _ => null
    };

    private static Color GetApplicationAvatarColor(ApplicationDraft app) => GetApplicationInitial(app) switch
    {
        "C" => Color.FromArgb(173, 100, 34),
        "E" => Color.FromArgb(30, 133, 112),
        "M" => Color.FromArgb(101, 121, 150),
        "P" or "T" => Color.FromArgb(108, 93, 164),
        _ => AccentColor
    };

    private void SelectApplication(ApplicationDraft? app)
    {
        selectedApplication = app;
        populatingApplicationEditor = true;
        try
        {
            processNameInput.Text = app?.ProcessName ?? string.Empty;
            shortcutNotes.Text = app?.Tips.ReplaceLineEndings() ?? string.Empty;
            applicationEditor.Enabled = app is not null;
        }
        finally
        {
            populatingApplicationEditor = false;
        }

        foreach (Control row in applicationList.Controls)
        {
            row.BackColor = app is not null && ReferenceEquals(app, row.Tag) ? LightBlue : SurfaceColor;
        }

        UpdateApplicationCaptureMode();
        UpdateApplicationStatus();
    }

    private void UpdateSelectedApplicationLabel()
    {
        if (selectedApplication is null)
        {
            return;
        }

        // 失焦发生在选择其他行之前，只替换改名后需要更新的行，保留其他行的点击目标。
        int index = applicationList.Controls.Cast<Control>().ToList().FindIndex(item => ReferenceEquals(item.Tag, selectedApplication));
        if (index < 0 || applicationList.Controls[index].Controls.Find("SelectApplication", true).FirstOrDefault()?.Text ==
            GetApplicationLabel(selectedApplication))
        {
            return;
        }

        applicationList.SuspendLayout();
        try
        {
            applicationList.Controls[index].Dispose();
            Control row = CreateApplicationRow(selectedApplication);
            applicationList.Controls.Add(row);
            applicationList.Controls.SetChildIndex(row, index);
        }
        finally
        {
            applicationList.ResumeLayout();
        }
    }

    private void UpdateApplicationStatus()
    {
        applicationCount.Text = $"共 {applications.Count} 个应用，{applications.Count(app => app.Enabled)} 个已启用";
        editorState.Text = selectedApplication is null ? "未选择应用" : selectedApplication.Enabled ? "已启用" : "已停用";
        editorState.Type = selectedApplication?.Enabled == true ? Ui.TTypeMini.Success : Ui.TTypeMini.Default;
    }

    private void UpdateApplicationCaptureMode()
    {
        bool capture = inputMode.SelectIndex == 1;
        shortcutNotes.CaptureKey = capture ? AppendCapturedShortcut : null;
        shortcutNotes.ShortcutsEnabled = !capture;
        editorHint.Text = capture ? "聚焦说明框并按下组合键。" : "支持多行，每行可填写快捷键和对应说明。";
    }

    private void AppendCapturedShortcut(Keys keyData)
    {
        if (selectedApplication is null || !ShortcutKeyFormatter.TryFormat(keyData, out string shortcut))
        {
            return;
        }

        string existing = shortcutNotes.Text.TrimEnd();
        string lastLine = existing[(existing.LastIndexOf('\n') + 1)..];
        if (!lastLine.Equals(shortcut, StringComparison.OrdinalIgnoreCase))
        {
            shortcutNotes.Text = existing.Length == 0 ? shortcut : existing + Environment.NewLine + shortcut;
        }

        shortcutNotes.SelectionStart = shortcutNotes.TextLength;
        shortcutNotes.SelectionLength = 0;
        shortcutNotes.ScrollToCaret();
        statusLabel.Text = $"已录入 {shortcut}。切换到手动输入可补充说明。";
    }

    private void AddApplication()
    {
        var app = new ApplicationDraft(string.Empty, string.Empty, true);
        applications.Add(app);
        applicationSearch.Text = string.Empty;
        SelectApplication(app);
        RefreshApplicationList();
        Control? row = applicationList.Controls.Cast<Control>().FirstOrDefault(item => ReferenceEquals(item.Tag, app));
        if (row is not null)
        {
            applicationList.ScrollControlIntoView(row);
        }

        processNameInput.Focus();
    }

    private void BrowseProcesses_Click(object? sender, EventArgs e)
    {
        using var picker = new ProcessPickerForm();
        if (picker.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var known = applications.Where(app => !string.IsNullOrWhiteSpace(app.ProcessName))
            .Select(app => ShortcutConfigManager.NormalizeProcessName(app.ProcessName))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<ApplicationDraft> added = picker.SelectedProcessNames
            .Where(known.Add).Select(name => new ApplicationDraft(name, string.Empty, true)).ToList();
        if (added.Count > 0)
        {
            applications.AddRange(added);
            applicationSearch.Text = string.Empty;
            SelectApplication(added[0]);
            RefreshApplicationList();
            shortcutNotes.Focus();
        }

        int skipped = picker.SelectedProcessNames.Count - added.Count;
        statusLabel.Text = skipped == 0 ? $"已添加 {added.Count} 个应用。" : $"已添加 {added.Count} 个应用，跳过 {skipped} 个重复进程。";
    }

    private void DeleteApplication()
    {
        if (selectedApplication is not { } app)
        {
            return;
        }

        int index = applications.IndexOf(app);
        if (index < 0)
        {
            return;
        }

        applications.RemoveAt(index);
        SelectApplication(applications.Count == 0 ? null : applications[Math.Min(index, applications.Count - 1)]);
        RefreshApplicationList();
    }

    private bool TryCollectData(out Dictionary<string, string> data, out HashSet<string> disabled, out string error)
    {
        data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ApplicationDraft app in applications)
        {
            string name = app.ProcessName.Trim();
            string tips = app.Tips.Trim();
            if (name.Length == 0 && tips.Length == 0)
            {
                continue;
            }

            if (name.Length == 0 || tips.Length == 0)
            {
                SelectApplication(app);
                error = name.Length == 0 ? "请填写应用进程名。" : $"请为 {name} 添加快捷键说明。";
                return false;
            }

            string normalized = ShortcutConfigManager.NormalizeProcessName(name);
            if (!data.TryAdd(normalized, tips))
            {
                SelectApplication(app);
                error = $"进程名 {normalized} 重复，请合并后再保存。";
                return false;
            }

            if (!app.Enabled)
            {
                disabled.Add(normalized);
            }
        }

        error = string.Empty;
        return true;
    }

    private sealed class ApplicationDraft(string processName, string tips, bool enabled)
    {
        internal string ProcessName { get; set; } = processName;
        internal string Tips { get; set; } = tips;
        internal bool Enabled { get; set; } = enabled;
    }
}
