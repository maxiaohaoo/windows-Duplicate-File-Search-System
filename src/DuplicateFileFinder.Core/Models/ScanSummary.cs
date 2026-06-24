namespace DuplicateFileFinder.Core.Models;

/// <summary>
/// 表示扫描结果摘要。
/// 该模型用于状态栏显示和阶段交付中的结果统计。
/// </summary>
/// <param name="TotalFileCount">参与扫描统计的文件总数。</param>
/// <param name="DuplicateGroupCount">有效重复文件组数量。</param>
/// <param name="DuplicateFileCount">重复文件总数。</param>
/// <param name="ReleasableBytes">理论可释放空间，单位为字节。</param>
/// <param name="IsLongPathEnabled">系统长路径策略是否启用。</param>
public sealed record ScanSummary(
    int TotalFileCount,
    int DuplicateGroupCount,
    int DuplicateFileCount,
    long ReleasableBytes,
    bool IsLongPathEnabled);
