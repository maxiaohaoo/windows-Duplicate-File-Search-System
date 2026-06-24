namespace DuplicateFileFinder.Core.Enums;

/// <summary>
/// 表示结果文件在当前磁盘上的可用状态。
/// CSV 导入后会使用该状态区分正常文件和已移动或不存在的文件。
/// </summary>
public enum FileAvailabilityStatus
{
    /// <summary>
    /// 文件存在且可用于显示或后续操作。
    /// </summary>
    Normal,

    /// <summary>
    /// 文件不存在、已移动，或当前路径无法访问。
    /// </summary>
    MissingOrMoved
}
