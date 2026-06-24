# Windows 重复文件查找工具需求规格书 V6.0 Final

版本：V6.0 Final
状态：最终定稿版
适用对象：Codex、开发人员、代码审查人员

------

# 一、项目概述

开发一个 Windows 桌面应用程序（.NET 8 + Windows Forms），用于扫描用户指定范围内的文件，查找二进制内容完全一致的重复文件，并提供安全删除、CSV 导入导出、结果恢复等功能。

设计原则：

- 安全优先（防误删）
- 性能优先（大文件不爆内存）
- 稳定优先（异常不崩溃）
- 用户体验优先（清晰展示与辅助操作）

------

# 二、技术栈

## 目标框架

.NET 8

```xml
<TargetFramework>net8.0-windows</TargetFramework>
```

## UI

Windows Forms

## 编程语言

C#

## JSON

System.Text.Json

## 回收站删除

Microsoft.VisualBasic.FileIO

------

# 三、运行环境

支持：

- Windows 10
- Windows 11

依赖：

Windows Long Paths 策略已启用。

若未启用：

- PathTooLongException 必须捕获
- 超长路径文件自动跳过

------

# 四、扫描范围

## 模式 A：盘符扫描

显示所有逻辑盘符：

```text
☐ C:
☐ D:
☐ E:
```

支持多选。

------

## 模式 B：指定文件夹

提供：

```text
[浏览...]
```

允许用户选择任意文件夹。

------

## 模式切换

采用单选按钮：

```text
○ 扫描盘符
○ 扫描指定文件夹
```

两种模式互斥。

------

# 五、重复判定规则

采用严格三级判定。

## 第一层：文件大小

文件大小不同：

直接排除。

------

## 第二层：SHA-256

文件大小相同：

计算 SHA-256。

哈希不同：

直接排除。

------

## 第三层：逐字节终验

### 基准文件规则

同一 SHA256 分组内：

按文件路径字符串排序（OrdinalIgnoreCase）。

取排序后的第一个文件作为基准文件。

------

### 比对规则

其余文件：

仅与基准文件逐字节比较。

严禁：

```text
A-B
A-C
B-C
```

两两比较。

------

### 剔除规则

若文件与基准文件不一致：

从当前分组剔除。

------

### 空组规则

剔除后：

若当前组剩余文件数 < 2

则：

该组自动失效。

不得显示在结果列表中。

------

### 零字节文件

Length = 0

直接归为一个重复组。

无需哈希。

无需逐字节比对。

------

# 六、大文件与内存管理

## 哈希计算

采用流式读取。

缓冲区：

8KB

禁止：

```csharp
File.ReadAllBytes()
```

------

## 内存限制

允许存储：

- 路径
- 文件大小
- 修改时间
- SHA256

禁止存储：

- 文件二进制内容
- 大型 byte[]

------

# 七、黑名单规则

默认黑名单：

```text
C:\Windows
C:\Program Files
C:\Program Files (x86)
C:\ProgramData
C:\System Volume Information
C:\$Recycle.Bin
```

------

## 匹配规则

大小写不敏感。

必须保证目录边界。

例如：

匹配：

```text
C:\Windows
C:\Windows\System32
```

不匹配：

```text
C:\WindowsBackup
C:\Windows1
```

------

## 用户编辑

提供：

- 添加
- 删除
- 恢复默认

仅本次运行有效。

关闭程序后恢复默认。

------

# 八、扩展名过滤

输入框：

```text
.jpg,.png,.pdf
```

规则：

- 大小写不敏感
- 逗号分隔

为空：

扫描全部文件。

------

# 九、并发模式

提供：

```text
○ 单线程
○ 多线程
```

------

## 多线程要求

必须使用：

```csharp
ConcurrentDictionary
ConcurrentBag
```

并发度：

```csharp
Environment.ProcessorCount
```

固定。

用户不可修改。

------

# 十、取消扫描

提供：

```text
[开始扫描]
[取消扫描]
```

取消按钮：

默认禁用。

扫描开始后启用。

------

## 实现要求

使用：

```csharp
CancellationTokenSource
```

所有循环必须检查：

```csharp
token.IsCancellationRequested
```

------

## 取消行为

停止后续扫描。

保留当前已发现结果。

提示：

```text
扫描已取消
```

释放所有资源。

恢复 UI 状态。

------

# 十一、异常处理

必须捕获：

```text
UnauthorizedAccessException
PathTooLongException
IOException
DirectoryNotFoundException
SecurityException
OperationCanceledException
```

------

## 行为

记录日志。

继续扫描。

不得崩溃。

------

# 十二、符号链接处理

必须跳过：

- Junction
- Symbolic Link
- Mount Point

实现：

```csharp
AttributesToSkip =
FileAttributes.ReparsePoint
```

------

# 十三、长路径支持

必须使用：

```csharp
Directory.EnumerateFiles()
```

配合：

```csharp
EnumerationOptions
```

禁止：

```csharp
Directory.GetFiles()
```

------

## 启动检测

程序启动时检测：

```text
LongPathsEnabled
```

状态栏显示：

```text
长路径支持：已启用
```

或：

```text
长路径支持：未启用（超长路径将被跳过）
```

------

# 十四、进度显示

采用两阶段模式。

## 第一阶段

枚举文件。

进度条：

Marquee。

显示：

```text
正在枚举文件...
已发现 X 个
```

------

## 第二阶段

哈希与比较。

显示百分比：

```text
已处理 / 总文件数
```

------

# 十五、UI刷新节流

仅满足以下任一条件时允许刷新：

### 条件1

距离上次刷新：

> =100ms

### 条件2

新增处理文件：

> =100个

### 条件3

发生：

- 完成
- 取消
- 异常结束

------

## 强制最终刷新

完成

取消

异常

均必须强制刷新一次。

避免卡在：

```text
99%
```

------

# 十六、结果展示

使用：

- TreeView

或

- ListView

------

## 大数据要求

结果 >1000 条：

必须：

VirtualMode

或

分页加载。

------

## 排序规则

按：

```text
(文件数-1) × 文件大小
```

降序排序。

------

## 自动定位

扫描完成后：

自动展开：

可释放空间最大的组。

------

# 十七、状态栏

显示：

```text
总文件数
重复组数
重复文件数
可释放空间
长路径支持状态
```

------

# 十八、辅助选择功能

右键菜单：

```text
反选本组
保留最新
保留最旧
```

------

# 十九、删除规则

仅允许：

回收站删除。

------

## 安全校验

每组：

至少保留一个文件。

若用户全选：

禁止删除。

弹窗提示。

------

## 删除确认

删除前显示：

```text
文件数量
预计释放空间
```

用户确认后执行。

------

# 二十、CSV导出

编码：

UTF-8 with BOM

字段：

```text
GroupID
FilePath
FileSize(B)
ModifiedDate
SHA256
```

------

## GroupID

格式：

```text
{SHA256}_{FileSize}
```

仅用于：

恢复 UI 分组。

不是最终重复判定依据。

------

# 二十一、CSV导入

按：

GroupID

恢复分组。

------

## 文件校验

导入后立即：

```csharp
File.Exists()
```

检查。

------

## 状态列

显示：

```text
正常
不存在/已移动
```

------

## 无效组剔除

同组内：

状态为正常的文件数 < 2

则：

不显示该组。

------

## 删除时

自动跳过：

不存在文件。

记录日志。

------

## 排序

导入后：

仍按可释放空间降序排序。

------

# 二十二、项目结构

```text
DuplicateFileFinder

├─ DuplicateFileFinder.sln

├─ src
│  ├─ DuplicateFileFinder.Core
│  ├─ DuplicateFileFinder.Console
│  └─ DuplicateFileFinder.WinForms

├─ tests
│  ├─ DuplicateFileFinder.Tests
│  │
│  └─ TestDataGenerator
```

------

# 二十三、测试数据生成器

必须提供：

```text
tests/
└─ DuplicateFileFinder.Tests/
   └─ TestDataGenerator/
```

采用：

C# 控制台程序。

------

## 自动生成

```text
SameFiles
DifferentFiles
EmptyFiles
ChineseName
CommaName
LongPath
LargeFiles
BlackList
MissingFiles
```

不得依赖用户手工创建测试数据。

------

# 二十四、开发阶段

## 阶段0

架构设计

交付：

- 项目结构
- 接口定义
- DTO
- ASCII流程图
- ASCII界面图

要求：

可编译通过。

禁止业务实现。

------

## 阶段1

核心扫描引擎。

------

## 阶段2

并发与异常处理。

------

## 阶段3

进度回调与取消机制。

------

## 阶段4

完整 WinForms UI。

------

## 阶段5

删除功能与 CSV。

------

# 二十五、验收标准

必须满足：

- 正确识别重复文件
- 不误删
- 不物理删除
- 大文件不爆内存
- UI 不假死
- 可取消扫描
- CSV 可导入导出
- 长路径异常可处理
- 中文路径正常工作
- 逗号路径正常工作
- 结果排序正确
- 大量结果可流畅浏览

# 结束

|      |      |      |
| :--- | :--- | :--- |
|      |      |      |
|      |      |      |
|      |      |      |
|      |      |      |
|      |      |      |