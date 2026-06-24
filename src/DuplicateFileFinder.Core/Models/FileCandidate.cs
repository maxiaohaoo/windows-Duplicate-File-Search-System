namespace DuplicateFileFinder.Core.Models;

/// <summary>
/// 表示一个等待参与重复判定的文件候选项。
/// 该模型只保存元数据，不允许保存文件二进制内容。
/// </summary>
/// <param name="FilePath">文件完整路径。</param>
/// <param name="FileSizeBytes">文件大小，单位为字节。</param>
/// <param name="ModifiedUtc">文件最后修改时间，统一使用 UTC 时间。</param>
/// <param name="Sha256">文件 SHA-256 值；尚未计算时可以为空。</param>
public sealed record FileCandidate(
    string FilePath,
    long FileSizeBytes,
    DateTime ModifiedUtc,
    string? Sha256);
