using DuplicateFileFinder.Core.Enums;
using DuplicateFileFinder.Core.Interfaces;
using DuplicateFileFinder.Core.Models;
using Microsoft.VisualBasic.FileIO;

namespace DuplicateFileFinder.Core.Services;

/// <summary>
/// 使用 Windows 回收站删除重复文件。
/// 该服务严禁物理删除文件，只允许通过 RecycleOption.SendToRecycleBin 移动到回收站。
/// </summary>
public sealed class RecycleBinDeletionService : IRecycleBinDeletionService
{
    /// <summary>
    /// 将用户选择的文件移动到回收站，并跳过不存在或不可访问的文件。
    /// </summary>
    /// <param name="entries">待移动到回收站的文件条目。</param>
    /// <returns>删除过程中的提示或警告。</returns>
    public IReadOnlyList<string> MoveToRecycleBin(IReadOnlyList<DuplicateFileEntry> entries)
    {
        List<string> warnings = [];

        foreach (DuplicateFileEntry entry in entries)
        {
            if (entry.AvailabilityStatus != FileAvailabilityStatus.Normal || !File.Exists(entry.FilePath))
            {
                warnings.Add($"已跳过不存在文件：{entry.FilePath}");
                continue;
            }

            try
            {
                FileSystem.DeleteFile(
                    entry.FilePath,
                    UIOption.OnlyErrorDialogs,
                    RecycleOption.SendToRecycleBin);
            }
            catch (Exception ex) when (IsDeletionException(ex))
            {
                warnings.Add($"移动到回收站失败：{entry.FilePath}；{ex.Message}");
            }
        }

        return warnings;
    }

    /// <summary>
    /// 判断异常是否属于删除阶段可记录并继续处理的错误。
    /// </summary>
    /// <param name="exception">待判断异常。</param>
    /// <returns>属于可恢复删除错误时返回 true。</returns>
    private static bool IsDeletionException(Exception exception)
    {
        return exception is UnauthorizedAccessException
            or PathTooLongException
            or IOException
            or DirectoryNotFoundException
            or System.Security.SecurityException;
    }
}
