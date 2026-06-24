using System.Diagnostics;
using DuplicateFileFinder.Core.Enums;
using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Services;

/// <summary>
/// 负责按照阶段3规则向 UI 或控制台发送扫描进度。
/// 该类集中处理 100ms、100 个文件和最终强制刷新，避免 UI 层重复实现节流判断。
/// </summary>
internal sealed class ScanProgressReporter
{
    private const int MinimumRefreshIntervalMilliseconds = 100;
    private const int MinimumRefreshFileCount = 100;

    private readonly IProgress<ScanProgress>? progress;
    private readonly Stopwatch stopwatch = Stopwatch.StartNew();
    private readonly object syncRoot = new();
    private TimeSpan lastRefreshElapsed = TimeSpan.Zero;
    private int lastRefreshDiscoveredFileCount;
    private int lastRefreshProcessedFileCount;
    private bool hasReported;

    /// <summary>
    /// 初始化扫描进度报告器。
    /// </summary>
    /// <param name="progress">外部传入的进度接收器；为空时所有调用都会被忽略。</param>
    public ScanProgressReporter(IProgress<ScanProgress>? progress)
    {
        this.progress = progress;
    }

    /// <summary>
    /// 上报文件枚举阶段的进度。
    /// </summary>
    /// <param name="discoveredFileCount">已经发现并纳入扫描的候选文件数。</param>
    public void ReportEnumerating(int discoveredFileCount)
    {
        ScanProgress scanProgress = new(
            ProgressStage.EnumeratingFiles,
            discoveredFileCount,
            ProcessedFileCount: 0,
            TotalFileCount: 0,
            $"正在枚举文件... 已发现 {discoveredFileCount} 个",
            ForceRefresh: false);

        ReportIfAllowed(scanProgress);
    }

    /// <summary>
    /// 上报哈希与比对阶段的处理进度。
    /// </summary>
    /// <param name="processedFileCount">已经完成处理的候选文件数。</param>
    /// <param name="totalFileCount">需要处理的候选文件总数。</param>
    public void ReportProcessing(int processedFileCount, int totalFileCount)
    {
        ScanProgress scanProgress = new(
            ProgressStage.ProcessingFiles,
            DiscoveredFileCount: totalFileCount,
            processedFileCount,
            totalFileCount,
            $"已处理 {processedFileCount} / {totalFileCount}",
            ForceRefresh: false);

        ReportIfAllowed(scanProgress);
    }

    /// <summary>
    /// 扫描正常完成时强制上报最终进度。
    /// </summary>
    /// <param name="discoveredFileCount">枚举阶段最终发现的候选文件数。</param>
    /// <param name="processedFileCount">处理阶段最终处理的候选文件数。</param>
    /// <param name="totalFileCount">处理阶段候选文件总数。</param>
    public void ReportCompleted(
        int discoveredFileCount,
        int processedFileCount,
        int totalFileCount)
    {
        ReportForced(
            ProgressStage.Completed,
            discoveredFileCount,
            processedFileCount,
            totalFileCount,
            "扫描完成");
    }

    /// <summary>
    /// 扫描被取消时强制上报最终进度。
    /// </summary>
    /// <param name="discoveredFileCount">取消前已经发现的候选文件数。</param>
    /// <param name="processedFileCount">取消前已经处理的候选文件数。</param>
    /// <param name="totalFileCount">处理阶段候选文件总数。</param>
    public void ReportCanceled(
        int discoveredFileCount,
        int processedFileCount,
        int totalFileCount)
    {
        ReportForced(
            ProgressStage.Canceled,
            discoveredFileCount,
            processedFileCount,
            totalFileCount,
            "扫描已取消");
    }

    /// <summary>
    /// 扫描异常结束时强制上报最终进度。
    /// </summary>
    /// <param name="discoveredFileCount">异常前已经发现的候选文件数。</param>
    /// <param name="processedFileCount">异常前已经处理的候选文件数。</param>
    /// <param name="totalFileCount">处理阶段候选文件总数。</param>
    /// <param name="message">异常状态文本。</param>
    public void ReportFailed(
        int discoveredFileCount,
        int processedFileCount,
        int totalFileCount,
        string message)
    {
        ReportForced(
            ProgressStage.Failed,
            discoveredFileCount,
            processedFileCount,
            totalFileCount,
            message);
    }

    /// <summary>
    /// 构建强制刷新进度对象，并绕过普通节流规则立即发送。
    /// </summary>
    /// <param name="stage">最终阶段。</param>
    /// <param name="discoveredFileCount">已经发现的文件数。</param>
    /// <param name="processedFileCount">已经处理的文件数。</param>
    /// <param name="totalFileCount">总文件数。</param>
    /// <param name="message">面向用户的状态文本。</param>
    private void ReportForced(
        ProgressStage stage,
        int discoveredFileCount,
        int processedFileCount,
        int totalFileCount,
        string message)
    {
        ScanProgress scanProgress = new(
            stage,
            discoveredFileCount,
            processedFileCount,
            totalFileCount,
            message,
            ForceRefresh: true);

        Report(scanProgress);
    }

    /// <summary>
    /// 根据阶段3节流规则判断普通进度是否允许发送。
    /// </summary>
    /// <param name="scanProgress">本次待发送的进度对象。</param>
    private void ReportIfAllowed(ScanProgress scanProgress)
    {
        IProgress<ScanProgress>? targetProgress;

        lock (syncRoot)
        {
            if (progress is null)
            {
                return;
            }

            TimeSpan elapsed = stopwatch.Elapsed;
            bool isTimeAllowed = elapsed - lastRefreshElapsed
                >= TimeSpan.FromMilliseconds(MinimumRefreshIntervalMilliseconds);
            bool isDiscoveredCountAllowed =
                scanProgress.DiscoveredFileCount - lastRefreshDiscoveredFileCount
                >= MinimumRefreshFileCount;
            bool isProcessedCountAllowed =
                scanProgress.ProcessedFileCount - lastRefreshProcessedFileCount
                >= MinimumRefreshFileCount;

            if (!hasReported || isTimeAllowed || isDiscoveredCountAllowed || isProcessedCountAllowed)
            {
                UpdateLastRefresh(scanProgress, elapsed);
                targetProgress = progress;
            }
            else
            {
                return;
            }
        }

        targetProgress.Report(scanProgress);
    }

    /// <summary>
    /// 立即发送进度，并更新节流基准点。
    /// </summary>
    /// <param name="scanProgress">待发送的进度对象。</param>
    private void Report(ScanProgress scanProgress)
    {
        IProgress<ScanProgress>? targetProgress;

        lock (syncRoot)
        {
            if (progress is null)
            {
                return;
            }

            UpdateLastRefresh(scanProgress, stopwatch.Elapsed);
            targetProgress = progress;
        }

        targetProgress.Report(scanProgress);
    }

    /// <summary>
    /// 记录最近一次真正发送到外部的进度数据。
    /// </summary>
    /// <param name="scanProgress">已经发送的进度对象。</param>
    /// <param name="elapsed">发送时的扫描耗时。</param>
    private void UpdateLastRefresh(ScanProgress scanProgress, TimeSpan elapsed)
    {
        hasReported = true;
        lastRefreshElapsed = elapsed;
        lastRefreshDiscoveredFileCount = scanProgress.DiscoveredFileCount;
        lastRefreshProcessedFileCount = scanProgress.ProcessedFileCount;
    }
}
