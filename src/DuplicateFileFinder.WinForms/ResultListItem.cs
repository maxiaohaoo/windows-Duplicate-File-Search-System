using DuplicateFileFinder.Core.Models;

namespace DuplicateFileFinder.WinForms;

/// <summary>
/// 表示 WinForms 虚拟结果列表中的一行数据。
/// 该模型把重复文件组和组内文件展开成扁平行，便于 ListView.VirtualMode 按索引读取。
/// </summary>
internal sealed class ResultListItem
{
    /// <summary>
    /// 初始化虚拟列表行。
    /// </summary>
    /// <param name="isGroup">当前行是否为重复文件组标题行。</param>
    /// <param name="group">当前行所属重复文件组。</param>
    /// <param name="entry">文件行对应的文件条目；组标题行为空。</param>
    /// <param name="displayName">第一列显示文本。</param>
    /// <param name="fileSizeText">文件大小显示文本。</param>
    /// <param name="modifiedText">修改时间显示文本。</param>
    /// <param name="hashOrReleasableText">哈希或可释放空间显示文本。</param>
    /// <param name="statusText">文件状态显示文本。</param>
    public ResultListItem(
        bool isGroup,
        DuplicateFileGroup group,
        DuplicateFileEntry? entry,
        string displayName,
        string fileSizeText,
        string modifiedText,
        string hashOrReleasableText,
        string statusText)
    {
        IsGroup = isGroup;
        Group = group;
        Entry = entry;
        DisplayName = displayName;
        FileSizeText = fileSizeText;
        ModifiedText = modifiedText;
        HashOrReleasableText = hashOrReleasableText;
        StatusText = statusText;
    }

    /// <summary>
    /// 获取当前行是否为重复文件组标题行。
    /// </summary>
    public bool IsGroup { get; }

    /// <summary>
    /// 获取当前行所属重复文件组。
    /// </summary>
    public DuplicateFileGroup Group { get; }

    /// <summary>
    /// 获取文件行对应的文件条目；组标题行为空。
    /// </summary>
    public DuplicateFileEntry? Entry { get; }

    /// <summary>
    /// 获取第一列显示文本。
    /// </summary>
    public string DisplayName { get; }

    /// <summary>
    /// 获取文件大小显示文本。
    /// </summary>
    public string FileSizeText { get; }

    /// <summary>
    /// 获取修改时间显示文本。
    /// </summary>
    public string ModifiedText { get; }

    /// <summary>
    /// 获取哈希或可释放空间显示文本。
    /// </summary>
    public string HashOrReleasableText { get; }

    /// <summary>
    /// 获取文件状态显示文本。
    /// </summary>
    public string StatusText { get; }

    /// <summary>
    /// 获取或设置当前文件行是否被选为删除目标。
    /// 组标题行始终不参与删除选择。
    /// </summary>
    public bool IsCheckedForDeletion { get; set; }
}
