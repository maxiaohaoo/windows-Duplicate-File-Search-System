using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Interfaces;

/// <summary>
/// 定义逐字节终验契约。
/// 后续实现只能将候选文件与基准文件比较，禁止 O(N²) 两两比较。
/// </summary>
public interface IByteComparer
{
    /// <summary>
    /// 判断候选文件是否与基准文件内容完全一致。
    /// </summary>
    /// <param name="baseline">基准文件。</param>
    /// <param name="candidate">候选文件。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>若内容完全一致则返回 true，否则返回 false。</returns>
    bool IsSameAsBaseline(
        FileCandidate baseline,
        FileCandidate candidate,
        CancellationToken cancellationToken = default);
}
