using DuplicateFileFinder.Core.Interfaces;

namespace DuplicateFileFinder.Core.Services;

/// <summary>
/// 根据扩展名集合判断文件是否应参与扫描。
/// 支持用户传入逗号分隔文本，也支持已经拆分好的扩展名列表。
/// </summary>
public sealed class ExtensionFilter : IExtensionFilter
{
    /// <summary>
    /// 判断指定文件路径是否满足扩展名过滤条件。
    /// </summary>
    /// <param name="filePath">待判断的文件路径。</param>
    /// <param name="extensions">扩展名集合；为空表示不过滤。</param>
    /// <returns>扩展名允许时返回 true，否则返回 false。</returns>
    public bool IsAllowed(string filePath, IReadOnlyList<string> extensions)
    {
        HashSet<string> normalizedExtensions = NormalizeExtensions(extensions);
        if (normalizedExtensions.Count == 0)
        {
            return true;
        }

        string fileExtension = Path.GetExtension(filePath);
        return normalizedExtensions.Contains(fileExtension);
    }

    /// <summary>
    /// 将逗号分隔输入统一转换成带点号、大小写不敏感的扩展名集合。
    /// </summary>
    /// <param name="extensions">原始扩展名输入集合。</param>
    /// <returns>规范化后的扩展名集合。</returns>
    private static HashSet<string> NormalizeExtensions(IReadOnlyList<string> extensions)
    {
        HashSet<string> normalizedExtensions = new(StringComparer.OrdinalIgnoreCase);

        foreach (string extensionText in extensions)
        {
            if (string.IsNullOrWhiteSpace(extensionText))
            {
                continue;
            }

            string[] parts = extensionText.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                string normalized = part.Trim();
                if (normalized.Length == 0)
                {
                    continue;
                }

                if (!normalized.StartsWith('.'))
                {
                    normalized = "." + normalized;
                }

                normalizedExtensions.Add(normalized);
            }
        }

        return normalizedExtensions;
    }
}
