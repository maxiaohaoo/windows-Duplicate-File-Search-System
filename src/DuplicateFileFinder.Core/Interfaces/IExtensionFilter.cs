namespace DuplicateFileFinder.Core.Interfaces;

/// <summary>
/// 定义扩展名过滤契约。
/// 后续实现必须支持逗号分隔输入和大小写不敏感匹配。
/// </summary>
public interface IExtensionFilter
{
    /// <summary>
    /// 判断指定文件路径是否满足扩展名过滤条件。
    /// </summary>
    /// <param name="filePath">待判断的文件路径。</param>
    /// <param name="extensions">扩展名集合；为空表示不过滤。</param>
    /// <returns>若文件应参与扫描则返回 true，否则返回 false。</returns>
    bool IsAllowed(string filePath, IReadOnlyList<string> extensions);
}
