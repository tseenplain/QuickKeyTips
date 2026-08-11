# 验证报告

- 日期：2026-08-10
- 执行者：Codex

## 结论

当前累计修改通过本地自动验证：默认 Debug 解决方案原位构建成功，0 警告、0 错误；完整测试 73/73 通过。既有 x64 Native 驱动和系统全局快捷键排序均已验证，运行中应用的进程名/窗口标题排序也已通过自动测试。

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
| 系统全局快捷键结果排序 | `ConfigForm.cs`、`GlobalHotkeyListItemComparer.cs`、比较器测试和 UI 列点击测试 |
| 运行中添加应用列表排序 | `ProcessPickerForm.cs`、`ProcessListItemComparer.cs`、比较器测试和 UI 列点击测试 |
| 自有驱动真实枚举与自动降级 | `QuickKeyTips.Driver/Driver.c`、`QuickKeyTipsDriverHotkeyEnumerator.cs`、协议解析测试 |
| 修复当前会话热键表定位失败 | `SGDGetUserSessionState`、`HKInsertHashElement` 指令特征、Build 22631 显式节点布局、有限链表锚点及阶段诊断 |
| 完整复现 OpenArk 定位测试 | 旧版数据节路径、OpenArk 2026 会话状态路径、独立兼容 IOCTL、管理员通过 TRX |
| 显示热键进程归属和来源 | `ConfigForm.cs` 六列表格、`UiConstructionTests.cs` |
| 驱动加载、卸载和状态提示 | `DriverServiceManager.cs`、配置页驱动控制区、服务管理测试 |
| 驱动可复现构建 | `QuickKeyTips.Driver.sln`、WDK NuGet 还原项目、x64 Native PE 检查 |
| 设置界面分页 | `ConfigForm.cs` 三个 `TabPage`、`UiConstructionTests.cs` |
| 文件导入与帮助关于菜单 | `ShortcutConfigManager.LoadSettingsFromFile`、菜单 UI 与导入测试 |
| 托盘勾选表示启用 | `MainForm.UpdateDisplayToggleMenu` |
| 仅允许一个应用进程 | `Program.cs`、`SingleInstanceGuard.cs`、`SingleInstanceGuardTests.cs`、真实双进程冒烟测试 |
| 搜寻开源类似工程 | `docs/open-source-research.md` |
| 本地自动验证 | `.codex/testing.md` |

## 实机结论与未执行项

未接入 CI，也未委托人工验证。通过反汇编本机 OpenArk 2026，确认其新版路径调用 `win32ksgd.sys!SGDGetUserSessionState`，并从 `win32kfull.sys` 指令特征取得本机会话热键表偏移 `0x31C0`。Windows 11 23H2 Build 22631.7219 管理员集成测试已使用 OpenArk 兼容模式返回 217 条真实热键，并解析到多个非零 PID 与进程名。单实例冒烟测试读取到第二进程提示“应用程序已启动”，且首进程保持运行。排序测试确认全局快捷键数值/文本列以及运行中应用的进程名/窗口标题列均按正确类型比较；默认 Debug 文件已在用户退出 PID 247556 后原位更新，不生成 `artifacts`。
