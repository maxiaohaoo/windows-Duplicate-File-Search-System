using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Interfaces;

/// <summary>
/// 定义回收站删除服务契约。
/// 后续实现只能调用回收站删除，不得进行物理删除。
/// </summary>
public interface IRecycleBinDeletionService
{
    /// <summary>
    /// 将用户选择的文件移动到回收站。
    /// </summary>
    /// <param name="entries">用户选择删除的重复文件条目。</param>
    /// <returns>删除过程中的提示或警告。</returns>
    IReadOnlyList<string> MoveToRecycleBin(IReadOnlyList<DuplicateFileEntry> entries);
}
