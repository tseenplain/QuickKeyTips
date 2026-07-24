# 验证报告

- 日期：2026-07-24
- 执行者：Codex

## 结论

本次 OpenArk 对照修改通过本地自动验证：恢复门控后的 Debug 测试 58/58 通过；默认 Debug 应用和含两个只读枚举 IOCTL 的 x64 Native 驱动均构建成功，驱动 `/W4 /WX` 为 0 警告、0 错误并重新签名。管理员实机测试已真实执行两个 IOCTL，并得到可审计的失败阶段。

## 验收映射

| 需求 | 证据 |
| --- | --- |
| 修复覆盖层、配置、多屏、轮询和 nullable 问题 | `OverlayForm.cs`、`ShortcutConfigManager.cs`、`ForegroundWindowTracker.cs`、Release 构建结果 |
| 修改主界面 UI 布局 | `ConfigForm.cs`、`UiConstructionTests.cs` |
| 改进配置管理 | `ShortcutConfigManager.cs`、`ShortcutConfigManagerTests.cs` |
| 自动获取和搜索本地进程 | `LocalProcessCatalog.cs`、`ProcessPickerForm.cs`、`LocalProcessCatalogTests.cs` |
| 左下角提示样式可配置 | `QuickKeyTipsSettings.cs`、`ConfigForm.cs`、`OverlayForm.cs`、配置管理测试 |
| 手动输入和按键录入可切换 | `ConfigForm.cs`、`ShortcutKeyFormatter.cs`、格式化测试 |
| 窗口、任务栏和托盘沿用启动图标 | `AppIconProvider.cs`、各窗体构造测试 |
| 提示背景可完全透明 | `QuickKeyTipsSettings.cs`、`ConfigForm.cs`、`OverlayForm.cs`、配置与 UI 测试 |
| 修复透明背景洋红杂色 | `OverlayForm.OverlayTextLabel`、`UiConstructionTests` 位图像素扫描 |
| 全局启停及可配置系统热键 | `GlobalHotkey.cs`、`MainForm.cs`、`GlobalHotkeyTests.cs` |
| 单进程启用或禁用显示 | `ConfigForm.cs` 显示列、`disabledProcesses` 配置往返与 UI 测试 |
| 获取常用系统全局快捷键占用 | `GlobalHotkeyScanner.cs`、候选组合测试、全局快捷键分页 |
| 自有驱动真实枚举与自动降级 | `QuickKeyTips.Driver/Driver.c`、`QuickKeyTipsDriverHotkeyEnumerator.cs`、协议解析测试 |
| 修复当前会话热键表定位失败 | 成功槽位优先候选、9 个 VK 样本、动态 VK 偏移发现、有限链表锚点及阶段诊断 |
| 完整复现 OpenArk 定位测试 | 独立兼容 IOCTL、原始占位 ID、实时 `.data`、固定 9 样本、管理员 TRX |
| 显示热键进程归属和来源 | `ConfigForm.cs` 六列表格、`UiConstructionTests.cs` |
| 驱动加载、卸载和状态提示 | `DriverServiceManager.cs`、配置页驱动控制区、服务管理测试 |
| 驱动可复现构建 | `QuickKeyTips.Driver.sln`、WDK NuGet 还原项目、x64 Native PE 检查 |
| 设置界面分页 | `ConfigForm.cs` 三个 `TabPage`、`UiConstructionTests.cs` |
| 文件导入与帮助关于菜单 | `ShortcutConfigManager.LoadSettingsFromFile`、菜单 UI 与导入测试 |
| 托盘勾选表示启用 | `MainForm.UpdateDisplayToggleMenu` |
| 搜寻开源类似工程 | `docs/open-source-research.md` |
| 本地自动验证 | `.codex/testing.md` |

## 实机结论与未执行项

未接入 CI，也未委托人工验证。Windows 11 23H2 Build 22631.7219 管理员实机测试中，OpenArk 兼容路径和增强路径都注册成功 126 个占位并找到 128 槽候选表；兼容路径的固定 `0x1C` VK 样本失败，增强路径的动态 VK 搜索也失败。因此已完整复现并排除“本项目额外校验导致 OpenArk 路径失效”，但尚未获得该 Build 的真实内部节点布局，当前仍会自动降级为常用组合键占用探测。默认 Debug 应用和驱动输出均已更新，不生成 `artifacts`。
