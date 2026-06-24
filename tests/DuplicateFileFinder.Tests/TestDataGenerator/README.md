# TestDataGenerator

阶段1测试数据生成器。

运行方式：

```text
dotnet run --project tests\DuplicateFileFinder.Tests\TestDataGenerator\TestDataGenerator.csproj -- GeneratedData
```

自动创建以下测试数据目录：

- `SameFiles`
- `DifferentFiles`
- `EmptyFiles`
- `ChineseName`
- `CommaName`
- `LongPath`
- `LargeFiles`
- `BlackList`
- `MissingFiles`
