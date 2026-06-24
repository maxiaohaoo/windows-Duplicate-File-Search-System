using System.Diagnostics.CodeAnalysis;
using System.Security;
using Microsoft.Win32;
using DuplicateFileFinder.Core.Defaults;
using DuplicateFileFinder.Core.Enums;
using DuplicateFileFinder.Core.Models;
using DuplicateFileFinder.Core.Services;

namespace DuplicateFileFinder.WinForms;

/// <summary>
/// 重复文件查找工具主窗体。
/// 阶段4负责目标选择、过滤条件、黑名单管理、扫描进度、状态栏和结果展示。
/// </summary>
public sealed class MainForm : Form
{
    private readonly RadioButton driveModeRadioButton = new() { Text = "扫描盘符", AutoSize = true };
    private readonly RadioButton folderModeRadioButton = new() { Text = "扫描指定文件夹", AutoSize = true };
    private readonly CheckedListBox driveCheckedListBox = new() { CheckOnClick = true };
    private readonly TextBox folderTextBox = new();
    private readonly Button browseFolderButton = new() { Text = "浏览..." };
    private readonly TextBox extensionTextBox = new();
    private readonly RadioButton singleThreadRadioButton = new() { Text = "单线程", AutoSize = true };
    private readonly RadioButton multiThreadRadioButton = new() { Text = "多线程", AutoSize = true };
    private readonly ListBox blackListBox = new();
    private readonly TextBox blackListTextBox = new();
    private readonly Button addBlackListButton = new() { Text = "添加" };
    private readonly Button removeBlackListButton = new() { Text = "删除" };
    private readonly Button restoreBlackListButton = new() { Text = "恢复默认" };
    private readonly Button startButton = new() { Text = "开始扫描" };
    private readonly Button cancelButton = new() { Text = "取消扫描", Enabled = false };
    private readonly Button importCsvButton = new() { Text = "导入 CSV" };
    private readonly Button exportCsvButton = new() { Text = "导出 CSV" };
    private readonly Button deleteSelectedButton = new() { Text = "删除所选" };
    private readonly ProgressBar progressBar = new();
    private readonly Label progressLabel = new() { Text = "准备就绪", AutoEllipsis = true };
    private readonly ListView resultListView = new()
    {
        CheckBoxes = true,
        FullRowSelect = true,
        GridLines = true,
        HideSelection = false,
        MultiSelect = false,
        UseCompatibleStateImageBehavior = false,
        View = View.Details,
        VirtualMode = true,
    };

    private readonly ToolStripStatusLabel summaryStatusLabel = new("总文件数：0");
    private readonly ToolStripStatusLabel duplicateGroupStatusLabel = new("重复组数：0");
    private readonly ToolStripStatusLabel duplicateFileStatusLabel = new("重复文件数：0");
    private readonly ToolStripStatusLabel releasableStatusLabel = new("可释放空间：0 B");
    private readonly ToolStripStatusLabel longPathStatusLabel = new();
    private readonly List<ResultListItem> resultItems = [];
    private readonly List<DuplicateFileGroup> currentGroups = [];
    private readonly DuplicateScanner scanner = new(
        new FileEnumerator(new BlackListMatcher(), new ExtensionFilter()),
        new Sha256HashCalculator(),
        new ByteComparer());
    private readonly CsvResultStore resultStore = new();
    private readonly RecycleBinDeletionService deletionService = new();
    private readonly ContextMenuStrip resultContextMenuStrip = new();

    private CancellationTokenSource? cancellationTokenSource;
    private Font? groupRowFont;
    private bool isLongPathEnabled;

    /// <summary>
    /// 初始化主窗体并构建全部界面控件。
    /// </summary>
    public MainForm()
    {
        Text = "Windows 重复文件查找工具";
        MinimumSize = new Size(1100, 720);
        StartPosition = FormStartPosition.CenterScreen;

        InitializeControls();
        Load += MainForm_Load;
        FormClosing += MainForm_FormClosing;
    }

    /// <summary>
    /// 创建窗体布局、绑定事件，并填充默认控件状态。
    /// </summary>
    private void InitializeControls()
    {
        driveModeRadioButton.Checked = true;
        multiThreadRadioButton.Checked = true;

        driveModeRadioButton.CheckedChanged += (_, _) => UpdateTargetModeState();
        folderModeRadioButton.CheckedChanged += (_, _) => UpdateTargetModeState();
        browseFolderButton.Click += BrowseFolderButton_Click;
        addBlackListButton.Click += AddBlackListButton_Click;
        removeBlackListButton.Click += RemoveBlackListButton_Click;
        restoreBlackListButton.Click += (_, _) => LoadDefaultBlackList();
        startButton.Click += StartButton_Click;
        cancelButton.Click += CancelButton_Click;
        importCsvButton.Click += ImportCsvButton_Click;
        exportCsvButton.Click += ExportCsvButton_Click;
        deleteSelectedButton.Click += DeleteSelectedButton_Click;
        resultListView.RetrieveVirtualItem += ResultListView_RetrieveVirtualItem;
        resultListView.ItemCheck += ResultListView_ItemCheck;
        resultListView.MouseUp += ResultListView_MouseUp;

        resultListView.Columns.Add("类型/路径", 520);
        resultListView.Columns.Add("大小", 110, HorizontalAlignment.Right);
        resultListView.Columns.Add("修改时间", 160);
        resultListView.Columns.Add("SHA256 / 可释放空间", 260);
        resultListView.Columns.Add("状态", 120);

        TableLayoutPanel rootLayout = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(10),
        };
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 165));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

        rootLayout.Controls.Add(BuildTargetPanel(), 0, 0);
        rootLayout.Controls.Add(BuildBlackListPanel(), 0, 1);
        rootLayout.Controls.Add(BuildActionPanel(), 0, 2);
        rootLayout.Controls.Add(resultListView, 0, 3);
        rootLayout.Controls.Add(BuildStatusStrip(), 0, 4);

        Controls.Add(rootLayout);
        InitializeResultContextMenu();
        LoadDefaultBlackList();
        UpdateTargetModeState();
    }

    /// <summary>
    /// 初始化结果列表右键菜单。
    /// </summary>
    private void InitializeResultContextMenu()
    {
        resultContextMenuStrip.Items.Add("反选本组", null, (_, _) => ToggleCurrentGroupSelection());
        resultContextMenuStrip.Items.Add("保留最新", null, (_, _) => KeepNewestInCurrentGroup());
        resultContextMenuStrip.Items.Add("保留最旧", null, (_, _) => KeepOldestInCurrentGroup());
    }

    /// <summary>
    /// 构建扫描目标和过滤条件面板。
    /// </summary>
    /// <returns>目标选择面板。</returns>
    private Control BuildTargetPanel()
    {
        GroupBox groupBox = new()
        {
            Text = "扫描范围与过滤",
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
        };

        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 4,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        FlowLayoutPanel modePanel = new() { Dock = DockStyle.Fill };
        modePanel.Controls.Add(driveModeRadioButton);
        modePanel.Controls.Add(folderModeRadioButton);

        driveCheckedListBox.Dock = DockStyle.Fill;
        folderTextBox.Dock = DockStyle.Fill;
        extensionTextBox.Dock = DockStyle.Fill;
        extensionTextBox.PlaceholderText = ".jpg,.png,.pdf；留空表示扫描全部文件";

        FlowLayoutPanel folderPanel = new() { Dock = DockStyle.Fill };
        folderPanel.Controls.Add(folderTextBox);
        folderPanel.Controls.Add(browseFolderButton);
        folderTextBox.Width = 520;

        FlowLayoutPanel concurrencyPanel = new() { Dock = DockStyle.Fill };
        concurrencyPanel.Controls.Add(singleThreadRadioButton);
        concurrencyPanel.Controls.Add(multiThreadRadioButton);

        layout.Controls.Add(new Label { Text = "模式", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        layout.Controls.Add(modePanel, 1, 0);
        layout.SetColumnSpan(modePanel, 3);
        layout.Controls.Add(new Label { Text = "盘符", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        layout.Controls.Add(driveCheckedListBox, 1, 1);
        layout.SetColumnSpan(driveCheckedListBox, 3);
        layout.Controls.Add(new Label { Text = "文件夹", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        layout.Controls.Add(folderPanel, 1, 2);
        layout.SetColumnSpan(folderPanel, 3);
        layout.Controls.Add(new Label { Text = "扩展名过滤", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
        layout.Controls.Add(extensionTextBox, 1, 3);
        layout.Controls.Add(new Label { Text = "并发模式", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 3);
        layout.Controls.Add(concurrencyPanel, 3, 3);

        groupBox.Controls.Add(layout);
        return groupBox;
    }

    /// <summary>
    /// 构建黑名单管理面板。
    /// </summary>
    /// <returns>黑名单管理面板。</returns>
    private Control BuildBlackListPanel()
    {
        GroupBox groupBox = new()
        {
            Text = "黑名单目录（仅本次运行有效）",
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
        };

        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        blackListBox.Dock = DockStyle.Fill;
        blackListTextBox.Dock = DockStyle.Fill;
        blackListTextBox.PlaceholderText = "输入要排除的目录路径";

        FlowLayoutPanel buttonPanel = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        buttonPanel.Controls.Add(addBlackListButton);
        buttonPanel.Controls.Add(removeBlackListButton);
        buttonPanel.Controls.Add(restoreBlackListButton);

        layout.Controls.Add(blackListBox, 0, 0);
        layout.SetColumnSpan(blackListBox, 2);
        layout.Controls.Add(blackListTextBox, 0, 1);
        layout.Controls.Add(buttonPanel, 1, 1);

        groupBox.Controls.Add(layout);
        return groupBox;
    }

    /// <summary>
    /// 构建操作按钮与进度条面板。
    /// </summary>
    /// <returns>操作面板。</returns>
    private Control BuildActionPanel()
    {
        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 7,
            RowCount = 1,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));

        progressBar.Dock = DockStyle.Fill;
        progressLabel.Dock = DockStyle.Fill;
        progressLabel.TextAlign = ContentAlignment.MiddleLeft;

        layout.Controls.Add(startButton, 0, 0);
        layout.Controls.Add(cancelButton, 1, 0);
        layout.Controls.Add(importCsvButton, 2, 0);
        layout.Controls.Add(exportCsvButton, 3, 0);
        layout.Controls.Add(deleteSelectedButton, 4, 0);
        layout.Controls.Add(progressLabel, 5, 0);
        layout.Controls.Add(progressBar, 6, 0);

        return layout;
    }

    /// <summary>
    /// 构建底部状态栏。
    /// </summary>
    /// <returns>状态栏控件。</returns>
    private Control BuildStatusStrip()
    {
        StatusStrip statusStrip = new()
        {
            Dock = DockStyle.Fill,
            SizingGrip = false,
        };
        statusStrip.Items.Add(summaryStatusLabel);
        statusStrip.Items.Add(new ToolStripStatusLabel("|"));
        statusStrip.Items.Add(duplicateGroupStatusLabel);
        statusStrip.Items.Add(new ToolStripStatusLabel("|"));
        statusStrip.Items.Add(duplicateFileStatusLabel);
        statusStrip.Items.Add(new ToolStripStatusLabel("|"));
        statusStrip.Items.Add(releasableStatusLabel);
        statusStrip.Items.Add(new ToolStripStatusLabel("|"));
        statusStrip.Items.Add(longPathStatusLabel);

        return statusStrip;
    }

    /// <summary>
    /// 窗体加载时检测长路径状态并加载可用盘符。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">事件参数。</param>
    private void MainForm_Load(object? sender, EventArgs e)
    {
        isLongPathEnabled = DetectLongPathEnabled();
        longPathStatusLabel.Text = isLongPathEnabled
            ? "长路径支持：已启用"
            : "长路径支持：未启用（超长路径将被跳过）";

        LoadDrives();
    }

    /// <summary>
    /// 窗体关闭时请求取消仍在运行的扫描任务。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">窗体关闭参数。</param>
    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        cancellationTokenSource?.Cancel();
        cancellationTokenSource?.Dispose();
        groupRowFont?.Dispose();
    }

    /// <summary>
    /// 根据当前计算机逻辑盘符填充盘符选择列表。
    /// </summary>
    private void LoadDrives()
    {
        driveCheckedListBox.Items.Clear();
        foreach (DriveInfo driveInfo in DriveInfo.GetDrives())
        {
            driveCheckedListBox.Items.Add(driveInfo.RootDirectory.FullName, isChecked: false);
        }
    }

    /// <summary>
    /// 将黑名单恢复为需求书规定的默认目录集合。
    /// </summary>
    private void LoadDefaultBlackList()
    {
        blackListBox.Items.Clear();
        foreach (string blackListPath in DefaultBlackListPaths.Values)
        {
            blackListBox.Items.Add(blackListPath);
        }
    }

    /// <summary>
    /// 按当前扫描模式启用或禁用盘符和文件夹控件。
    /// </summary>
    private void UpdateTargetModeState()
    {
        bool isDriveMode = driveModeRadioButton.Checked;
        driveCheckedListBox.Enabled = isDriveMode;
        folderTextBox.Enabled = !isDriveMode;
        browseFolderButton.Enabled = !isDriveMode;
    }

    /// <summary>
    /// 打开系统文件夹选择对话框。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">事件参数。</param>
    private void BrowseFolderButton_Click(object? sender, EventArgs e)
    {
        using FolderBrowserDialog dialog = new()
        {
            Description = "选择要扫描的文件夹",
            UseDescriptionForTitle = true,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            folderTextBox.Text = dialog.SelectedPath;
        }
    }

    /// <summary>
    /// 添加用户输入的黑名单目录。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">事件参数。</param>
    private void AddBlackListButton_Click(object? sender, EventArgs e)
    {
        string path = blackListTextBox.Text.Trim();
        if (path.Length == 0)
        {
            return;
        }

        bool alreadyExists = blackListBox.Items
            .Cast<string>()
            .Any(item => item.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (!alreadyExists)
        {
            blackListBox.Items.Add(path);
        }

        blackListTextBox.Clear();
    }

    /// <summary>
    /// 删除当前选中的黑名单目录。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">事件参数。</param>
    private void RemoveBlackListButton_Click(object? sender, EventArgs e)
    {
        if (blackListBox.SelectedIndex >= 0)
        {
            blackListBox.Items.RemoveAt(blackListBox.SelectedIndex);
        }
    }

    /// <summary>
    /// 启动后台扫描任务。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">事件参数。</param>
    private async void StartButton_Click(object? sender, EventArgs e)
    {
        if (!TryBuildRequest(out ScanRequest? request))
        {
            return;
        }

        SetScanningState(isScanning: true);
        ClearResults();

        cancellationTokenSource?.Dispose();
        cancellationTokenSource = new CancellationTokenSource();
        CancellationToken token = cancellationTokenSource.Token;
        Progress<ScanProgress> progress = new(ApplyProgress);

        try
        {
            ScanResult result = await Task.Run(
                () => scanner.Scan(request, progress, token),
                token);
            ApplyResult(result);
        }
        catch (OperationCanceledException)
        {
            progressLabel.Text = "扫描已取消";
        }
        catch (Exception ex)
        {
            progressLabel.Text = "扫描异常结束";
            MessageBox.Show(this, ex.Message, "扫描失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetScanningState(isScanning: false);
        }
    }

    /// <summary>
    /// 请求取消当前扫描。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">事件参数。</param>
    private void CancelButton_Click(object? sender, EventArgs e)
    {
        cancellationTokenSource?.Cancel();
        cancelButton.Enabled = false;
        progressLabel.Text = "正在取消扫描...";
    }

    /// <summary>
    /// 从 CSV 文件导入重复文件结果。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">事件参数。</param>
    private void ImportCsvButton_Click(object? sender, EventArgs e)
    {
        using OpenFileDialog dialog = new()
        {
            Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*",
            Title = "导入重复文件结果",
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            IReadOnlyList<DuplicateFileGroup> groups = resultStore.Import(dialog.FileName);
            ApplyImportedGroups(groups);
            progressLabel.Text = $"已导入 {groups.Count} 个有效重复组";
        }
        catch (Exception ex) when (IsUserVisibleFileException(ex))
        {
            MessageBox.Show(this, ex.Message, "导入失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// 将当前结果导出为 UTF-8 BOM CSV 文件。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">事件参数。</param>
    private void ExportCsvButton_Click(object? sender, EventArgs e)
    {
        if (currentGroups.Count == 0)
        {
            MessageBox.Show(this, "当前没有可导出的结果。", "导出 CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using SaveFileDialog dialog = new()
        {
            Filter = "CSV 文件 (*.csv)|*.csv",
            FileName = $"DuplicateFiles_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
            Title = "导出重复文件结果",
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            resultStore.Export(currentGroups, dialog.FileName);
            progressLabel.Text = $"CSV 已导出：{dialog.FileName}";
        }
        catch (Exception ex) when (IsUserVisibleFileException(ex))
        {
            MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// 删除结果列表中勾选的文件，删除方式固定为移动到回收站。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">事件参数。</param>
    private void DeleteSelectedButton_Click(object? sender, EventArgs e)
    {
        List<DuplicateFileEntry> selectedEntries = GetCheckedNormalEntries();
        if (selectedEntries.Count == 0)
        {
            MessageBox.Show(this, "请先勾选要删除的文件。", "删除所选", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string? validationError = ValidateDeletionSelection(selectedEntries);
        if (validationError is not null)
        {
            MessageBox.Show(this, validationError, "不能删除", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        long releasableBytes = selectedEntries.Sum(entry => entry.FileSizeBytes);
        DialogResult confirmResult = MessageBox.Show(
            this,
            $"即将移动到回收站：{selectedEntries.Count} 个文件\r\n预计释放空间：{FormatBytes(releasableBytes)}",
            "确认删除",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Warning);
        if (confirmResult != DialogResult.OK)
        {
            return;
        }

        IReadOnlyList<string> warnings = deletionService.MoveToRecycleBin(selectedEntries);
        IReadOnlyList<DuplicateFileGroup> refreshedGroups = RefreshAvailabilityAndFilterGroups(currentGroups);
        ApplyImportedGroups(refreshedGroups);

        progressLabel.Text = warnings.Count == 0
            ? "所选文件已移动到回收站"
            : $"删除完成，包含 {warnings.Count} 条警告";
    }

    /// <summary>
    /// 根据界面输入构建核心扫描请求。
    /// </summary>
    /// <param name="request">构建成功后的扫描请求。</param>
    /// <returns>构建成功时返回 true，否则返回 false。</returns>
    private bool TryBuildRequest([NotNullWhen(true)] out ScanRequest? request)
    {
        ScanTargetMode targetMode = driveModeRadioButton.Checked
            ? ScanTargetMode.Drive
            : ScanTargetMode.Folder;
        List<string> targetPaths = targetMode == ScanTargetMode.Drive
            ? driveCheckedListBox.CheckedItems.Cast<string>().ToList()
            : [folderTextBox.Text.Trim()];

        if (targetPaths.Count == 0 || targetPaths.Any(string.IsNullOrWhiteSpace))
        {
            MessageBox.Show(this, "请先选择扫描范围。", "无法开始扫描", MessageBoxButtons.OK, MessageBoxIcon.Information);
            request = null;
            return false;
        }

        IReadOnlyList<string> extensionFilters = ParseExtensionFilters(extensionTextBox.Text);
        IReadOnlyList<string> blackListPaths = blackListBox.Items.Cast<string>().ToList();
        ScanConcurrencyMode concurrencyMode = multiThreadRadioButton.Checked
            ? ScanConcurrencyMode.MultiThread
            : ScanConcurrencyMode.SingleThread;

        request = new ScanRequest(
            targetMode,
            targetPaths,
            blackListPaths,
            extensionFilters,
            concurrencyMode);
        return true;
    }

    /// <summary>
    /// 解析扩展名输入框。
    /// </summary>
    /// <param name="value">用户输入的逗号分隔扩展名。</param>
    /// <returns>去除空白后的扩展名列表。</returns>
    private static IReadOnlyList<string> ParseExtensionFilters(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        return value
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(item => item.Trim())
            .Where(item => item.Length > 0)
            .ToList();
    }

    /// <summary>
    /// 应用核心层发出的扫描进度，更新状态文本和进度条。
    /// </summary>
    /// <param name="scanProgress">核心层已节流的扫描进度。</param>
    private void ApplyProgress(ScanProgress scanProgress)
    {
        progressLabel.Text = scanProgress.Message;

        switch (scanProgress.Stage)
        {
            case ProgressStage.EnumeratingFiles:
                progressBar.Style = ProgressBarStyle.Marquee;
                progressBar.Value = 0;
                summaryStatusLabel.Text = $"总文件数：{scanProgress.DiscoveredFileCount}";
                break;
            case ProgressStage.ProcessingFiles:
                progressBar.Style = ProgressBarStyle.Continuous;
                progressBar.Maximum = Math.Max(1, scanProgress.TotalFileCount);
                progressBar.Value = Math.Min(scanProgress.ProcessedFileCount, progressBar.Maximum);
                summaryStatusLabel.Text = $"总文件数：{scanProgress.TotalFileCount}";
                break;
            case ProgressStage.Completed:
            case ProgressStage.Canceled:
            case ProgressStage.Failed:
                progressBar.Style = ProgressBarStyle.Continuous;
                progressBar.Value = progressBar.Maximum;
                break;
        }
    }

    /// <summary>
    /// 将扫描结果渲染到状态栏和虚拟结果列表。
    /// </summary>
    /// <param name="result">扫描完成后得到的结果。</param>
    private void ApplyResult(ScanResult result)
    {
        UpdateSummary(result.Summary);
        BuildResultItems(result.Groups);

        if (result.Warnings.Count > 0)
        {
            progressLabel.Text = result.Warnings.Contains("扫描已取消", StringComparer.OrdinalIgnoreCase)
                ? "扫描已取消"
                : $"扫描完成，包含 {result.Warnings.Count} 条警告";
        }
    }

    /// <summary>
    /// 应用从 CSV 导入或删除后重建的重复文件组。
    /// </summary>
    /// <param name="groups">已经完成有效性过滤的重复文件组。</param>
    private void ApplyImportedGroups(IReadOnlyList<DuplicateFileGroup> groups)
    {
        ScanSummary summary = BuildSummary(groups);
        UpdateSummary(summary);
        BuildResultItems(groups);
    }

    /// <summary>
    /// 更新底部摘要状态栏。
    /// </summary>
    /// <param name="summary">扫描摘要。</param>
    private void UpdateSummary(ScanSummary summary)
    {
        summaryStatusLabel.Text = $"总文件数：{summary.TotalFileCount}";
        duplicateGroupStatusLabel.Text = $"重复组数：{summary.DuplicateGroupCount}";
        duplicateFileStatusLabel.Text = $"重复文件数：{summary.DuplicateFileCount}";
        releasableStatusLabel.Text = $"可释放空间：{FormatBytes(summary.ReleasableBytes)}";
    }

    /// <summary>
    /// 将重复文件组转换为虚拟列表行，并自动定位可释放空间最大的组。
    /// </summary>
    /// <param name="groups">按可释放空间降序排列的重复文件组。</param>
    private void BuildResultItems(IReadOnlyList<DuplicateFileGroup> groups)
    {
        resultItems.Clear();
        currentGroups.Clear();
        currentGroups.AddRange(groups);

        foreach (DuplicateFileGroup group in groups)
        {
            resultItems.Add(new ResultListItem(
                isGroup: true,
                group,
                entry: null,
                $"重复组：{group.Entries.Count} 个文件",
                FormatBytes(group.FileSizeBytes),
                string.Empty,
                $"可释放 {FormatBytes(group.ReleasableBytes)}",
                string.Empty));

            foreach (DuplicateFileEntry entry in group.Entries)
            {
                resultItems.Add(new ResultListItem(
                    isGroup: false,
                    group,
                    entry,
                    entry.FilePath,
                    FormatBytes(entry.FileSizeBytes),
                    entry.ModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
                    entry.Sha256,
                    FormatAvailabilityStatus(entry.AvailabilityStatus)));
            }
        }

        resultListView.VirtualListSize = resultItems.Count;
        resultListView.Invalidate();

        if (resultItems.Count > 0)
        {
            resultListView.SelectedIndices.Clear();
            resultListView.SelectedIndices.Add(0);
            resultListView.EnsureVisible(0);
        }
    }

    /// <summary>
    /// 清空结果列表和摘要状态。
    /// </summary>
    private void ClearResults()
    {
        resultItems.Clear();
        currentGroups.Clear();
        resultListView.VirtualListSize = 0;
        UpdateSummary(new ScanSummary(0, 0, 0, 0, isLongPathEnabled));
    }

    /// <summary>
    /// 按扫描状态切换按钮和输入控件的可用性。
    /// </summary>
    /// <param name="isScanning">当前是否正在扫描。</param>
    private void SetScanningState(bool isScanning)
    {
        startButton.Enabled = !isScanning;
        cancelButton.Enabled = isScanning;
        driveModeRadioButton.Enabled = !isScanning;
        folderModeRadioButton.Enabled = !isScanning;
        driveCheckedListBox.Enabled = !isScanning && driveModeRadioButton.Checked;
        folderTextBox.Enabled = !isScanning && folderModeRadioButton.Checked;
        browseFolderButton.Enabled = !isScanning && folderModeRadioButton.Checked;
        extensionTextBox.Enabled = !isScanning;
        singleThreadRadioButton.Enabled = !isScanning;
        multiThreadRadioButton.Enabled = !isScanning;
        blackListBox.Enabled = !isScanning;
        blackListTextBox.Enabled = !isScanning;
        addBlackListButton.Enabled = !isScanning;
        removeBlackListButton.Enabled = !isScanning;
        restoreBlackListButton.Enabled = !isScanning;
        importCsvButton.Enabled = !isScanning;
        exportCsvButton.Enabled = !isScanning;
        deleteSelectedButton.Enabled = !isScanning;

        if (!isScanning)
        {
            progressBar.Style = ProgressBarStyle.Continuous;
        }
    }

    /// <summary>
    /// 为虚拟列表按需创建可见行。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">虚拟列表取数参数。</param>
    private void ResultListView_RetrieveVirtualItem(object? sender, RetrieveVirtualItemEventArgs e)
    {
        if (e.ItemIndex < 0 || e.ItemIndex >= resultItems.Count)
        {
            e.Item = new ListViewItem(string.Empty);
            return;
        }

        ResultListItem item = resultItems[e.ItemIndex];
        groupRowFont ??= new Font(resultListView.Font, FontStyle.Bold);
        ListViewItem listViewItem = new(item.DisplayName)
        {
            Checked = !item.IsGroup && item.IsCheckedForDeletion,
            Font = item.IsGroup ? groupRowFont : resultListView.Font,
        };
        listViewItem.SubItems.Add(item.FileSizeText);
        listViewItem.SubItems.Add(item.ModifiedText);
        listViewItem.SubItems.Add(item.HashOrReleasableText);
        listViewItem.SubItems.Add(item.StatusText);
        e.Item = listViewItem;
    }

    /// <summary>
    /// 在虚拟列表中同步用户勾选状态。
    /// 组标题行不允许被勾选，只有正常文件行可以作为删除目标。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">勾选状态变更参数。</param>
    private void ResultListView_ItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (e.Index < 0 || e.Index >= resultItems.Count)
        {
            return;
        }

        ResultListItem item = resultItems[e.Index];
        if (item.IsGroup || item.Entry?.AvailabilityStatus != FileAvailabilityStatus.Normal)
        {
            e.NewValue = CheckState.Unchecked;
            item.IsCheckedForDeletion = false;
            return;
        }

        item.IsCheckedForDeletion = e.NewValue == CheckState.Checked;
    }

    /// <summary>
    /// 在结果列表上显示右键辅助选择菜单。
    /// </summary>
    /// <param name="sender">事件发送者。</param>
    /// <param name="e">鼠标事件参数。</param>
    private void ResultListView_MouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right || resultItems.Count == 0)
        {
            return;
        }

        ListViewItem? hitItem = resultListView.GetItemAt(e.X, e.Y);
        if (hitItem is not null)
        {
            resultListView.SelectedIndices.Clear();
            resultListView.SelectedIndices.Add(hitItem.Index);
        }

        if (GetCurrentGroup() is not null)
        {
            resultContextMenuStrip.Show(resultListView, e.Location);
        }
    }

    /// <summary>
    /// 反选当前重复组中的正常文件。
    /// </summary>
    private void ToggleCurrentGroupSelection()
    {
        DuplicateFileGroup? group = GetCurrentGroup();
        if (group is null)
        {
            return;
        }

        foreach (ResultListItem item in GetFileItemsInGroup(group))
        {
            if (item.Entry?.AvailabilityStatus == FileAvailabilityStatus.Normal)
            {
                item.IsCheckedForDeletion = !item.IsCheckedForDeletion;
            }
        }

        resultListView.Invalidate();
    }

    /// <summary>
    /// 当前组保留最新文件，其余正常文件选为删除目标。
    /// </summary>
    private void KeepNewestInCurrentGroup()
    {
        DuplicateFileGroup? group = GetCurrentGroup();
        if (group is not null)
        {
            KeepOneFileInGroup(group, keepNewest: true);
        }
    }

    /// <summary>
    /// 当前组保留最旧文件，其余正常文件选为删除目标。
    /// </summary>
    private void KeepOldestInCurrentGroup()
    {
        DuplicateFileGroup? group = GetCurrentGroup();
        if (group is not null)
        {
            KeepOneFileInGroup(group, keepNewest: false);
        }
    }

    /// <summary>
    /// 在指定组内保留一个文件，并勾选其余正常文件。
    /// </summary>
    /// <param name="group">目标重复文件组。</param>
    /// <param name="keepNewest">为 true 时保留最新文件，否则保留最旧文件。</param>
    private void KeepOneFileInGroup(DuplicateFileGroup group, bool keepNewest)
    {
        List<ResultListItem> normalItems = GetFileItemsInGroup(group)
            .Where(item => item.Entry?.AvailabilityStatus == FileAvailabilityStatus.Normal)
            .ToList();

        if (normalItems.Count < 2)
        {
            return;
        }

        ResultListItem keepItem = keepNewest
            ? normalItems.OrderByDescending(item => item.Entry!.ModifiedUtc).First()
            : normalItems.OrderBy(item => item.Entry!.ModifiedUtc).First();

        foreach (ResultListItem item in normalItems)
        {
            item.IsCheckedForDeletion = !ReferenceEquals(item, keepItem);
        }

        resultListView.Invalidate();
    }

    /// <summary>
    /// 获取结果列表当前选中行所属的重复文件组。
    /// </summary>
    /// <returns>当前组；没有选中行时返回 null。</returns>
    private DuplicateFileGroup? GetCurrentGroup()
    {
        if (resultListView.SelectedIndices.Count == 0)
        {
            return null;
        }

        int selectedIndex = resultListView.SelectedIndices[0];
        return selectedIndex >= 0 && selectedIndex < resultItems.Count
            ? resultItems[selectedIndex].Group
            : null;
    }

    /// <summary>
    /// 获取指定重复组对应的文件行。
    /// </summary>
    /// <param name="group">重复文件组。</param>
    /// <returns>该组下的文件行。</returns>
    private IEnumerable<ResultListItem> GetFileItemsInGroup(DuplicateFileGroup group)
    {
        return resultItems.Where(item => !item.IsGroup && ReferenceEquals(item.Group, group));
    }

    /// <summary>
    /// 获取界面中已经勾选且状态正常的文件条目。
    /// </summary>
    /// <returns>待删除文件条目。</returns>
    private List<DuplicateFileEntry> GetCheckedNormalEntries()
    {
        return resultItems
            .Where(item => item.IsCheckedForDeletion)
            .Select(item => item.Entry)
            .Where(entry => entry is not null && entry.AvailabilityStatus == FileAvailabilityStatus.Normal)
            .Cast<DuplicateFileEntry>()
            .ToList();
    }

    /// <summary>
    /// 校验删除选择是否满足每组至少保留一个正常文件的规则。
    /// </summary>
    /// <param name="selectedEntries">用户选择删除的文件条目。</param>
    /// <returns>校验失败时返回错误文本，成功时返回 null。</returns>
    private string? ValidateDeletionSelection(IReadOnlyList<DuplicateFileEntry> selectedEntries)
    {
        HashSet<string> selectedPaths = selectedEntries
            .Select(entry => entry.FilePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (DuplicateFileGroup group in currentGroups)
        {
            List<DuplicateFileEntry> normalEntries = group.Entries
                .Where(entry => entry.AvailabilityStatus == FileAvailabilityStatus.Normal)
                .ToList();
            int selectedInGroup = normalEntries.Count(entry => selectedPaths.Contains(entry.FilePath));

            if (selectedInGroup > 0 && selectedInGroup >= normalEntries.Count)
            {
                return $"重复组必须至少保留一个文件：{group.GroupId}";
            }
        }

        return null;
    }

    /// <summary>
    /// 删除或导入后重新检查文件存在性，并剔除正常文件数不足 2 的组。
    /// </summary>
    /// <param name="groups">待刷新的重复文件组。</param>
    /// <returns>刷新后的有效重复文件组。</returns>
    private static IReadOnlyList<DuplicateFileGroup> RefreshAvailabilityAndFilterGroups(
        IReadOnlyList<DuplicateFileGroup> groups)
    {
        return groups
            .Select(RefreshGroupAvailability)
            .Where(group => group is not null)
            .Cast<DuplicateFileGroup>()
            .OrderByDescending(group => group.ReleasableBytes)
            .ThenBy(group => group.GroupId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// 刷新单个重复组内文件状态。
    /// </summary>
    /// <param name="group">待刷新的重复文件组。</param>
    /// <returns>有效重复组；正常文件数不足 2 时返回 null。</returns>
    private static DuplicateFileGroup? RefreshGroupAvailability(DuplicateFileGroup group)
    {
        List<DuplicateFileEntry> refreshedEntries = group.Entries
            .Select(entry => entry with
            {
                AvailabilityStatus = File.Exists(entry.FilePath)
                    ? FileAvailabilityStatus.Normal
                    : FileAvailabilityStatus.MissingOrMoved,
            })
            .ToList();

        int normalEntryCount = refreshedEntries
            .Count(entry => entry.AvailabilityStatus == FileAvailabilityStatus.Normal);
        if (normalEntryCount < 2)
        {
            return null;
        }

        long releasableBytes = (normalEntryCount - 1) * group.FileSizeBytes;
        return group with
        {
            Entries = refreshedEntries,
            ReleasableBytes = releasableBytes,
        };
    }

    /// <summary>
    /// 根据当前有效分组构建界面摘要。
    /// </summary>
    /// <param name="groups">重复文件组。</param>
    /// <returns>扫描摘要。</returns>
    private ScanSummary BuildSummary(IReadOnlyList<DuplicateFileGroup> groups)
    {
        int totalFileCount = groups.Sum(group => group.Entries.Count);
        int duplicateFileCount = groups.Sum(group => group.Entries.Count);
        long releasableBytes = groups.Sum(group => group.ReleasableBytes);

        return new ScanSummary(
            totalFileCount,
            groups.Count,
            duplicateFileCount,
            releasableBytes,
            isLongPathEnabled);
    }

    /// <summary>
    /// 判断异常是否适合直接展示给用户。
    /// </summary>
    /// <param name="exception">待判断异常。</param>
    /// <returns>属于文件操作或格式错误时返回 true。</returns>
    private static bool IsUserVisibleFileException(Exception exception)
    {
        return exception is UnauthorizedAccessException
            or PathTooLongException
            or IOException
            or DirectoryNotFoundException
            or SecurityException
            or InvalidDataException
            or FormatException;
    }

    /// <summary>
    /// 检测 Windows 长路径策略是否启用。
    /// </summary>
    /// <returns>已启用时返回 true，否则返回 false。</returns>
    private static bool DetectLongPathEnabled()
    {
        try
        {
            object? value = Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FileSystem",
                "LongPathsEnabled",
                defaultValue: 0);
            return value is int intValue && intValue == 1;
        }
        catch (Exception ex) when (ex is SecurityException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// 将字节数格式化为易读文本。
    /// </summary>
    /// <param name="bytes">字节数。</param>
    /// <returns>格式化后的大小文本。</returns>
    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unitIndex = 0;
        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return unitIndex == 0
            ? $"{bytes} B"
            : $"{value:0.##} {units[unitIndex]}";
    }

    /// <summary>
    /// 将文件状态转换为中文显示文本。
    /// </summary>
    /// <param name="status">文件可用状态。</param>
    /// <returns>中文状态文本。</returns>
    private static string FormatAvailabilityStatus(FileAvailabilityStatus status)
    {
        return status switch
        {
            FileAvailabilityStatus.Normal => "正常",
            FileAvailabilityStatus.MissingOrMoved => "不存在/已移动",
            _ => "未知",
        };
    }
}
