using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Interfaces;

/// <summary>
/// 定义重复文件扫描器契约。
/// 阶段3在保留取消能力的基础上，增加进度回调入口。
/// </summary>
public interface IDuplicateScanner
{
    /// <summary>
    /// 执行重复文件扫描。
    /// </summary>
    /// <param name="request">扫描请求。</param>
    /// <param name="cancellationToken">取消令牌；取消后返回当前已发现结果。</param>
    /// <returns>扫描结果。</returns>
    ScanResult Scan(ScanRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 执行重复文件扫描，并按阶段3规则上报已节流的扫描进度。
    /// </summary>
    /// <param name="request">扫描请求。</param>
    /// <param name="progress">进度回调；为空时不产生进度通知。</param>
    /// <param name="cancellationToken">取消令牌；取消后返回当前已发现结果。</param>
    /// <returns>扫描结果。</returns>
    ScanResult Scan(
        ScanRequest request,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken = default);
}
