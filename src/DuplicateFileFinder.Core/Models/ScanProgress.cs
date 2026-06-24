using DuplicateFileFinder.Core.Enums;

namespace DuplicateFileFinder.Core.Models;

/// <summary>
/// 表示扫描进度回调的数据载体。
/// 阶段3将使用该模型承载两阶段进度、强制刷新和取消状态。
/// </summary>
/// <param name="Stage">当前进度阶段。</param>
/// <param name="DiscoveredFileCount">枚举阶段已发现的文件数。</param>
/// <param name="ProcessedFileCount">处理阶段已处理的文件数。</param>
/// <param name="TotalFileCount">处理阶段总文件数。</param>
/// <param name="Message">面向用户显示的简短状态文本。</param>
/// <param name="ForceRefresh">是否要求 UI 立即强制刷新。</param>
public sealed record ScanProgress(
    ProgressStage Stage,
    int DiscoveredFileCount,
    int ProcessedFileCount,
    int TotalFileCount,
    string Message,
    bool ForceRefresh);
