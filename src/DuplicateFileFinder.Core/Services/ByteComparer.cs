using DuplicateFileFinder.Core.Interfaces;
using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Services;

/// <summary>
/// 使用流式读取执行最终逐字节比对。
/// 调用方必须保证只将候选文件与基准文件比较，避免 O(N²) 两两比较。
/// </summary>
public sealed class ByteComparer : IByteComparer
{
    private const int BufferSize = 8 * 1024;

    /// <summary>
    /// 判断候选文件是否与基准文件二进制内容完全一致。
    /// </summary>
    /// <param name="baseline">基准文件。</param>
    /// <param name="candidate">候选文件。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>内容完全一致时返回 true，否则返回 false。</returns>
    public bool IsSameAsBaseline(
        FileCandidate baseline,
        FileCandidate candidate,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (baseline.FileSizeBytes != candidate.FileSizeBytes)
        {
            return false;
        }

        using FileStream baselineStream = OpenReadOnlyStream(baseline.FilePath);
        using FileStream candidateStream = OpenReadOnlyStream(candidate.FilePath);

        byte[] baselineBuffer = new byte[BufferSize];
        byte[] candidateBuffer = new byte[BufferSize];

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int baselineRead = baselineStream.Read(baselineBuffer, 0, baselineBuffer.Length);
            int candidateRead = candidateStream.Read(candidateBuffer, 0, candidateBuffer.Length);

            if (baselineRead != candidateRead)
            {
                return false;
            }

            if (baselineRead == 0)
            {
                return true;
            }

            for (int index = 0; index < baselineRead; index++)
            {
                if (baselineBuffer[index] != candidateBuffer[index])
                {
                    return false;
                }
            }
        }
    }

    /// <summary>
    /// 以只读共享方式打开文件，避免阻塞其他读取者。
    /// </summary>
    /// <param name="filePath">待打开的文件路径。</param>
    /// <returns>文件读取流。</returns>
    private static FileStream OpenReadOnlyStream(string filePath)
    {
        return new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.SequentialScan);
    }
}
