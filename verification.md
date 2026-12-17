# 验证报告

- 日期：2026-08-14
- 执行者：Codex

## 2026-12-17 提示位置和配置操作验证（Codex）

- 最大宽度与屏幕边距支持滑块和数值双向联动。预览和实际提示使用同一规则选择所在显示器的四个角落，旧配置默认左下角。
- 模态配置中心测试验证保存和取消后窗口保持打开，取消恢复上一次保存，导出 JSON 可回读且只包含已保存设置。
- 本地 x64 Debug 构建与 78 项自动测试通过。

## 2026-12-17 提示抗锯齿与字体选择验证（Codex）

- 预览与桌面提示共用预乘 Alpha 位图绘制。桌面由 Windows 分层窗口合成，保留文字、键帽和圆角的半透明边缘。
- 样式页提供已安装字体选择。配置保存和导入后沿用所选字体，其他电脑没有对应字体时使用系统字体绘制。
- 字体下拉框获得焦点且列表关闭时，滚轮可切换字体。自动测试验证了失焦时字体不变、聚焦时正反向切换及设置同步。
- 77 项本地测试通过。验证了两种样式的透明像素、抗锯齿像素、分层窗口位置和尺寸，以及字体回读、导入和缺失时的回退。

## 2026-12-16 快捷键提示样式验证（Codex）

- 「快捷键样式」新增「紧凑样式」和「键帽样式」。没有样式类型字段的旧配置使用紧凑样式。
- 预览与桌面提示共用内容测量和绘制。两者按各自工作区尺寸计算位置，并用同一组字号、颜色、最大宽度和不透明度设置。
- 本地测试覆盖样式保存与导入、选择器切换、两种桌面提示布局以及透明边缘。x64 Debug 重新构建，77 项测试通过。

## 2026-12-16 提示开关热键验证（Codex）

- 提示开关用一个控件绘制键帽和录入提示。鼠标点击或键盘激活进入录入，完成、按 Esc 或移出焦点后返回键帽显示。
- STA UI 测试覆盖进入录入、忽略不带修饰键的按键、取消、录入有效组合和失焦退出。主窗体测试覆盖新绑定写入、旧绑定释放以及新热键消息对托盘开关状态的切换。
- x64 Debug 已重新构建，77 项本地测试通过。

## 2026-12-16 AntdUI 界面复核（Codex）

- 依据实际运行截图调整页签图标和间距、应用行双行信息、编辑区高度，以及全局热键页的紧凑状态标签和按键胶囊。
- 样式页预览使用圆角桌面、键帽和说明列。透明模式按配置显示文字颜色，深色文字采用较亮的预览底图。
- Windows x64 Debug 已重新构建，77 项本地测试通过。

## 2026-12-16 AntdUI 配置中心验证（Codex）

- 三个设置页使用 AntdUI 2.4.24。全局页提供可排序的热键表，应用页采用列表和编辑器双栏，样式页同步选色、透明开关、数值和预览。
- 本地 UI 测试覆盖驱动结果的数据绑定和 PID 数值排序、切换应用保留编辑、按键捕获、多行文本、应用启停、样式导入以及滑块和预览联动。
- Windows x64 Debug 完成编译，77 项本地自动测试通过。三页均已实际渲染检查，驱动真实枚举未纳入本次验证。
- 独立启动路径为 `QuickKeyTips/bin/antd/bin/QuickKeyTips/debug_win-x64/QuickKeyTips.exe`，使用本机 .NET 8 Windows 桌面运行时。

## 2026-12-16 快捷键样式页试改（Codex）

- 快捷键样式页使用双栏布局，左侧配置外观、大小和位置，右侧在模拟桌面内实时显示提示。
- WinForms STA 测试验证配置导入后正确更新所有样式控件，屏幕边距改变提示位置，透明背景移除填充并禁用背景色控件。
- `dev` 分支在独立目录执行本地 Windows x64 Debug 构建与测试，77 项通过。试用版使用本机 .NET 8 Windows 桌面运行时。

## 2026-12-16 修复验证（Codex）

- 配置文件损坏时，应用仍能创建托盘窗口并保留原文件。重复加载失败时继续使用当前设置。
- 新热键被占用时保留旧绑定和已保存配置。配置写入失败时释放已注册的新绑定。已验证失败后重新保存可以切换热键。
- 全局热键查询在后台执行。并发扫描请求完成后返回结果，配置窗体在界面线程更新列表。
- Windows x64 Debug 构建通过，0 个警告、0 个错误。使用本机 .NET 8 Windows 桌面运行时，MSTest 共通过 77 项。此次未进行驱动实机集成测试。
- 已核实启动文件 `QuickKeyTips/bin/Debug/net8.0-windows/win-x64/QuickKeyTips.exe` 及同目录的应用 DLL 和运行时配置。

## 结论

当前累计修改通过本地自动验证：本轮三个配置中心预期已实现；默认 Debug 解决方案原位构建成功，0 警告、0 错误；完整测试 73/73 通过。配置中心重复打开保护、键盘录入快捷键屏蔽和既有排序功能均已通过 UI/单元测试；Release x64 单文件安装包已生成并完成内嵌文件校验。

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
| 配置中心重复打开保护 | `MainForm.cs` 活动 `ConfigForm` 引用、`UiConstructionTests.cs` 重入调用测试 |
| 驱动管理员重启提示 | `ConfigForm.cs`、`DriverServiceManager.cs`、`Program.cs` UAC 重启与旧 PID 等待链路 |
| 键盘录入屏蔽表格快捷键 | `ConfigForm.cs` 编辑控件配置、`UiConstructionTests.cs` 模式切换断言 |
| Release x64 安装包 | `QuickKeyTips/bin/Release/net8.0-windows/win-x64/x64-setup.exe`；IExpress 内嵌 CAB 解包和 SHA-256 校验 |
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

未接入 CI，也未委托人工验证。通过反汇编本机 OpenArk 2026，确认其新版路径调用 `win32ksgd.sys!SGDGetUserSessionState`，并从 `win32kfull.sys` 指令特征取得本机会话热键表偏移 `0x31C0`。Windows 11 23H2 Build 22631.7219 管理员集成测试已使用 OpenArk 兼容模式返回 217 条真实热键，并解析到多个非零 PID 与进程名。单实例冒烟测试读取到第二进程提示“应用程序已启动”，且首实例保持运行。三个配置中心预期通过默认 Debug 构建和 73 项自动测试；UAC“确定”分支未在自动测试中实际触发，仅完成调用链和编译验证，不生成 `artifacts`。
