namespace DuplicateFileFinder.Core.Models;

/// <summary>
/// 表示 CSV 导入导出的单行结构。
/// 阶段0只定义字段，不实现 CSV 读写、转义或编码逻辑。
/// </summary>
/// <param name="GroupId">CSV 分组标识，格式为 {SHA256}_{FileSize}。</param>
/// <param name="FilePath">文件完整路径。</param>
/// <param name="FileSizeBytes">文件大小，单位为字节。</param>
/// <param name="ModifiedDate">文件修改时间文本。</param>
/// <param name="Sha256">文件 SHA-256 值。</param>
public sealed record CsvDuplicateRecord(
    string GroupId,
    string FilePath,
    long FileSizeBytes,
    string ModifiedDate,
    string Sha256);
