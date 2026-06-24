namespace DuplicateFileFinder.Core.Models;

/// <summary>
/// 表示一组内容完全一致的重复文件。
/// 结果排序将按可释放空间从大到小执行。
/// </summary>
/// <param name="GroupId">分组标识，CSV 恢复时使用。</param>
/// <param name="FileSizeBytes">组内单个文件大小，单位为字节。</param>
/// <param name="Sha256">组内文件的 SHA-256 值。</param>
/// <param name="Entries">组内文件条目集合。</param>
/// <param name="ReleasableBytes">理论可释放空间，等于保留一个文件后的冗余空间。</param>
public sealed record DuplicateFileGroup(
    string GroupId,
    long FileSizeBytes,
    string Sha256,
    IReadOnlyList<DuplicateFileEntry> Entries,
    long ReleasableBytes);
