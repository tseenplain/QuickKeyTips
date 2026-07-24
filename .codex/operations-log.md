# 操作日志

- 日期：2026-07-23
- 执行者：Codex

## 阶段 0：需求与上下文

- 使用 `sequential-thinking` 分析目标、边界、风险和验证方式。
- 使用 `rg`、`git diff`、`git status` 扫描源码、工程配置和当前工作树。
- `code-index`、`shrimp-task-manager` 未在当前会话提供，分别降级为 `rg` 与计划工具。

## 阶段 1：开源调研与规划

- Exa 与浏览器控制入口不可用，降级使用 GitHub 公共 API 和原始 README。
- 核实 Keyviz、Carnac、Microsoft PowerToys 的定位、许可证与通用交互模式。
- 形成配置存储、前台窗口检测、覆盖层和配置中心四部分改造方案。

## 阶段 2：实现

- 新增 `ShortcutConfigManager`，使用 AppData、大小写无关映射、规范化进程名和临时文件替换保存。
- 新增 `ForegroundWindowTracker`，封装 Win32 查询、活动显示器定位和进程资源释放。
- 重写 `OverlayForm`，增加非激活、工具窗口、鼠标穿透样式以及多屏长文本布局。
- 重写 `ConfigForm`，增加层次化布局、路径展示、增删、查找、多行编辑、重复项和空值校验。
- 重构 `MainForm` 的托盘菜单、配置加载、状态缓存、错误恢复和资源释放。
- 新增 MSTest 项目及配置、UI 构造测试。
- 更新 README 和开源调研文档。

## 阶段 3：验证与审查

- 初次重构构建发现显式 using 缺失，补齐后成功。
- 初次测试编译发现 MSTest 版本不支持 `ThrowsExactly`，改用 `ThrowsException`。
- 最终 Debug 测试：5/5 通过。
- 最终 Release 构建：0 警告、0 错误。

## 后续功能：透明背景

- 在 `OverlayStyleSettings` 增加 `TransparentBackground`，旧配置缺少该字段时默认关闭。
- 配置中心新增“透明背景”开关；开启时禁用背景色选择，并在预览区展示无背景效果。
- 覆盖层使用 WinForms 原生 `TransparencyKey` 隐藏背景且保留文字，关闭开关后恢复背景色。
- 扩展配置往返、旧配置默认值和 STA UI 构造测试，覆盖透明背景启用与关闭切换。
- 首次 Debug 测试因运行中的 QuickKeyTips 锁定 EXE 未进入测试；改用 `SelfContained=false`、`UseAppHost=false` 后 17/17 通过。
- Release 构建：0 警告、0 错误。

## 修复：透明背景文字杂色

- 根据截图定位为 `TransparencyKey` 色键与字体抗锯齿混合产生的洋红色残留像素。
- 新增覆盖层专用文字控件；仅在透明背景模式使用单色字形边缘，普通背景继续使用原渲染方式。
- UI 测试将透明提示绘制到位图并逐像素检查，确保像素只包含透明色或文字色。
- Debug 测试 17/17 通过；Release 构建 0 警告、0 错误。

## 后续功能：全局与单进程显示开关

- 新增 `GlobalHotkey`，使用 Windows `RegisterHotKey` 注册系统级开关热键，并使用 `MOD_NOREPEAT` 避免长按重复切换。
- 默认全局开关热键为 `Ctrl+Alt+Q`；配置中心可直接按组合键重新录入，托盘菜单同步显示全局启停状态。
- `MainForm` 接收 `WM_HOTKEY` 消息切换全局提示；暂停时立即隐藏覆盖层，恢复后重新检测活动进程。
- 配置表新增“显示”复选列，禁用进程写入 `disabledProcesses`，保留原快捷键说明以便随时恢复。
- 配置管理器规范化禁用进程和热键，旧配置默认所有进程启用并使用默认全局热键。
- 新增全局热键解析、无效值回退、设置往返和 UI 列状态测试；Debug 测试 28/28 通过。
- 运行中的旧 Debug EXE 保持不变；完整自包含 Debug 构建输出到 `artifacts/debug-bin/Debug/net8.0-windows/win-x64`，0 警告、0 错误。
- 使用 `git diff --check` 和关键旧实现检索执行提交前审查。

## 后续功能：本地进程发现与搜索

- 新增 `LocalProcessCatalog`，自动枚举、释放、规范化并去重本机运行进程。
- 新增 `ProcessPickerForm`，支持按进程名或窗口标题搜索、刷新和多选。
- 配置中心加入“从运行中选择”，自动跳过已有配置并定位到说明输入框。
- 新增真实进程枚举和搜索去重测试；最终测试扩展为 7/7 通过。

## 后续功能：提示样式、按键录入与统一图标

- 使用 `sequential-thinking` 复核样式持久化、快捷键捕获、图标生命周期和旧配置兼容边界。
- 新增完整设置模型，将快捷键和左下角提示的背景色、文字色、字号、透明度、最大宽度、屏幕边距统一持久化。
- 配置中心增加样式实时预览，以及“手动输入 / 按键录入”切换；录入的组合键追加到原说明，保留既有内容。
- 从启动 EXE 提取共享图标，应用到主窗体、配置窗体、进程选择窗体、覆盖层、任务栏和托盘。
- 配置管理器兼容旧版纯字典 JSON，并在新格式中继续使用规范化与原子保存。
- 新增样式往返、旧格式兼容、边界规范化、组合键格式化和窗口图标测试；最终测试扩展为 17/17 通过。
- 最终 Release 构建：0 警告、0 错误。

## 后续功能：分页设置、菜单与系统热键扫描

- 按用户新约定退出运行于 `artifacts/debug-bin` 的旧实例，并删除整个替代构建目录；后续恢复默认 `bin/Debug` 输出。
- 配置中心重构为“全局快捷键”“快捷键显示”“快捷键样式”三个分页，避免全局控制、进程列表和视觉样式混排。
- 新增菜单栏：“文件”提供导入配置、打开配置目录、保存和关闭；“帮助”提供关于信息。
- 配置导入复用 `ShortcutConfigManager` 的规范化与旧格式兼容，只更新编辑态，用户点击保存后才写入当前配置。
- 新增常用系统全局热键占用扫描；因 Windows 无枚举 API，通过临时注册探测 Ctrl/Alt/Shift/Win 组合并列出不可用项。
- 托盘菜单“启用快捷键提示”的勾选状态改为与实际显示启用状态一致。
- 新增候选组合、Win 热键、导入配置、分页和菜单结构测试；最终 Debug 测试 31/31 通过。
- 默认 Debug 构建输出 `QuickKeyTips/bin/Debug/net8.0-windows/win-x64/QuickKeyTips.exe`，0 警告、0 错误。

## 完善：参考 OpenArk 获取系统全局热键

- 当前会话未提供 `sequential-thinking`、`shrimp-task-manager`、`code-index`、Exa 和浏览器控制工具；分别降级为显式分析、计划工具、`rg` 与 GitHub 公共 API / Raw 源码，并保留原因记录。
- 研究用户指定的 `tseenplain/OpenArk` 及其上游实现，确认其通过 OpenArkDrv 扫描 `win32k(full).sys` 内部热键表，而非公开 Win32 枚举 API。
- 核对 `HOTKEY_ITEM` 的 pack(1) 96 字节布局、`IOCTL_ARK_HOTKEY`、枚举操作和 Alt 占位热键定位流程。
- 新增可选 OpenArkDrv 兼容读取器：仅连接已加载驱动并执行枚举，不安装、启动、停止或捆绑驱动；校验响应大小、数量和截断数据，并始终注销占位热键。
- 重构扫描结果为真实枚举 / 注册探测两种模式；无驱动、拒绝访问或协议异常时自动降级，界面准确显示来源和能力边界。
- 设置页新增进程、PID、TID、窗口句柄、获取方式列；真实枚举结果去重排序，降级结果明确无法确定占用进程。
- 新增 OpenArk 响应解析、组合键格式化、异常边界和 UI 列测试；首次 Debug 测试 37/37 通过。

## 后续功能：自有内核热键枚举驱动

- 将 OpenArk 运行时兼容层替换为 `QuickKeyTipsDrv` 自有协议；OpenArk 只保留为机制研究来源，不再连接 `\\.\OpenArkDrv`。
- 新增独立 x64 WDM 驱动工程、共享协议头和 `IOCTL_QKT_ENUM_HOTKEYS`；输出带 Magic、版本、结构尺寸、Windows Build、数量和标志。
- 驱动在当前会话中定位 `win32k(full)` 数据段，通过完整占位指针序列和 12 个 VK 采样节点验证表地址；所有虚拟读取使用 `MmCopyMemory`，节点和输出均设上限。
- 驱动仅返回修饰键、VK、ID、PID/TID、64 位 HWND 和进程短名，不暴露内核地址，不提供删除或任意内存读写操作。
- 新增 SCM 服务管理器与设置页“加载自有驱动 / 卸载自有驱动”状态栏；驱动缺失、权限、签名、策略阻止或布局不兼容时自动降级。
- 系统级 WDK 安装因当前令牌未提升三次失败后停止；改用微软 `Microsoft.Windows.WDK.x64` NuGet 包和 MSVC v143 直接内核链接，无需机器级 WDK 注册。
- 驱动实际构建为 x64 Native PE，入口 `DriverEntry`，导入表仅包含 `ntoskrnl.exe`；编译期断言验证协议头 24 字节、条目 92 字节和内部节点偏移。
- 创建当前用户非导出测试证书并成功嵌入 SHA-256 签名；机器级根证书信任与 Windows 测试模式尚未启用，因此未实际加载驱动。
- Debug 驱动构建成功；本地 .NET 测试扩展为 44/44 通过。
- 最终退出旧实例后重新还原 WDK NuGet 工具、以 `/W4 /WX` 重建驱动并重新签名；PE 检查为 x64 Native、入口 `DriverEntry`、仅导入 `ntoskrnl.exe`。`signtool /pa` 仅因测试根证书不受机器信任返回失败。
- 最终 Debug 测试 44/44 通过，应用构建 0 警告、0 错误，审计 JSON 可解析，`git diff --check` 通过，未发现运行中的 QuickKeyTips 实例；已清理 `.codex` 下临时补丁和 WDK 下载/解包副本。
