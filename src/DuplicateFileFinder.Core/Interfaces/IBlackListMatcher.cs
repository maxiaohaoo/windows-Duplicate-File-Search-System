namespace DuplicateFileFinder.Core.Interfaces;

/// <summary>
/// 定义黑名单路径匹配契约。
/// 后续实现必须大小写不敏感，并保证目录边界匹配。
/// </summary>
public interface IBlackListMatcher
{
    /// <summary>
    /// 判断指定路径是否位于黑名单范围内。
    /// </summary>
    /// <param name="path">待判断的文件或目录路径。</param>
    /// <param name="blackListPaths">当前运行有效的黑名单路径集合。</param>
    /// <returns>若路径命中黑名单则返回 true，否则返回 false。</returns>
    bool IsBlackListed(string path, IReadOnlyList<string> blackListPaths);
}
