# 阶段1 交付说明

本文档对应《Windows 重复文件查找工具需求规格书 V6.0 Final》的阶段1交付。

## 1. 本阶段完成内容

- 实现文件枚举，使用 `Directory.EnumerateFiles` 与 `EnumerationOptions`。
- 实现黑名单过滤，大小写不敏感，并保证目录边界匹配。
- 实现扩展名过滤，支持逗号分隔与大小写不敏感。
- 实现按文件大小分组。
- 实现 SHA-256 流式哈希，固定使用 8KB 缓冲区，未使用 `File.ReadAllBytes`。
- 实现基准文件逐字节终验，只将候选文件与路径排序后的第一个基准文件比较。
- 实现零字节文件重复组处理，零字节文件不计算哈希、不做逐字节比较。
- 实现重复组输出，并按可释放空间降序排序。
- 实现阶段1测试数据生成器。
- 提供控制台验证入口，用于阶段1手工测试核心扫描引擎。

## 2. 新增文件

```text
src\DuplicateFileFinder.Core\Defaults\DefaultBlackListPaths.cs
src\DuplicateFileFinder.Core\Services\BlackListMatcher.cs
src\DuplicateFileFinder.Core\Services\ExtensionFilter.cs
src\DuplicateFileFinder.Core\Services\FileEnumerator.cs
src\DuplicateFileFinder.Core\Services\Sha256HashCalculator.cs
src\DuplicateFileFinder.Core\Services\ByteComparer.cs
src\DuplicateFileFinder.Core\Services\DuplicateScanner.cs
tests\DuplicateFileFinder.Tests\TestDataGenerator\TestDataGenerator.csproj
tests\DuplicateFileFinder.Tests\TestDataGenerator\Program.cs
docs\Phase1_Delivery.md
```

## 3. 修改文件

```text
DuplicateFileFinder.sln
src\DuplicateFileFinder.Console\Program.cs
tests\DuplicateFileFinder.Tests\DuplicateFileFinder.Tests.csproj
tests\DuplicateFileFinder.Tests\TestDataGenerator\README.md
```

## 4. 核心实现说明

阶段1扫描流程如下：

```text
扫描目标
  -> Directory.EnumerateFiles 枚举文件
  -> 黑名单过滤
  -> 扩展名过滤
  -> 按文件大小分组
  -> 零字节文件直接形成重复组
  -> 非零字节文件计算 SHA-256
  -> 同 SHA-256 分组内按路径排序
  -> 只与第一个基准文件逐字节比较
  -> 剔除终验失败文件
  -> 输出有效重复组
  -> 按可释放空间降序排序
```

阶段1未实现以下内容，避免跨阶段：

- WinForms UI
- `CancellationToken`
- 并发扫描
- CSV 导入导出
- 删除或回收站删除

## 5. 编译方法

```text
dotnet build DuplicateFileFinder.sln
```

本阶段验证结果：

```text
0 个警告
0 个错误
```

## 6. 测试方法

生成测试数据：

```text
dotnet run --project tests\DuplicateFileFinder.Tests\TestDataGenerator\TestDataGenerator.csproj -- stage1-test-data
```

全量扫描验证：

```text
dotnet run --project src\DuplicateFileFinder.Console\DuplicateFileFinder.Console.csproj -- stage1-test-data
```

本次结果：

```text
总文件数：18
重复组数：7
重复文件数：14
可释放空间：1048701 字节
```

扩展名过滤验证：

```text
dotnet run --no-build --project src\DuplicateFileFinder.Console\DuplicateFileFinder.Console.csproj -- stage1-test-data .txt
```

本次结果：

```text
总文件数：12
重复组数：5
重复文件数：10
可释放空间：125 字节
```

黑名单过滤验证：

```text
dotnet run --no-build --project src\DuplicateFileFinder.Console\DuplicateFileFinder.Console.csproj -- stage1-test-data - stage1-test-data\BlackList
```

本次结果：

```text
总文件数：16
重复组数：6
重复文件数：12
可释放空间：1048673 字节
```

## 7. 已知问题

- 阶段1仅实现单线程核心扫描；并发、取消和完整异常捕获属于阶段2。
- 阶段1控制台入口只用于验证核心扫描结果，不是最终 UI。
- `ScanSummary.IsLongPathEnabled` 暂未检测系统策略；启动检测和状态栏显示属于阶段4。

## 8. 是否进入下一阶段

阶段1已完成并通过编译与手工验证。

根据开发执行 Agent 要求：完成一个阶段后必须停止，等待用户明确确认后才能进入阶段2。
