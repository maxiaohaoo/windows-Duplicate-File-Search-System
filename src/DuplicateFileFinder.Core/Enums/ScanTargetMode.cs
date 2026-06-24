namespace DuplicateFileFinder.Core.Enums;

/// <summary>
/// 表示用户选择的扫描范围模式。
/// 阶段0仅定义模式名称，具体盘符或文件夹解析将在后续阶段实现。
/// </summary>
public enum ScanTargetMode
{
    /// <summary>
    /// 扫描一个或多个逻辑盘符。
    /// </summary>
    Drive,

    /// <summary>
    /// 扫描用户指定的一个或多个文件夹。
    /// </summary>
    Folder
}
