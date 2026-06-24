# 阶段3交付记录：进度回调与取消机制

## 实现范围

- 在 `IDuplicateScanner` 中新增 `IProgress<ScanProgress>` 扫描重载。
- 保留原有 `Scan(request, cancellationToken)` 调用方式，避免破坏阶段2验证入口。
- 增加核心层进度节流器 `ScanProgressReporter`。
- 支持两阶段进度：
  - 枚举文件：上报 `ProgressStage.EnumeratingFiles`，消息格式为“正在枚举文件... 已发现 X 个”。
  - 哈希与比对：上报 `ProgressStage.ProcessingFiles`，消息格式为“已处理 X / 总文件数”。
- 完成、取消、异常结束都会通过 `ForceRefresh = true` 强制上报一次最终进度。
- 控制台验证入口会显示核心层已放行的进度事件。

## 节流规则

普通进度仅在满足以下任一条件时发送：

- 距离上次刷新大于或等于 100ms。
- 枚举阶段新增发现文件数大于或等于 100。
- 处理阶段新增处理文件数大于或等于 100。

最终状态不走普通节流：

- `Completed`
- `Canceled`
- `Failed`

## 未进入范围

- 未实现完整 WinForms 主界面。
- 未实现 CSV 导入导出。
- 未实现删除或回收站功能。
- 未实现 UI 控件布局，只为后续 UI 提供核心进度数据。

## 验证方式

- `dotnet build DuplicateFileFinder.sln`
- 使用测试数据生成器创建阶段验证目录。
- 使用控制台扫描验证：
  - 正常扫描结果不变。
  - 取消后返回取消警告。
  - 控制台可见枚举、处理和最终强制刷新进度。
