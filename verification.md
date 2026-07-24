# 验证报告

- 日期：2026-07-24
- 执行者：Codex

## 结论

本次修改通过本地自动验证：Debug 测试 50/50 通过，默认 Debug 应用构建及带结构性回退的协议 v2 x64 Native 驱动构建均成功，`git diff --check` 未发现空白错误。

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
| 修复当前会话热键表定位失败 | 协议 v2 成功槽位位图、有限链表锚点匹配、OpenArk 风格 128 指针与 9 个 VK 样本回退、阶段诊断及对应测试 |
| 显示热键进程归属和来源 | `ConfigForm.cs` 六列表格、`UiConstructionTests.cs` |
| 驱动加载、卸载和状态提示 | `DriverServiceManager.cs`、配置页驱动控制区、服务管理测试 |
| 驱动可复现构建 | `QuickKeyTips.Driver.sln`、WDK NuGet 还原项目、x64 Native PE 检查 |
| 设置界面分页 | `ConfigForm.cs` 三个 `TabPage`、`UiConstructionTests.cs` |
| 文件导入与帮助关于菜单 | `ShortcutConfigManager.LoadSettingsFromFile`、菜单 UI 与导入测试 |
| 托盘勾选表示启用 | `MainForm.UpdateDisplayToggleMenu` |
| 搜寻开源类似工程 | `docs/open-source-research.md` |
| 本地自动验证 | `.codex/testing.md` |

## 未执行项

未接入 CI，也未委托人工验证。首版协议 v2 已在当前 Windows 11 23H2 Build 22631.7219 会话真实加载，确认 win32k 模块和 `.data` 节可访问，但 126 个成功占位未通过强匹配；新增 OpenArk 风格结构性回退版本未自动重新加载。驱动编译/链接、PE 属性、嵌入签名、协议请求与响应、成功槽位位图、阶段诊断、异常边界、降级依赖和 STA UI 构造均已本地自动验证。旧应用实例已退出，不生成 `artifacts`，默认 Debug 应用和驱动输出均已更新。
