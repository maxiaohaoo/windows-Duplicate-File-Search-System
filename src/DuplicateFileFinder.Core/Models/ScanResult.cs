namespace DuplicateFileFinder.Core.Models;

/// <summary>
/// 表示一次扫描完成后的完整结果。
/// 该模型包含重复文件组、统计摘要和非致命错误日志。
/// </summary>
/// <param name="Groups">按可释放空间降序排列的重复文件组。</param>
/// <param name="Summary">扫描摘要。</param>
/// <param name="Warnings">扫描期间捕获但不导致程序崩溃的警告。</param>
public sealed record ScanResult(
    IReadOnlyList<DuplicateFileGroup> Groups,
    ScanSummary Summary,
    IReadOnlyList<string> Warnings);
