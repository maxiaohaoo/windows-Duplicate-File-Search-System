using System.Collections.Concurrent;
using DuplicateFileFinder.Core.Interfaces;
using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Services;

/// <summary>
/// 使用 Directory.EnumerateFiles 和 EnumerationOptions 枚举候选文件。
/// 阶段2增加取消检查、可恢复异常捕获和 ReparsePoint 跳过。
/// </summary>
public sealed class FileEnumerator : IFileEnumerator
{
    private readonly IBlackListMatcher blackListMatcher;
    private readonly IExtensionFilter extensionFilter;

    /// <summary>
    /// 初始化文件枚举器。
    /// </summary>
    /// <param name="blackListMatcher">黑名单匹配器。</param>
    /// <param name="extensionFilter">扩展名过滤器。</param>
    public FileEnumerator(IBlackListMatcher blackListMatcher, IExtensionFilter extensionFilter)
    {
        this.blackListMatcher = blackListMatcher;
        this.extensionFilter = extensionFilter;
    }

    /// <summary>
    /// 根据扫描请求枚举所有候选文件，并返回文件路径、大小和修改时间。
    /// 该方法在每个循环边界检查取消令牌，尽量保留取消前已经枚举出的结果。
    /// </summary>
    /// <param name="request">扫描请求。</param>
    /// <param name="warnings">扫描过程中的非致命警告集合。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>满足阶段1过滤规则的候选文件序列。</returns>
    public IEnumerable<FileCandidate> Enumerate(
        ScanRequest request,
        ConcurrentBag<string> warnings,
        CancellationToken cancellationToken = default)
    {
        EnumerationOptions options = new()
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            ReturnSpecialDirectories = false,
            AttributesToSkip = FileAttributes.ReparsePoint,
        };

        foreach (string targetPath in request.TargetPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(targetPath))
            {
                continue;
            }

            string rootPath = NormalizeTargetPath(targetPath);
            if (!Directory.Exists(rootPath))
            {
                continue;
            }

            if (blackListMatcher.IsBlackListed(rootPath, request.BlackListPaths))
            {
                continue;
            }

            IEnumerable<string> filePaths = Directory.EnumerateFiles(rootPath, "*", options);
            using IEnumerator<string> enumerator = filePaths.GetEnumerator();

            while (TryMoveNext(enumerator, rootPath, warnings, cancellationToken, out string? filePath))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (filePath is null)
                {
                    continue;
                }

                if (blackListMatcher.IsBlackListed(filePath, request.BlackListPaths))
                {
                    continue;
                }

                if (!extensionFilter.IsAllowed(filePath, request.ExtensionFilters))
                {
                    continue;
                }

                FileCandidate? candidate = BuildCandidate(filePath, warnings);
                if (candidate is null)
                {
                    continue;
                }

                yield return candidate;
            }
        }
    }

    /// <summary>
    /// 安全推进目录枚举器，捕获枚举过程中可能出现的文件系统异常。
    /// </summary>
    /// <param name="enumerator">当前目录枚举器。</param>
    /// <param name="rootPath">当前扫描根目录，用于警告提示。</param>
    /// <param name="warnings">警告输出集合。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <param name="filePath">成功取得的文件路径。</param>
    /// <returns>成功取得下一个文件时返回 true，否则返回 false。</returns>
    private static bool TryMoveNext(
        IEnumerator<string> enumerator,
        string rootPath,
        ConcurrentBag<string> warnings,
        CancellationToken cancellationToken,
        out string? filePath)
    {
        filePath = null;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!enumerator.MoveNext())
            {
                return false;
            }

            filePath = enumerator.Current;
            return true;
        }
        catch (Exception ex) when (IsFileAccessException(ex))
        {
            warnings.Add($"枚举文件失败：{rootPath}；{ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 为单个文件构建候选项，并跳过失效文件或 ReparsePoint 文件。
    /// </summary>
    /// <param name="filePath">文件路径。</param>
    /// <param name="warnings">警告输出集合。</param>
    /// <returns>可参与扫描时返回候选项，否则返回 null。</returns>
    private static FileCandidate? BuildCandidate(string filePath, ConcurrentBag<string> warnings)
    {
        try
        {
            FileInfo fileInfo = new(filePath);
            if (!fileInfo.Exists || fileInfo.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                return null;
            }

            return new FileCandidate(
                fileInfo.FullName,
                fileInfo.Length,
                fileInfo.LastWriteTimeUtc,
                Sha256: null);
        }
        catch (Exception ex) when (IsFileAccessException(ex))
        {
            warnings.Add($"读取文件信息失败：{filePath}；{ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 将用户输入的盘符或目录转换为 Directory 可识别的根路径。
    /// </summary>
    /// <param name="targetPath">用户输入的扫描目标。</param>
    /// <returns>规范化后的扫描根路径。</returns>
    private static string NormalizeTargetPath(string targetPath)
    {
        string trimmedPath = targetPath.Trim();
        if (trimmedPath.Length == 2 && trimmedPath[1] == ':')
        {
            return trimmedPath + Path.DirectorySeparatorChar;
        }

        return trimmedPath;
    }

    /// <summary>
    /// 判断异常是否属于扫描时可记录并跳过的文件系统访问错误。
    /// </summary>
    /// <param name="exception">待判断异常。</param>
    /// <returns>属于可恢复访问错误时返回 true。</returns>
    private static bool IsFileAccessException(Exception exception)
    {
        return exception is UnauthorizedAccessException
            or PathTooLongException
            or IOException
            or DirectoryNotFoundException
            or System.Security.SecurityException;
    }
}
