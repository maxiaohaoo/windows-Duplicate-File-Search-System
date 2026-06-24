namespace DuplicateFileFinder.Core.Defaults;

/// <summary>
/// 提供需求书中规定的默认黑名单目录。
/// 阶段1只提供只读集合，用户编辑和运行期恢复默认将在阶段4界面中实现。
/// </summary>
public static class DefaultBlackListPaths
{
    /// <summary>
    /// 获取 Windows 常见系统目录黑名单。
    /// </summary>
    /// <returns>默认黑名单目录集合。</returns>
    public static IReadOnlyList<string> Values { get; } =
    [
        @"C:\Windows",
        @"C:\Program Files",
        @"C:\Program Files (x86)",
        @"C:\ProgramData",
        @"C:\System Volume Information",
        @"C:\$Recycle.Bin",
    ];
}
