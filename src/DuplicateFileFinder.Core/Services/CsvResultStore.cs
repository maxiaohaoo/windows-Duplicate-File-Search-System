using System.Globalization;
using System.Text;
using DuplicateFileFinder.Core.Enums;
using DuplicateFileFinder.Core.Interfaces;
using DuplicateFileFinder.Core.Models;
using Microsoft.VisualBasic.FileIO;

namespace DuplicateFileFinder.Core.Services;

/// <summary>
/// 负责重复文件结果的 UTF-8 BOM CSV 导入导出。
/// 导入时会立即校验文件是否存在，并剔除正常文件数不足 2 的无效组。
/// </summary>
public sealed class CsvResultStore : IResultStore
{
    private static readonly UTF8Encoding Utf8BomEncoding = new(encoderShouldEmitUTF8Identifier: true);
    private static readonly string[] Headers =
    [
        "GroupID",
        "FilePath",
        "FileSize(B)",
        "ModifiedDate",
        "SHA256",
    ];

    /// <summary>
    /// 将重复文件结果导出到 UTF-8 BOM CSV 文件。
    /// </summary>
    /// <param name="groups">待导出的重复文件组。</param>
    /// <param name="outputPath">导出目标路径。</param>
    public void Export(IReadOnlyList<DuplicateFileGroup> groups, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        using StreamWriter writer = new(outputPath, append: false, Utf8BomEncoding);
        writer.WriteLine(string.Join(",", Headers.Select(EscapeCsvField)));

        foreach (DuplicateFileGroup group in groups)
        {
            foreach (DuplicateFileEntry entry in group.Entries)
            {
                CsvDuplicateRecord record = new(
                    group.GroupId,
                    entry.FilePath,
                    entry.FileSizeBytes,
                    entry.ModifiedUtc.ToString("O", CultureInfo.InvariantCulture),
                    entry.Sha256);

                writer.WriteLine(ToCsvLine(record));
            }
        }
    }

    /// <summary>
    /// 从 CSV 文件导入重复文件结果，并按可释放空间降序恢复分组。
    /// </summary>
    /// <param name="inputPath">导入源路径。</param>
    /// <returns>恢复后的重复文件组。</returns>
    public IReadOnlyList<DuplicateFileGroup> Import(string inputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("CSV 文件不存在。", inputPath);
        }

        List<CsvDuplicateRecord> records = ReadRecords(inputPath);
        return records
            .GroupBy(record => record.GroupId, StringComparer.OrdinalIgnoreCase)
            .Select(BuildGroupFromRecords)
            .Where(group => group is not null)
            .Cast<DuplicateFileGroup>()
            .OrderByDescending(group => group.ReleasableBytes)
            .ThenBy(group => group.GroupId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// 使用 TextFieldParser 读取 CSV，避免手写逗号和引号解析逻辑。
    /// </summary>
    /// <param name="inputPath">导入源路径。</param>
    /// <returns>CSV 记录集合。</returns>
    private static List<CsvDuplicateRecord> ReadRecords(string inputPath)
    {
        List<CsvDuplicateRecord> records = [];

        using TextFieldParser parser = new(inputPath, Encoding.UTF8)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
        };
        parser.SetDelimiters(",");

        if (parser.EndOfData)
        {
            return records;
        }

        string[]? header = parser.ReadFields();
        ValidateHeader(header);

        while (!parser.EndOfData)
        {
            string[]? fields = parser.ReadFields();
            if (fields is null || fields.Length == 0)
            {
                continue;
            }

            if (fields.Length != Headers.Length)
            {
                throw new InvalidDataException("CSV 字段数量不正确。");
            }

            if (!long.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long size))
            {
                throw new InvalidDataException($"CSV 文件大小字段无效：{fields[2]}");
            }

            records.Add(new CsvDuplicateRecord(
                fields[0],
                fields[1],
                size,
                fields[3],
                fields[4]));
        }

        return records;
    }

    /// <summary>
    /// 校验 CSV 表头是否与需求书字段一致。
    /// </summary>
    /// <param name="header">读取到的表头字段。</param>
    private static void ValidateHeader(string[]? header)
    {
        if (header is null || header.Length != Headers.Length)
        {
            throw new InvalidDataException("CSV 表头不正确。");
        }

        for (int index = 0; index < Headers.Length; index++)
        {
            if (!header[index].Equals(Headers[index], StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"CSV 表头字段不正确：{header[index]}");
            }
        }
    }

    /// <summary>
    /// 根据同一个 GroupID 的记录恢复重复文件组。
    /// </summary>
    /// <param name="records">同组 CSV 记录。</param>
    /// <returns>有效重复组；正常文件数不足 2 时返回 null。</returns>
    private static DuplicateFileGroup? BuildGroupFromRecords(IEnumerable<CsvDuplicateRecord> records)
    {
        List<CsvDuplicateRecord> groupRecords = records.ToList();
        List<DuplicateFileEntry> entries = groupRecords
            .Select(ToDuplicateFileEntry)
            .OrderBy(entry => entry.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int normalEntryCount = entries.Count(entry => entry.AvailabilityStatus == FileAvailabilityStatus.Normal);
        if (normalEntryCount < 2)
        {
            return null;
        }

        DuplicateFileEntry firstEntry = entries[0];
        long fileSizeBytes = firstEntry.FileSizeBytes;
        string sha256 = firstEntry.Sha256;
        string groupId = groupRecords[0].GroupId;
        long releasableBytes = (normalEntryCount - 1) * fileSizeBytes;

        return new DuplicateFileGroup(groupId, fileSizeBytes, sha256, entries, releasableBytes);
    }

    /// <summary>
    /// 将 CSV 记录转换为结果文件条目，并立即校验文件是否存在。
    /// </summary>
    /// <param name="record">CSV 记录。</param>
    /// <returns>结果文件条目。</returns>
    private static DuplicateFileEntry ToDuplicateFileEntry(CsvDuplicateRecord record)
    {
        DateTime modifiedUtc = DateTime.TryParse(
            record.ModifiedDate,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out DateTime parsedDate)
            ? parsedDate.ToUniversalTime()
            : DateTime.MinValue;

        FileAvailabilityStatus status = File.Exists(record.FilePath)
            ? FileAvailabilityStatus.Normal
            : FileAvailabilityStatus.MissingOrMoved;

        return new DuplicateFileEntry(
            record.FilePath,
            record.FileSizeBytes,
            modifiedUtc,
            record.Sha256,
            status);
    }

    /// <summary>
    /// 将 CSV 记录转换为一行文本。
    /// </summary>
    /// <param name="record">CSV 记录。</param>
    /// <returns>符合 CSV 转义规则的一行文本。</returns>
    private static string ToCsvLine(CsvDuplicateRecord record)
    {
        string[] fields =
        [
            record.GroupId,
            record.FilePath,
            record.FileSizeBytes.ToString(CultureInfo.InvariantCulture),
            record.ModifiedDate,
            record.Sha256,
        ];

        return string.Join(",", fields.Select(EscapeCsvField));
    }

    /// <summary>
    /// 对 CSV 字段执行标准引号转义。
    /// </summary>
    /// <param name="field">原始字段文本。</param>
    /// <returns>转义后的字段文本。</returns>
    private static string EscapeCsvField(string field)
    {
        if (field.Contains('"') || field.Contains(',') || field.Contains('\r') || field.Contains('\n'))
        {
            return $"\"{field.Replace("\"", "\"\"")}\"";
        }

        return field;
    }
}
