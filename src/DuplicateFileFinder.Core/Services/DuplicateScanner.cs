using System.Collections.Concurrent;
using DuplicateFileFinder.Core.Enums;
using DuplicateFileFinder.Core.Interfaces;
using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.Core.Services;

/// <summary>
/// 重复文件扫描器。
/// 阶段3在阶段2扫描能力上增加进度回调和 UI 刷新节流。
/// </summary>
public sealed class DuplicateScanner : IDuplicateScanner
{
    private const string ZeroByteGroupId = "ZERO_BYTE_0";
    private const string CanceledWarning = "扫描已取消";
    private readonly IFileEnumerator fileEnumerator;
    private readonly IHashCalculator hashCalculator;
    private readonly IByteComparer byteComparer;

    /// <summary>
    /// 初始化重复文件扫描器。
    /// </summary>
    /// <param name="fileEnumerator">候选文件枚举器。</param>
    /// <param name="hashCalculator">SHA-256 哈希计算器。</param>
    /// <param name="byteComparer">逐字节终验比较器。</param>
    public DuplicateScanner(
        IFileEnumerator fileEnumerator,
        IHashCalculator hashCalculator,
        IByteComparer byteComparer)
    {
        this.fileEnumerator = fileEnumerator;
        this.hashCalculator = hashCalculator;
        this.byteComparer = byteComparer;
    }

    /// <summary>
    /// 执行扫描，并输出按可释放空间降序排列的重复文件组。
    /// 取消发生后停止后续处理，并返回已经发现的结果与取消警告。
    /// </summary>
    /// <param name="request">扫描请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>包含重复组、摘要和警告信息的扫描结果。</returns>
    public ScanResult Scan(ScanRequest request, CancellationToken cancellationToken = default)
    {
        return Scan(request, progress: null, cancellationToken);
    }

    /// <summary>
    /// 执行扫描，并输出按可释放空间降序排列的重复文件组。
    /// 该重载会通过 IProgress 上报两阶段进度，普通进度已按阶段3规则节流。
    /// </summary>
    /// <param name="request">扫描请求。</param>
    /// <param name="progress">扫描进度回调；为空时不产生进度通知。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>包含重复组、摘要和警告信息的扫描结果。</returns>
    public ScanResult Scan(
        ScanRequest request,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken = default)
    {
        ConcurrentBag<string> warnings = [];
        ConcurrentBag<DuplicateFileGroup> groups = [];
        ScanProgressReporter progressReporter = new(progress);
        int processedFileCount = 0;
        List<FileCandidate> candidates = [];

        void AddProcessedFiles(int fileCount)
        {
            if (fileCount <= 0)
            {
                return;
            }

            int currentProcessedFileCount = Interlocked.Add(ref processedFileCount, fileCount);
            progressReporter.ReportProcessing(currentProcessedFileCount, candidates.Count);
        }

        void AddProcessedFile()
        {
            AddProcessedFiles(fileCount: 1);
        }

        try
        {
            candidates = EnumerateCandidates(
                request,
                warnings,
                progressReporter,
                cancellationToken);
            progressReporter.ReportProcessing(processedFileCount, candidates.Count);

            foreach (IGrouping<long, FileCandidate> sizeGroup in candidates.GroupBy(
                candidate => candidate.FileSizeBytes))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                List<FileCandidate> sizeCandidates = sizeGroup.ToList();
                if (sizeCandidates.Count < 2)
                {
                    AddProcessedFiles(sizeCandidates.Count);
                    continue;
                }

                if (sizeGroup.Key == 0)
                {
                    groups.Add(BuildZeroByteGroup(sizeCandidates));
                    AddProcessedFiles(sizeCandidates.Count);
                    continue;
                }

                List<DuplicateFileGroup> hashedGroups = request.ConcurrencyMode == ScanConcurrencyMode.MultiThread
                    ? BuildHashedGroupsMultiThread(
                        sizeCandidates,
                        warnings,
                        AddProcessedFile,
                        cancellationToken)
                    : BuildHashedGroupsSingleThread(
                        sizeCandidates,
                        warnings,
                        AddProcessedFile,
                        cancellationToken);

                foreach (DuplicateFileGroup duplicateGroup in hashedGroups)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    groups.Add(duplicateGroup);
                }
            }
        }
        catch (OperationCanceledException)
        {
            warnings.Add(CanceledWarning);
        }
        catch (Exception ex) when (IsFileAccessException(ex))
        {
            warnings.Add($"扫描过程中发生文件访问错误：{ex.Message}");
        }
        catch (Exception ex)
        {
            progressReporter.ReportFailed(
                candidates.Count,
                processedFileCount,
                candidates.Count,
                $"扫描异常结束：{ex.Message}");
            throw;
        }

        if (cancellationToken.IsCancellationRequested)
        {
            warnings.Add(CanceledWarning);
        }

        ScanResult result = BuildScanResult(groups.ToList(), candidates.Count, warnings);
        if (cancellationToken.IsCancellationRequested)
        {
            progressReporter.ReportCanceled(candidates.Count, processedFileCount, candidates.Count);
        }
        else
        {
            progressReporter.ReportCompleted(candidates.Count, processedFileCount, candidates.Count);
        }

        return result;
    }

    /// <summary>
    /// 枚举候选文件，并保留取消前已经成功枚举的文件。
    /// </summary>
    /// <param name="request">扫描请求。</param>
    /// <param name="warnings">警告输出集合。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>候选文件列表。</returns>
    private List<FileCandidate> EnumerateCandidates(
        ScanRequest request,
        ConcurrentBag<string> warnings,
        ScanProgressReporter progressReporter,
        CancellationToken cancellationToken)
    {
        List<FileCandidate> candidates = [];
        progressReporter.ReportEnumerating(discoveredFileCount: 0);

        try
        {
            foreach (FileCandidate candidate in fileEnumerator.Enumerate(request, warnings, cancellationToken))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                candidates.Add(candidate);
                progressReporter.ReportEnumerating(candidates.Count);
            }
        }
        catch (OperationCanceledException)
        {
            warnings.Add(CanceledWarning);
        }
        catch (Exception ex) when (IsFileAccessException(ex))
        {
            warnings.Add($"枚举文件失败：{ex.Message}");
        }

        return candidates;
    }

    /// <summary>
    /// 使用单线程顺序处理非零字节文件分组。
    /// </summary>
    /// <param name="sizeCandidates">同大小候选文件列表。</param>
    /// <param name="warnings">警告输出集合。</param>
    /// <param name="fileProcessed">单个文件完成处理后的进度计数回调。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>有效重复文件组。</returns>
    private List<DuplicateFileGroup> BuildHashedGroupsSingleThread(
        IReadOnlyList<FileCandidate> sizeCandidates,
        ConcurrentBag<string> warnings,
        Action fileProcessed,
        CancellationToken cancellationToken)
    {
        Dictionary<string, List<FileCandidate>> hashGroups = new(StringComparer.OrdinalIgnoreCase);

        foreach (FileCandidate candidate in sizeCandidates)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                FileCandidate hashedCandidate = hashCalculator.CalculateSha256(candidate, cancellationToken);
                if (hashedCandidate.Sha256 is not null)
                {
                    if (!hashGroups.TryGetValue(hashedCandidate.Sha256, out List<FileCandidate>? hashGroup))
                    {
                        hashGroup = [];
                        hashGroups.Add(hashedCandidate.Sha256, hashGroup);
                    }

                    hashGroup.Add(hashedCandidate);
                }
            }
            catch (OperationCanceledException)
            {
                warnings.Add(CanceledWarning);
                break;
            }
            catch (Exception ex) when (IsFileAccessException(ex))
            {
                warnings.Add($"计算哈希失败：{candidate.FilePath}；{ex.Message}");
            }
            finally
            {
                fileProcessed();
            }
        }

        return BuildVerifiedGroups(
            hashGroups,
            ScanConcurrencyMode.SingleThread,
            warnings,
            cancellationToken);
    }

    /// <summary>
    /// 使用多线程处理非零字节文件分组。
    /// 并发度固定为 Environment.ProcessorCount，用户不可修改。
    /// </summary>
    /// <param name="sizeCandidates">同大小候选文件列表。</param>
    /// <param name="warnings">警告输出集合。</param>
    /// <param name="fileProcessed">单个文件完成处理后的进度计数回调。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>有效重复文件组。</returns>
    private List<DuplicateFileGroup> BuildHashedGroupsMultiThread(
        IReadOnlyList<FileCandidate> sizeCandidates,
        ConcurrentBag<string> warnings,
        Action fileProcessed,
        CancellationToken cancellationToken)
    {
        ConcurrentDictionary<string, ConcurrentBag<FileCandidate>> hashGroups = new(
            StringComparer.OrdinalIgnoreCase);

        ParallelOptions options = new()
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Environment.ProcessorCount,
        };

        try
        {
            Parallel.ForEach(sizeCandidates, options, candidate =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                try
                {
                    FileCandidate hashedCandidate = hashCalculator.CalculateSha256(
                        candidate,
                        cancellationToken);

                    if (hashedCandidate.Sha256 is not null)
                    {
                        hashGroups
                            .GetOrAdd(hashedCandidate.Sha256, _ => [])
                            .Add(hashedCandidate);
                    }
                }
                catch (OperationCanceledException)
                {
                    warnings.Add(CanceledWarning);
                }
                catch (Exception ex) when (IsFileAccessException(ex))
                {
                    warnings.Add($"计算哈希失败：{candidate.FilePath}；{ex.Message}");
                }
                finally
                {
                    fileProcessed();
                }
            });
        }
        catch (OperationCanceledException)
        {
            warnings.Add(CanceledWarning);
        }

        Dictionary<string, List<FileCandidate>> orderedHashGroups = hashGroups.ToDictionary(
            pair => pair.Key,
            pair => pair.Value
                .OrderBy(candidate => candidate.FilePath, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            StringComparer.OrdinalIgnoreCase);

        return BuildVerifiedGroups(
            orderedHashGroups,
            ScanConcurrencyMode.MultiThread,
            warnings,
            cancellationToken);
    }

    /// <summary>
    /// 对同 SHA-256 分组执行基准文件逐字节终验。
    /// </summary>
    /// <param name="hashGroups">按哈希值聚合后的候选文件。</param>
    /// <param name="concurrencyMode">终验时使用的并发模式。</param>
    /// <param name="warnings">警告输出集合。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>通过终验的重复文件组。</returns>
    private List<DuplicateFileGroup> BuildVerifiedGroups(
        IReadOnlyDictionary<string, List<FileCandidate>> hashGroups,
        ScanConcurrencyMode concurrencyMode,
        ConcurrentBag<string> warnings,
        CancellationToken cancellationToken)
    {
        List<DuplicateFileGroup> groups = [];

        foreach (KeyValuePair<string, List<FileCandidate>> hashGroup in hashGroups)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (hashGroup.Value.Count < 2)
            {
                continue;
            }

            List<FileCandidate> verifiedCandidates = concurrencyMode == ScanConcurrencyMode.MultiThread
                ? VerifyAgainstBaselineMultiThread(hashGroup.Value, warnings, cancellationToken)
                : VerifyAgainstBaselineSingleThread(hashGroup.Value, warnings, cancellationToken);

            if (verifiedCandidates.Count >= 2)
            {
                groups.Add(BuildDuplicateGroup(hashGroup.Key, verifiedCandidates));
            }
        }

        return groups;
    }

    /// <summary>
    /// 只选取路径排序后的第一个文件作为基准文件，其余文件只与该基准文件比较。
    /// </summary>
    /// <param name="hashGroup">同 SHA-256 候选文件分组。</param>
    /// <param name="warnings">警告输出集合。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>与基准文件逐字节一致的候选文件。</returns>
    private List<FileCandidate> VerifyAgainstBaselineSingleThread(
        IReadOnlyList<FileCandidate> hashGroup,
        ConcurrentBag<string> warnings,
        CancellationToken cancellationToken)
    {
        List<FileCandidate> orderedCandidates = hashGroup
            .OrderBy(candidate => candidate.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToList();

        FileCandidate baseline = orderedCandidates[0];
        List<FileCandidate> verifiedCandidates = [baseline];

        foreach (FileCandidate candidate in orderedCandidates.Skip(1))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                if (byteComparer.IsSameAsBaseline(baseline, candidate, cancellationToken))
                {
                    verifiedCandidates.Add(candidate);
                }
            }
            catch (OperationCanceledException)
            {
                warnings.Add(CanceledWarning);
                break;
            }
            catch (Exception ex) when (IsFileAccessException(ex))
            {
                warnings.Add($"逐字节比对失败：{candidate.FilePath}；{ex.Message}");
            }
        }

        return verifiedCandidates;
    }

    /// <summary>
    /// 使用多线程执行基准文件逐字节终验。
    /// </summary>
    /// <param name="hashGroup">同 SHA-256 候选文件分组。</param>
    /// <param name="warnings">警告输出集合。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>与基准文件逐字节一致的候选文件。</returns>
    private List<FileCandidate> VerifyAgainstBaselineMultiThread(
        IReadOnlyList<FileCandidate> hashGroup,
        ConcurrentBag<string> warnings,
        CancellationToken cancellationToken)
    {
        List<FileCandidate> orderedCandidates = hashGroup
            .OrderBy(candidate => candidate.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToList();

        FileCandidate baseline = orderedCandidates[0];
        ConcurrentBag<FileCandidate> verifiedCandidates = [];
        verifiedCandidates.Add(baseline);

        ParallelOptions options = new()
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Environment.ProcessorCount,
        };

        try
        {
            Parallel.ForEach(orderedCandidates.Skip(1), options, candidate =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                try
                {
                    if (byteComparer.IsSameAsBaseline(baseline, candidate, cancellationToken))
                    {
                        verifiedCandidates.Add(candidate);
                    }
                }
                catch (OperationCanceledException)
                {
                    warnings.Add(CanceledWarning);
                }
                catch (Exception ex) when (IsFileAccessException(ex))
                {
                    warnings.Add($"逐字节比对失败：{candidate.FilePath}；{ex.Message}");
                }
            });
        }
        catch (OperationCanceledException)
        {
            warnings.Add(CanceledWarning);
        }

        return verifiedCandidates
            .OrderBy(candidate => candidate.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// 为零字节文件构建重复组，按需求无需计算哈希或逐字节比对。
    /// </summary>
    /// <param name="zeroByteCandidates">零字节候选文件。</param>
    /// <returns>零字节重复文件组。</returns>
    private static DuplicateFileGroup BuildZeroByteGroup(IEnumerable<FileCandidate> zeroByteCandidates)
    {
        List<FileCandidate> orderedCandidates = zeroByteCandidates
            .OrderBy(candidate => candidate.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToList();

        List<DuplicateFileEntry> entries = orderedCandidates
            .Select(candidate => ToDuplicateFileEntry(candidate, sha256: string.Empty))
            .ToList();

        return new DuplicateFileGroup(
            ZeroByteGroupId,
            FileSizeBytes: 0,
            Sha256: string.Empty,
            entries,
            ReleasableBytes: 0);
    }

    /// <summary>
    /// 根据通过终验的候选文件构建普通重复文件组。
    /// </summary>
    /// <param name="sha256">组内文件 SHA-256。</param>
    /// <param name="verifiedCandidates">通过终验的候选文件集合。</param>
    /// <returns>重复文件组。</returns>
    private static DuplicateFileGroup BuildDuplicateGroup(
        string sha256,
        IReadOnlyList<FileCandidate> verifiedCandidates)
    {
        List<FileCandidate> orderedCandidates = verifiedCandidates
            .OrderBy(candidate => candidate.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToList();

        long fileSizeBytes = orderedCandidates[0].FileSizeBytes;
        List<DuplicateFileEntry> entries = orderedCandidates
            .Select(candidate => ToDuplicateFileEntry(candidate, sha256))
            .ToList();

        return new DuplicateFileGroup(
            $"{sha256}_{fileSizeBytes}",
            fileSizeBytes,
            sha256,
            entries,
            ReleasableBytes: (entries.Count - 1) * fileSizeBytes);
    }

    /// <summary>
    /// 将候选文件转换为扫描结果中的文件条目。
    /// </summary>
    /// <param name="candidate">候选文件。</param>
    /// <param name="sha256">文件 SHA-256；零字节文件为空字符串。</param>
    /// <returns>重复文件条目。</returns>
    private static DuplicateFileEntry ToDuplicateFileEntry(FileCandidate candidate, string sha256)
    {
        return new DuplicateFileEntry(
            candidate.FilePath,
            candidate.FileSizeBytes,
            candidate.ModifiedUtc,
            sha256,
            FileAvailabilityStatus.Normal);
    }

    /// <summary>
    /// 构建最终扫描结果，并对重复组和警告做稳定排序。
    /// </summary>
    /// <param name="groups">扫描得到的重复组。</param>
    /// <param name="totalFileCount">参与扫描统计的候选文件数。</param>
    /// <param name="warnings">扫描警告集合。</param>
    /// <returns>扫描结果。</returns>
    private static ScanResult BuildScanResult(
        IReadOnlyList<DuplicateFileGroup> groups,
        int totalFileCount,
        ConcurrentBag<string> warnings)
    {
        List<DuplicateFileGroup> sortedGroups = groups
            .Where(group => group.Entries.Count >= 2)
            .OrderByDescending(group => group.ReleasableBytes)
            .ThenBy(group => group.GroupId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        ScanSummary summary = new(
            TotalFileCount: totalFileCount,
            DuplicateGroupCount: sortedGroups.Count,
            DuplicateFileCount: sortedGroups.Sum(group => group.Entries.Count),
            ReleasableBytes: sortedGroups.Sum(group => group.ReleasableBytes),
            IsLongPathEnabled: false);

        List<string> orderedWarnings = warnings
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(warning => warning, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ScanResult(sortedGroups, summary, orderedWarnings);
    }

    /// <summary>
    /// 判断异常是否属于可以记录并跳过的文件访问错误。
    /// </summary>
    /// <param name="exception">待判断异常。</param>
    /// <returns>属于文件访问错误时返回 true。</returns>
    private static bool IsFileAccessException(Exception exception)
    {
        return exception is UnauthorizedAccessException
            or PathTooLongException
            or IOException
            or DirectoryNotFoundException
            or System.Security.SecurityException;
    }
}
