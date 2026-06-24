using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Interfaces;

/// <summary>
/// 定义结果持久化契约。
/// 阶段5将基于该接口实现 UTF-8 BOM CSV 导入导出。
/// </summary>
public interface IResultStore
{
    /// <summary>
    /// 导出重复文件结果。
    /// </summary>
    /// <param name="groups">待导出的重复文件组。</param>
    /// <param name="outputPath">导出目标路径。</param>
    void Export(IReadOnlyList<DuplicateFileGroup> groups, string outputPath);

    /// <summary>
    /// 从外部文件导入重复文件结果。
    /// </summary>
    /// <param name="inputPath">导入源路径。</param>
    /// <returns>恢复后的重复文件组。</returns>
    IReadOnlyList<DuplicateFileGroup> Import(string inputPath);
}
