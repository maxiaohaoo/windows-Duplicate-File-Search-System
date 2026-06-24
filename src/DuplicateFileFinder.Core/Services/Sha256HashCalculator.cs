using System.Security.Cryptography;
using DuplicateFileFinder.Core.Interfaces;
using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Services;

/// <summary>
/// 使用 8KB 缓冲区流式计算 SHA-256。
/// 该实现不读取完整文件到内存，满足大文件处理要求。
/// </summary>
public sealed class Sha256HashCalculator : IHashCalculator
{
    private const int BufferSize = 8 * 1024;

    /// <summary>
    /// 为候选文件计算 SHA-256，并返回带哈希值的新候选对象。
    /// </summary>
    /// <param name="candidate">待计算哈希的文件候选项。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>包含 SHA-256 值的候选文件信息。</returns>
    public FileCandidate CalculateSha256(
        FileCandidate candidate,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using FileStream stream = new(
            candidate.FilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.SequentialScan);

        using SHA256 sha256 = SHA256.Create();
        byte[] buffer = new byte[BufferSize];
        int bytesRead;

        while ((bytesRead = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sha256.TransformBlock(buffer, 0, bytesRead, null, 0);
        }

        cancellationToken.ThrowIfCancellationRequested();
        sha256.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        string hashText = Convert.ToHexString(sha256.Hash ?? []).ToLowerInvariant();

        return candidate with { Sha256 = hashText };
    }
}
