using System.Collections.Concurrent;
using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Interfaces;

/// <summary>
/// 定义文件枚举器契约。
/// 实现必须使用 Directory.EnumerateFiles 和 EnumerationOptions，并跳过 ReparsePoint。
/// </summary>
public interface IFileEnumerator
{
    /// <summary>
    /// 根据扫描请求枚举候选文件。
    /// </summary>
    /// <param name="request">扫描请求。</param>
    /// <param name="warnings">扫描过程中的非致命警告集合。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>候选文件序列。</returns>
    IEnumerable<FileCandidate> Enumerate(
        ScanRequest request,
        ConcurrentBag<string> warnings,
        CancellationToken cancellationToken = default);
}
