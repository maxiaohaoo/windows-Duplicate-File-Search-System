# 阶段0 架构设计

本文档对应《Windows 重复文件查找工具需求规格书 V6.0 Final》的阶段0交付。

阶段0目标是建立可编译的项目骨架、接口契约、DTO 模型和后续阶段计划。
本阶段禁止实现扫描、哈希、CSV、UI、删除等业务逻辑。

## 1. 解决方案结构

```text
DuplicateFileFinder

├─ DuplicateFileFinder.sln
├─ docs
│  └─ Phase0_Architecture.md
├─ src
│  ├─ DuplicateFileFinder.Core
│  ├─ DuplicateFileFinder.Console
│  └─ DuplicateFileFinder.WinForms
└─ tests
   └─ DuplicateFileFinder.Tests
      └─ TestDataGenerator
```

## 2. 项目职责

```text
DuplicateFileFinder.Core
  DTO、枚举、接口契约。后续核心扫描、过滤、比对、CSV、删除服务均从这里扩展。

DuplicateFileFinder.Console
  控制台入口占位。后续可用于调试扫描引擎或执行批处理验证。

DuplicateFileFinder.WinForms
  Windows Forms 入口占位。阶段4才实现完整界面。

DuplicateFileFinder.Tests
  测试项目占位。后续阶段随功能逐步补充测试。

TestDataGenerator
  测试数据生成器目录占位。阶段1交付时补充 C# 控制台生成器。
```

## 3. DTO 模型

```text
FileCandidate
  FilePath
  FileSizeBytes
  ModifiedUtc
  Sha256

DuplicateFileEntry
  FilePath
  FileSizeBytes
  ModifiedUtc
  Sha256
  AvailabilityStatus

DuplicateFileGroup
  GroupId
  FileSizeBytes
  Sha256
  Entries
  ReleasableBytes

ScanRequest
  TargetMode
  TargetPaths
  BlackListPaths
  ExtensionFilters
  ConcurrencyMode

ScanResult
  Groups
  Summary
  Warnings

ScanProgress
  Stage
  DiscoveredFileCount
  ProcessedFileCount
  TotalFileCount
  Message
  ForceRefresh

CsvDuplicateRecord
  GroupID
  FilePath
  FileSize(B)
  ModifiedDate
  SHA256
```

## 4. 接口定义

```text
IFileEnumerator
  负责文件枚举契约。
  后续实现必须使用 Directory.EnumerateFiles 和 EnumerationOptions。

IDuplicateScanner
  负责重复文件扫描入口契约。
  阶段1开始提供具体实现。

IHashCalculator
  负责 SHA-256 计算契约。
  后续实现必须使用 8KB 缓冲区流式读取。

IByteComparer
  负责逐字节终验契约。
  后续实现只允许候选文件与基准文件比较，禁止 O(N²) 两两比较。

IBlackListMatcher
  负责黑名单路径匹配契约。
  后续实现必须大小写不敏感并保证目录边界。

IExtensionFilter
  负责扩展名过滤契约。
  后续实现必须支持逗号分隔和大小写不敏感。

IResultStore
  负责结果持久化契约。
  阶段5才实现 UTF-8 BOM CSV 导入导出。

IRecycleBinDeletionService
  负责回收站删除契约。
  阶段5才实现，禁止物理删除。
```

## 5. ASCII 流程图

```text
+----------------------+
| 用户选择扫描范围      |
+----------+-----------+
           |
           v
+----------------------+
| 构建 ScanRequest      |
+----------+-----------+
           |
           v
+----------------------+
| 阶段1: 枚举文件       |
| 黑名单/扩展名过滤     |
+----------+-----------+
           |
           v
+----------------------+
| 阶段1: 按大小分组     |
+----------+-----------+
           |
           v
+----------------------+
| 阶段1: SHA-256 分组   |
+----------+-----------+
           |
           v
+----------------------+
| 阶段1: 基准文件终验   |
+----------+-----------+
           |
           v
+----------------------+
| 阶段3: 进度回调       |
| 完成/取消/异常刷新    |
+----------+-----------+
           |
           v
+----------------------+
| 阶段4: UI 展示结果    |
+----------+-----------+
           |
           v
+----------------------+
| 阶段5: CSV/回收站删除 |
+----------------------+
```

## 6. ASCII 界面草图

```text
+--------------------------------------------------------------------+
| Windows 重复文件查找工具                                            |
+--------------------------------------------------------------------+
| 扫描范围                                                           |
| ( ) 扫描盘符   [ ] C:  [ ] D:  [ ] E:                              |
| ( ) 指定文件夹 [浏览...]  C:\Users\Example                          |
+--------------------------------------------------------------------+
| 过滤条件                                                           |
| 扩展名: [.jpg,.png,.pdf]                                           |
| 黑名单: [添加] [删除] [恢复默认]                                    |
+--------------------------------------------------------------------+
| 扫描模式                                                           |
| ( ) 单线程   ( ) 多线程                                             |
| [开始扫描] [取消扫描]                                               |
+--------------------------------------------------------------------+
| 进度: [====================            ] 已处理 120 / 300           |
+--------------------------------------------------------------------+
| 结果列表                                                           |
| ------------------------------------------------------------------ |
| 组 | 可释放空间 | 文件大小 | 文件路径 | 修改时间 | 状态             |
| ------------------------------------------------------------------ |
| 1  | 20 MB      | 10 MB    | C:\A\a.pdf | ... | 正常              |
| 1  | 20 MB      | 10 MB    | D:\B\a.pdf | ... | 正常              |
+--------------------------------------------------------------------+
| 状态: 总文件数 | 重复组数 | 重复文件数 | 可释放空间 | 长路径支持     |
+--------------------------------------------------------------------+
```

## 7. CSV 结构设计

CSV 编码要求：

```text
UTF-8 with BOM
```

CSV 字段：

```text
GroupID,FilePath,FileSize(B),ModifiedDate,SHA256
```

字段说明：

```text
GroupID
  格式为 {SHA256}_{FileSize}。
  仅用于导入后恢复 UI 分组，不作为最终重复判定依据。

FilePath
  文件完整路径。必须支持中文路径、逗号路径和空格路径。

FileSize(B)
  文件大小，单位为字节。

ModifiedDate
  文件修改时间文本。

SHA256
  文件 SHA-256 值。
```

CSV 转义规则将在阶段5实现，必须处理逗号、引号、换行和 UTF-8 BOM。

## 8. 测试数据结构设计

阶段1交付时，`tests/DuplicateFileFinder.Tests/TestDataGenerator` 必须生成：

```text
GeneratedData
├─ SameFiles
├─ DifferentFiles
├─ EmptyFiles
├─ ChineseName
├─ CommaName
├─ LongPath
├─ LargeFiles
├─ BlackList
└─ MissingFiles
```

数据目的：

```text
SameFiles
  验证内容完全一致的重复文件。

DifferentFiles
  验证大小相同但内容不同的文件不会误判。

EmptyFiles
  验证零字节文件直接归为重复组。

ChineseName
  验证中文路径和中文文件名。

CommaName
  验证路径或文件名包含逗号时 CSV 仍可正确处理。

LongPath
  验证长路径异常处理和跳过策略。

LargeFiles
  验证流式读取，不将大文件读入内存。

BlackList
  验证黑名单路径过滤。

MissingFiles
  验证 CSV 导入后 File.Exists 状态识别。
```

## 9. 阶段实施计划

```text
阶段0
  建立项目骨架、DTO、接口、ASCII 图、CSV 设计、测试数据结构设计。

阶段1
  实现文件枚举、黑名单过滤、扩展名过滤、大小分组、SHA-256、
  基准文件逐字节终验、零字节文件处理、重复组输出。
  同时交付 TestDataGenerator。

阶段2
  实现单线程/多线程模式、ConcurrentDictionary、ConcurrentBag、
  CancellationToken、异常捕获、ReparsePoint 跳过。

阶段3
  实现 IProgress、两阶段进度、UI 刷新节流和强制最终刷新。

阶段4
  实现完整 Windows Forms 界面、状态栏、进度条、结果展示、
  VirtualMode、长路径状态显示。

阶段5
  实现回收站删除、安全校验、CSV 导入导出、File.Exists 校验、
  状态列、无效组剔除和删除前确认。
```

## 10. 阶段0边界确认

本阶段只包含：

- `.sln`
- `.csproj`
- DTO
- enum
- interface
- 空壳入口
- 架构文档

本阶段不包含：

- 扫描逻辑
- 哈希逻辑
- CSV 读写逻辑
- WinForms 控件和事件逻辑
- 删除逻辑
- 测试数据生成逻辑
