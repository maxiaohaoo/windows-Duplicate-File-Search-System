# 阶段2 交付说明

本文档对应《Windows 重复文件查找工具开发执行Agent V5.0》的阶段2交付。

## 1. 本阶段完成内容

- 实现单线程扫描模式。
- 实现多线程扫描模式。
- 多线程模式使用 `ConcurrentDictionary` 按 SHA-256 聚合候选文件。
- 扫描警告和多线程终验结果使用 `ConcurrentBag`。
- 多线程并发度固定为 `Environment.ProcessorCount`，不提供用户可配置入口。
- 扫描、文件枚举、哈希计算、逐字节比对均支持 `CancellationToken`。
- 取消后停止后续扫描，返回当前已发现结果，并输出 `扫描已取消` 警告。
- 文件枚举使用 `EnumerationOptions.AttributesToSkip = FileAttributes.ReparsePoint`。
- 扫描过程中捕获可恢复的文件访问异常，并以警告形式返回。
- 控制台验证入口增加并发模式和取消验证参数。

## 2. 修改文件

```text
src\DuplicateFileFinder.Core\Interfaces\IDuplicateScanner.cs
src\DuplicateFileFinder.Core\Interfaces\IFileEnumerator.cs
src\DuplicateFileFinder.Core\Interfaces\IHashCalculator.cs
src\DuplicateFileFinder.Core\Interfaces\IByteComparer.cs
src\DuplicateFileFinder.Core\Services\FileEnumerator.cs
src\DuplicateFileFinder.Core\Services\Sha256HashCalculator.cs
src\DuplicateFileFinder.Core\Services\ByteComparer.cs
src\DuplicateFileFinder.Core\Services\DuplicateScanner.cs
src\DuplicateFileFinder.Console\Program.cs
docs\Phase2_Delivery.md
```

## 3. 核心实现说明

阶段2扫描流程如下：

```text
扫描目标
  -> Directory.EnumerateFiles + EnumerationOptions 枚举文件
  -> 跳过 ReparsePoint
  -> 黑名单过滤
  -> 扩展名过滤
  -> 按文件大小分组
  -> 零字节文件直接形成重复组
  -> 根据 ScanConcurrencyMode 进入单线程或多线程分支
  -> 计算 SHA-256
  -> 同 SHA-256 分组内按路径排序
  -> 只与第一个基准文件逐字节比较
  -> 剔除终验失败文件
  -> 输出有效重复组
  -> 按可释放空间降序排序
```

## 4. 编译方法

```text
dotnet build DuplicateFileFinder.sln
```

本阶段验证结果：

```text
0 个警告
0 个错误
```

## 5. 测试方法与结果

生成测试数据：

```text
dotnet run --project tests\DuplicateFileFinder.Tests\TestDataGenerator\TestDataGenerator.csproj -- stage2-test-data
```

单线程扫描：

```text
dotnet run --no-build --project src\DuplicateFileFinder.Console\DuplicateFileFinder.Console.csproj -- stage2-test-data - - single
```

结果：

```text
总文件数：18
重复组数：7
重复文件数：14
可释放空间：1048701 字节
```

多线程扫描：

```text
dotnet run --no-build --project src\DuplicateFileFinder.Console\DuplicateFileFinder.Console.csproj -- stage2-test-data - - multi
```

结果：

```text
总文件数：18
重复组数：7
重复文件数：14
可释放空间：1048701 字节
```

取消扫描验证：

```text
dotnet run --no-build --project src\DuplicateFileFinder.Console\DuplicateFileFinder.Console.csproj -- stage2-test-data - - multi 0
```

结果：

```text
总文件数：0
重复组数：0
重复文件数：0
可释放空间：0 字节
警告：扫描已取消
```

黑名单过滤验证：

```text
dotnet run --no-build --project src\DuplicateFileFinder.Console\DuplicateFileFinder.Console.csproj -- stage2-test-data - stage2-test-data\BlackList multi
```

结果：

```text
总文件数：16
重复组数：6
重复文件数：12
可释放空间：1048673 字节
```

ReparsePoint 跳过验证：

```text
在 stage2-test-data 下创建指向 stage2-reparse-target 的 ReparseLink 目录联接后，
再次执行多线程扫描。
```

结果仍为：

```text
总文件数：18
重复组数：7
重复文件数：14
可释放空间：1048701 字节
```

说明目录联接未被枚举进入扫描结果。

## 6. 阶段边界

阶段2未实现以下内容，避免跨阶段：

- 阶段3进度回调与 UI 节流。
- 阶段4 WinForms 完整界面。
- 阶段5 CSV 导入导出。
- 阶段5 删除或回收站删除。

## 7. 是否进入下一阶段

阶段2已完成并通过编译与手工验证。

根据开发执行 Agent 要求：完成一个阶段后必须停止，等待用户明确确认后才能进入阶段3。
