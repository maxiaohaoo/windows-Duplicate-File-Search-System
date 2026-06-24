using DuplicateFileFinder.Core.Enums;

namespace DuplicateFileFinder.Core.Models;

/// <summary>
/// 表示一次重复文件扫描请求。
/// 阶段0只定义请求边界，不实现参数解析和扫描行为。
/// </summary>
/// <param name="TargetMode">扫描目标模式。</param>
/// <param name="TargetPaths">待扫描的盘符或文件夹路径。</param>
/// <param name="BlackListPaths">本次运行生效的黑名单路径。</param>
/// <param name="ExtensionFilters">扩展名过滤条件；为空表示扫描全部文件。</param>
/// <param name="ConcurrencyMode">扫描并发模式。</param>
public sealed record ScanRequest(
    ScanTargetMode TargetMode,
    IReadOnlyList<string> TargetPaths,
    IReadOnlyList<string> BlackListPaths,
    IReadOnlyList<string> ExtensionFilters,
    ScanConcurrencyMode ConcurrencyMode);
