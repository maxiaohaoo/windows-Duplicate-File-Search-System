using DuplicateFileFinder.Core.Enums;

namespace DuplicateFileFinder.Core.Models;

/// <summary>
/// 表示重复文件组中的单个文件条目。
/// 该模型用于结果显示、CSV 恢复和删除前校验。
/// </summary>
/// <param name="FilePath">文件完整路径。</param>
/// <param name="FileSizeBytes">文件大小，单位为字节。</param>
/// <param name="ModifiedUtc">文件最后修改时间，统一使用 UTC 时间。</param>
/// <param name="Sha256">文件 SHA-256 值。</param>
/// <param name="AvailabilityStatus">文件当前可用状态。</param>
public sealed record DuplicateFileEntry(
    string FilePath,
    long FileSizeBytes,
    DateTime ModifiedUtc,
    string Sha256,
    FileAvailabilityStatus AvailabilityStatus);
