namespace DuplicateFileFinder.Core.Enums;

/// <summary>
/// 表示扫描过程的进度阶段。
/// 阶段3将基于该枚举实现两阶段进度与 UI 刷新节流。
/// </summary>
public enum ProgressStage
{
    /// <summary>
    /// 正在枚举文件，进度条应以 Marquee 方式展示。
    /// </summary>
    EnumeratingFiles,

    /// <summary>
    /// 正在执行哈希、分组和最终比对。
    /// </summary>
    ProcessingFiles,

    /// <summary>
    /// 扫描已经完成。
    /// </summary>
    Completed,

    /// <summary>
    /// 扫描已经被用户取消。
    /// </summary>
    Canceled,

    /// <summary>
    /// 扫描发生异常结束。
    /// </summary>
    Failed
}
