using DuplicateFileFinder.Core.Interfaces;

namespace DuplicateFileFinder.Core.Services;

/// <summary>
/// 按目录边界判断文件或目录是否命中黑名单。
/// 该实现使用大小写不敏感比较，避免将 C:\WindowsBackup 误判为 C:\Windows。
/// </summary>
public sealed class BlackListMatcher : IBlackListMatcher
{
    /// <summary>
    /// 判断指定路径是否位于任意黑名单目录内部。
    /// </summary>
    /// <param name="path">待判断的文件或目录路径。</param>
    /// <param name="blackListPaths">当前运行有效的黑名单目录集合。</param>
    /// <returns>命中黑名单时返回 true，否则返回 false。</returns>
    public bool IsBlackListed(string path, IReadOnlyList<string> blackListPaths)
    {
        if (string.IsNullOrWhiteSpace(path) || blackListPaths.Count == 0)
        {
            return false;
        }

        string normalizedPath = NormalizePath(path);
        foreach (string blackListPath in blackListPaths)
        {
            if (string.IsNullOrWhiteSpace(blackListPath))
            {
                continue;
            }

            string normalizedBlackListPath = NormalizePath(blackListPath);
            if (IsSamePathOrChild(normalizedPath, normalizedBlackListPath))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 将路径转换为稳定的完整路径，并移除非根目录末尾的目录分隔符。
    /// </summary>
    /// <param name="path">待规范化的路径。</param>
    /// <returns>规范化后的路径。</returns>
    private static string NormalizePath(string path)
    {
        string trimmedPath = path.Trim();

        try
        {
            trimmedPath = Path.GetFullPath(trimmedPath);
        }
        catch (ArgumentException)
        {
        }
        catch (NotSupportedException)
        {
        }

        string root = Path.GetPathRoot(trimmedPath) ?? string.Empty;
        if (trimmedPath.Length == root.Length)
        {
            return trimmedPath;
        }

        return trimmedPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    /// <summary>
    /// 判断当前路径是否等于黑名单目录，或是否位于黑名单目录下一级及更深层级。
    /// </summary>
    /// <param name="path">已经规范化的待判断路径。</param>
    /// <param name="blackListPath">已经规范化的黑名单目录路径。</param>
    /// <returns>路径相同或存在明确目录边界时返回 true。</returns>
    private static bool IsSamePathOrChild(string path, string blackListPath)
    {
        if (path.Equals(blackListPath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string blackListWithSeparator = blackListPath.EndsWith(Path.DirectorySeparatorChar)
            ? blackListPath
            : blackListPath + Path.DirectorySeparatorChar;

        return path.StartsWith(blackListWithSeparator, StringComparison.OrdinalIgnoreCase);
    }
}
