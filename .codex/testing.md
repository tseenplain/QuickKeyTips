# 测试记录

- 日期：2026-07-23
- 执行者：Codex
- 验证方式：仅本地自动执行

## 单元与冒烟测试

命令：

```text
dotnet test QuickKeyTips.sln --no-restore --configuration Debug
```

最终结果：

```text
失败: 0，通过: 7，已跳过: 0，总计: 7
```

覆盖范围：

1. 配置不存在时创建默认配置。
2. 保存和加载会规范化进程名，并支持大小写无关查询。
3. 损坏 JSON 会抛出明确异常且原文件内容保持不变。
4. `.exe` 扩展名只补全一次。
5. 配置中心和覆盖层可在 STA 线程构造，覆盖层包含非激活窗口样式。
6. 进程搜索可同时匹配进程名和窗口标题，并按进程名去重。
7. 真实本地进程枚举返回规范化且不重复的进程名。

## Release 构建

命令：

```text
dotnet build QuickKeyTips.sln --no-restore --configuration Release
```

最终结果：0 警告、0 错误。

## 修复过的验证失败

- 第一次重构构建：43 个错误，原因是项目未启用隐式 using；补齐显式命名空间后解决。
- 第一次测试编译：`Assert.ThrowsExactly` 与 MSTest 3.6.4 不兼容；替换为 `Assert.ThrowsException` 后解决。
