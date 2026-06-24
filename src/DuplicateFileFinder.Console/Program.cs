using DuplicateFileFinder.Core.Defaults;
using DuplicateFileFinder.Core.Enums;
using DuplicateFileFinder.Core.Models;
using DuplicateFileFinder.Core.Services;

namespace DuplicateFileFinder.ConsoleApp;

/// <summary>
/// 阶段3控制台验证入口。
/// 该入口只用于手工验证核心扫描引擎，不实现正式 UI、CSV 或删除功能。
/// </summary>
internal static class Program
{
    /// <summary>
    /// 读取命令行扫描目录，执行重复文件扫描，并输出摘要和重复组明细。
    /// </summary>
    /// <param name="args">命令行参数：扫描目录、扩展名过滤、额外黑名单、并发模式和取消毫秒数。</param>
    private static void Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return;
        }

        string targetPath = args[0];
        IReadOnlyList<string> extensions = args.Length >= 2
            ? ParseCommaSeparatedValues(args[1])
            : [];
        IReadOnlyList<string> blackListPaths = args.Length >= 3
            ? DefaultBlackListPaths.Values.Concat(ParseCommaSeparatedValues(args[2])).ToList()
            : DefaultBlackListPaths.Values;
        ScanConcurrencyMode concurrencyMode = args.Length >= 4
            ? ParseConcurrencyMode(args[3])
            : ScanConcurrencyMode.SingleThread;

        ScanRequest request = new(
            ScanTargetMode.Folder,
            [targetPath],
            blackListPaths,
            extensions,
            concurrencyMode);

        DuplicateScanner scanner = new(
            new FileEnumerator(new BlackListMatcher(), new ExtensionFilter()),
            new Sha256HashCalculator(),
            new ByteComparer());

        using CancellationTokenSource cancellationTokenSource = new();
        if (args.Length >= 5 && int.TryParse(args[4], out int cancelAfterMilliseconds))
        {
            cancellationTokenSource.CancelAfter(TimeSpan.FromMilliseconds(cancelAfterMilliseconds));
        }

        ScanResult result = scanner.Scan(
            request,
            new ConsoleProgress(),
            cancellationTokenSource.Token);
        PrintResult(result);
    }

    /// <summary>
    /// 输出阶段2控制台验证用法。
    /// </summary>
    private static void PrintUsage()
    {
        System.Console.WriteLine(
            "用法：DuplicateFileFinder.Console <扫描目录> [扩展名过滤|-] [额外黑名单|-] [single|multi] [取消毫秒数]");
        System.Console.WriteLine(
            "示例：DuplicateFileFinder.Console C:\\Temp .jpg,.png C:\\Temp\\Blocked multi");
        System.Console.WriteLine(
            "取消验证：DuplicateFileFinder.Console C:\\Temp - - multi 0");
    }

    /// <summary>
    /// 将控制台参数中的逗号分隔文本转换为列表。
    /// </summary>
    /// <param name="value">原始参数文本。</param>
    /// <returns>去除空白后的参数列表。</returns>
    private static IReadOnlyList<string> ParseCommaSeparatedValues(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value == "-")
        {
            return [];
        }

        return value
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(item => item.Trim())
            .Where(item => item.Length > 0)
            .ToList();
    }

    /// <summary>
    /// 将命令行文本转换为扫描并发模式。
    /// </summary>
    /// <param name="value">用户传入的模式文本。</param>
    /// <returns>匹配到 multi 时返回多线程模式，否则返回单线程模式。</returns>
    private static ScanConcurrencyMode ParseConcurrencyMode(string value)
    {
        return value.Equals("multi", StringComparison.OrdinalIgnoreCase)
            ? ScanConcurrencyMode.MultiThread
            : ScanConcurrencyMode.SingleThread;
    }

    /// <summary>
    /// 输出扫描摘要、警告和重复文件组。
    /// </summary>
    /// <param name="result">扫描结果。</param>
    private static void PrintResult(ScanResult result)
    {
        System.Console.WriteLine($"总文件数：{result.Summary.TotalFileCount}");
        System.Console.WriteLine($"重复组数：{result.Summary.DuplicateGroupCount}");
        System.Console.WriteLine($"重复文件数：{result.Summary.DuplicateFileCount}");
        System.Console.WriteLine($"可释放空间：{result.Summary.ReleasableBytes} 字节");

        foreach (string warning in result.Warnings)
        {
            System.Console.WriteLine($"警告：{warning}");
        }

        foreach (DuplicateFileGroup group in result.Groups)
        {
            System.Console.WriteLine();
            System.Console.WriteLine($"组：{group.GroupId}");
            System.Console.WriteLine($"文件大小：{group.FileSizeBytes} 字节");
            System.Console.WriteLine($"可释放空间：{group.ReleasableBytes} 字节");

            foreach (DuplicateFileEntry entry in group.Entries)
            {
                System.Console.WriteLine($"  {entry.FilePath}");
            }
        }
    }

    /// <summary>
    /// 控制台进度接收器。
    /// 该类只显示核心层已经通过节流规则放行的进度，便于阶段3手工验证。
    /// </summary>
    private sealed class ConsoleProgress : IProgress<ScanProgress>
    {
        /// <summary>
        /// 输出当前扫描进度。
        /// </summary>
        /// <param name="value">核心层发出的进度对象。</param>
        public void Report(ScanProgress value)
        {
            string refreshText = value.ForceRefresh ? "强制刷新" : "普通刷新";
            System.Console.WriteLine(
                $"进度：{FormatStage(value.Stage)}；{value.Message}；{refreshText}");
        }

        /// <summary>
        /// 将进度阶段转换为更适合控制台查看的中文文本。
        /// </summary>
        /// <param name="stage">当前进度阶段。</param>
        /// <returns>中文阶段名称。</returns>
        private static string FormatStage(ProgressStage stage)
        {
            return stage switch
            {
                ProgressStage.EnumeratingFiles => "枚举文件",
                ProgressStage.ProcessingFiles => "哈希与比对",
                ProgressStage.Completed => "完成",
                ProgressStage.Canceled => "取消",
                ProgressStage.Failed => "异常",
                _ => "未知",
            };
        }
    }
}
