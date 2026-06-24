namespace DuplicateFileFinder.Core.Enums;

/// <summary>
/// 表示扫描处理时使用的并发模式。
/// 阶段2将基于该枚举实现单线程和多线程处理分支。
/// </summary>
public enum ScanConcurrencyMode
{
    /// <summary>
    /// 使用单线程顺序处理。
    /// </summary>
    SingleThread,

    /// <summary>
    /// 使用固定并发度的多线程处理。
    /// 并发度必须固定为 Environment.ProcessorCount。
    /// </summary>
    MultiThread
}
