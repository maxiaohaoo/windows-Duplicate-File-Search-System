using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Interfaces;

/// <summary>
/// 定义文件哈希计算契约。
/// 后续实现必须使用 8KB 缓冲区流式读取，禁止 File.ReadAllBytes。
/// </summary>
public interface IHashCalculator
{
    /// <summary>
    /// 为候选文件计算 SHA-256。
    /// </summary>
    /// <param name="candidate">待计算哈希的文件候选项。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>包含 SHA-256 的候选文件信息。</returns>
    FileCandidate CalculateSha256(FileCandidate candidate, CancellationToken cancellationToken = default);
}
