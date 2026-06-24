using System.Text;

namespace DuplicateFileFinder.Tests.TestDataGenerator;

/// <summary>
/// 阶段1测试数据生成器。
/// 自动创建需求书规定的测试目录，用于验证重复识别、零字节文件、中文路径和逗号路径。
/// </summary>
internal static class Program
{
    private const int LargeFileSizeBytes = 1024 * 1024;

    /// <summary>
    /// 程序入口，默认在当前目录下创建 GeneratedData，也可通过第一个参数指定输出目录。
    /// </summary>
    /// <param name="args">可选参数：测试数据输出目录。</param>
    private static void Main(string[] args)
    {
        string outputRoot = args.Length > 0
            ? Path.GetFullPath(args[0])
            : Path.GetFullPath("GeneratedData");

        Directory.CreateDirectory(outputRoot);

        CreateSameFiles(outputRoot);
        CreateDifferentFiles(outputRoot);
        CreateEmptyFiles(outputRoot);
        CreateChineseNameFiles(outputRoot);
        CreateCommaNameFiles(outputRoot);
        CreateLongPathFiles(outputRoot);
        CreateLargeFiles(outputRoot);
        CreateBlackListFiles(outputRoot);
        CreateMissingFilesDirectory(outputRoot);

        Console.WriteLine($"测试数据已生成：{outputRoot}");
    }

    /// <summary>
    /// 创建内容完全一致的普通重复文件。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    private static void CreateSameFiles(string outputRoot)
    {
        string directory = CreateScenarioDirectory(outputRoot, "SameFiles");
        WriteText(Path.Combine(directory, "same-a.txt"), "same file content");
        WriteText(Path.Combine(directory, "same-b.txt"), "same file content");
        WriteText(Path.Combine(directory, "unique.txt"), "unique file content");
    }

    /// <summary>
    /// 创建大小相同但内容不同的文件，用于验证不会误判。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    private static void CreateDifferentFiles(string outputRoot)
    {
        string directory = CreateScenarioDirectory(outputRoot, "DifferentFiles");
        WriteText(Path.Combine(directory, "different-a.bin"), "ABCDEF");
        WriteText(Path.Combine(directory, "different-b.bin"), "UVWXYZ");
    }

    /// <summary>
    /// 创建两个零字节文件，用于验证零字节文件直接形成重复组。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    private static void CreateEmptyFiles(string outputRoot)
    {
        string directory = CreateScenarioDirectory(outputRoot, "EmptyFiles");
        using (File.Create(Path.Combine(directory, "empty-a.bin")))
        {
        }

        using (File.Create(Path.Combine(directory, "empty-b.bin")))
        {
        }
    }

    /// <summary>
    /// 创建中文目录和中文文件名，用于验证中文路径处理。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    private static void CreateChineseNameFiles(string outputRoot)
    {
        string directory = CreateScenarioDirectory(outputRoot, Path.Combine("ChineseName", "中文目录"));
        WriteText(Path.Combine(directory, "重复文件一.txt"), "中文重复内容");
        WriteText(Path.Combine(directory, "重复文件二.txt"), "中文重复内容");
    }

    /// <summary>
    /// 创建包含逗号的文件名，用于后续 CSV 阶段验证转义。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    private static void CreateCommaNameFiles(string outputRoot)
    {
        string directory = CreateScenarioDirectory(outputRoot, "CommaName");
        WriteText(Path.Combine(directory, "comma,name-a.txt"), "comma duplicate content");
        WriteText(Path.Combine(directory, "comma,name-b.txt"), "comma duplicate content");
    }

    /// <summary>
    /// 创建较深目录，用于后续长路径处理验证。
    /// 阶段1只生成数据，不修改系统长路径策略。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    private static void CreateLongPathFiles(string outputRoot)
    {
        string directory = Path.Combine(outputRoot, "LongPath");
        for (int index = 0; index < 8; index++)
        {
            directory = Path.Combine(directory, $"level-{index:00}-long-name");
        }

        Directory.CreateDirectory(directory);
        WriteText(Path.Combine(directory, "long-a.txt"), "long path duplicate content");
        WriteText(Path.Combine(directory, "long-b.txt"), "long path duplicate content");
    }

    /// <summary>
    /// 创建两个 1MB 大文件，用于验证流式哈希和逐字节比较。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    private static void CreateLargeFiles(string outputRoot)
    {
        string directory = CreateScenarioDirectory(outputRoot, "LargeFiles");
        byte[] content = BuildLargeFileContent();
        WriteBytesByStream(Path.Combine(directory, "large-a.bin"), content);
        WriteBytesByStream(Path.Combine(directory, "large-b.bin"), content);
    }

    /// <summary>
    /// 创建可作为自定义黑名单目标的目录。
    /// 阶段1手工验证时可将该目录加入 ScanRequest.BlackListPaths。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    private static void CreateBlackListFiles(string outputRoot)
    {
        string directory = CreateScenarioDirectory(outputRoot, Path.Combine("BlackList", "Blocked"));
        WriteText(Path.Combine(directory, "blocked-a.txt"), "blocked duplicate content");
        WriteText(Path.Combine(directory, "blocked-b.txt"), "blocked duplicate content");
    }

    /// <summary>
    /// 创建 MissingFiles 目录和说明文件，供阶段5 CSV 导入状态验证扩展。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    private static void CreateMissingFilesDirectory(string outputRoot)
    {
        string directory = CreateScenarioDirectory(outputRoot, "MissingFiles");
        WriteText(
            Path.Combine(directory, "README.txt"),
            "阶段5 CSV 导入测试时，可在导出后手动移动文件来验证不存在/已移动状态。");
    }

    /// <summary>
    /// 创建测试场景目录。
    /// </summary>
    /// <param name="outputRoot">测试数据根目录。</param>
    /// <param name="scenarioPath">场景相对路径。</param>
    /// <returns>场景目录完整路径。</returns>
    private static string CreateScenarioDirectory(string outputRoot, string scenarioPath)
    {
        string directory = Path.Combine(outputRoot, scenarioPath);
        Directory.CreateDirectory(directory);
        return directory;
    }

    /// <summary>
    /// 使用 UTF-8 写入文本文件。
    /// </summary>
    /// <param name="filePath">目标文件路径。</param>
    /// <param name="content">文本内容。</param>
    private static void WriteText(string filePath, string content)
    {
        File.WriteAllText(filePath, content, Encoding.UTF8);
    }

    /// <summary>
    /// 构造确定性大文件内容，避免依赖随机数导致结果不可复现。
    /// </summary>
    /// <returns>大文件字节数组。</returns>
    private static byte[] BuildLargeFileContent()
    {
        byte[] content = new byte[LargeFileSizeBytes];
        for (int index = 0; index < content.Length; index++)
        {
            content[index] = (byte)(index % 251);
        }

        return content;
    }

    /// <summary>
    /// 通过 FileStream 写入字节内容，避免一次性 API 掩盖流式处理验证目的。
    /// </summary>
    /// <param name="filePath">目标文件路径。</param>
    /// <param name="content">待写入字节。</param>
    private static void WriteBytesByStream(string filePath, byte[] content)
    {
        using FileStream stream = new(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(content, 0, content.Length);
    }
}
