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

## 修复：Windows 11 23H2 热键表定位失败

- 在 Windows 11 23H2 Build 22631.7219 上确认 `QuickKeyTipsDrv` 服务处于 Running，IOCTL 返回错误 1168；故障位于驱动表定位，不是签名、加载或设备权限。
- 发现旧算法忽略部分 `RegisterHotKey` 失败，却仍要求连续 128 个槽全部为内核指针；同时只检查链表头，无法识别同一 VK 链中后续的占位节点。
- 协议升级为 v2：用户态传入实际成功槽位的 128 位位图、占位 ID 基址和修饰键；驱动要求至少 12 个锚点，只验证成功槽位并沿每条链最多读取 256 个节点。
- 响应新增模块已找到、数据节已找到阶段标志；界面可区分模块、数据节与占位锚点失败，并显示实际 Windows Build。
- 用户态测试最终 49/49 通过；v2 驱动在 `/W4 /WX` 下重建成功，PE 仍为 x64 Native、入口 `DriverEntry`、仅导入 `ntoskrnl.exe`，并重新嵌入 SHA-256 测试签名。
- 普通令牌无法停止正在运行的旧驱动，经用户确认 UAC 后正常停止服务并覆盖原 Debug `.sys`；新版驱动未自动重新加载。
- 用户实测首版协议 v2：126 个占位热键注册成功，驱动已找到 win32k 数据节，但强匹配未找到内部表；由此排除模块枚举、会话映射和 PE 数据节读取失败。
- 浏览器技能所需运行时入口未提供，降级为 GitHub Raw 只读获取用户指定 OpenArk 源码；确认原算法要求连续 128 个内核指针，并以槽 5 至 45 的 9 个节点执行 `vk & 0x7F` 校验。
- 保留协议 v2 强匹配作为首选，增加 OpenArk 风格结构性回退；定位阶段新增 128 槽候选表标志，若仍失败可区分“没有指针表”和“节点 VK 偏移变化”。
- 结构性回退版本本地测试 50/50 通过，驱动 `/W4 /WX` 重建并重新签名成功；服务保持 Stopped，未自动加载新内核代码。
- 用户实测结构性回退已找到连续 128 槽候选指针表，但 9 个样本在旧 VK 偏移 `0x1C` 不匹配，确认 Build 22631 节点字段布局发生变化。
- 新增 0 至 64 字节、4 字节对齐的动态节点位移搜索；9 个 VK 样本一致后再要求至少 12 个占位 ID 头节点一致，并将发现的实际 VK 偏移编码到响应诊断。
- 动态偏移版本测试 51/51 通过，驱动 `/W4 /WX` 重建并重新签名成功；服务保持 Stopped，等待实机验证。
- 动态偏移版本实机仍报告全非空候选的旧 VK 偏移不匹配；结合 126 个成功占位，识别出真正的表可能因两个未注册槽为空而从未进入结构验证。
- 将9个 VK 样本与动态偏移搜索移到“所有实际成功槽位均为内核指针”的候选分支，不再要求两个未注册槽非空；动态位移范围由64扩展至224字节。
- 成功槽位候选版本测试 52/52 通过，驱动 `/W4 /WX` 重建并重新签名成功；服务保持 Stopped，等待实机验证。

## 完整复现 OpenArk 同机测试

- 当前会话没有 `sequential-thinking`、`shrimp-task-manager`、`code-index` 和 Exa；按降级约定使用显式分析、计划记录、`rg`、GitHub Raw 源码、MSVC `/W4 /WX` 与本地测试证据。
- 逐行复核 OpenArk `ops-hotkey.cpp`：Windows 10 选择 `win32kfull.sys` 的精确 `.data` 节，实时扫描连续 128 个大于 `MmSystemRangeStart` 的指针，以槽 5、10、15、20、25、30、35、40、45 的 `vk & 0x7F` 作为唯一表验证。
- 新增 `IOCTL_QKT_ENUM_HOTKEYS_OPENARK`、响应兼容标志和 `0x99887766` 占位 ID；兼容路径固定使用 48 字节节点与 VK 偏移 `0x1C`，保留 SEH、输出上限和安全进程引用。
- 用户态改为先运行 OpenArk 兼容路径、再运行增强路径；失败信息分别标注路径、Windows Build 和实际占位注册数量，并公开最终成功模式供诊断。
- 首轮构建被正在运行的应用和驱动锁定；退出应用、经 UAC 停止服务后，应用测试 57/57 通过，驱动 `/W4 /WX` 原位重建为 0 警告、0 错误并使用现有 SHA-256 测试证书签名。
- 经用户明确接受内核测试风险后加载新驱动，SCM 状态为 Running；普通测试宿主访问设备被拒绝，经 UAC 提升后完成真实 IOCTL 测试。
- 实机 TRX 结果：Build 22631，两条路径各注册成功 126 个占位热键，均找到 128 槽候选表；OpenArk 固定 9 样本在 `0x1C` 失败，增强动态 VK 搜索也失败。
- 结论：本项目快照、对齐、占位 ID 和链表校验不是 OpenArk 差异的根因；用户指定的 OpenArk 当前源码没有能适配本机会话布局的隐藏定位步骤。
- 最终审查发现驱动 C 源加入中文注释后受系统代码页 936 误解析；在既有 MSVC 工程中启用 `/utf-8` 后重新构建并签名，最终驱动 0 警告、0 错误，服务保持 Stopped。

## 修复：移植 OpenArk 2026 会话状态定位路径

- 当前会话没有 `sequential-thinking`、`shrimp-task-manager`、`code-index` 和 Exa；继续使用显式分析、计划记录、`rg`、本地反汇编与自动测试完成降级流程。
- 分析用户已启动的 `OpenArk64.exe` 及其 2026-05-18 内嵌驱动，确认新版不再只依赖公开旧源码的 `.data` 固定偏移路径。
- 确认新版调用 `win32ksgd.sys!SGDGetUserSessionState`，并扫描 `win32kfull.sys` 可执行节中的 `48 8B 94 D8 [disp32] 48 89 57 30` 指令特征；本机唯一匹配的会话热键表偏移为 `0x31C0`。
- 确认 Build 22631 节点布局为 ThreadInfo `0x00`、WindowInfo `0x10`、Modifiers `0x20`、AdditionalModifiers `0x22`、VK `0x24`、ID `0x28`、Next `0x30`；修正此前把旧节点整体后移 8 字节的错误假设。
- 自有驱动新增会话导出解析、可执行节特征扫描、显式 Windows 11 节点读取和分阶段诊断；OpenArk 兼容入口在旧路径失败后使用 2026 新路径，增强入口优先使用新路径。
- 驱动 `/W4 /WX` 原位构建 0 警告、0 错误，使用现有测试证书重新签名；默认 Debug 应用构建 0 警告、0 错误，完整测试 61/61 通过。
- 首次最终集成运行已成功枚举，但测试错误地把 128 个哈希槽当作 VK 最大值；真实结果包含 F18（VK `0x81`），将断言修正为 Windows VK 的字节范围。
- 管理员实机集成测试最终通过：OpenArk 兼容模式返回 217 条真实热键，并解析到多个非零 PID 与进程名；测试后 `QuickKeyTipsDrv` 已确认停止。
- Git 提交前清理 `.vs`、各项目 `obj`、测试 `bin`、旧 Release 输出和未跟踪诊断文件，约释放 188 MB；保留默认 `QuickKeyTips/bin/Debug` 成品、测试证书及已跟踪审计记录。

## 功能：限制应用单实例运行

- 当前会话没有 `sequential-thinking`、`shrimp-task-manager` 和 `code-index`；按降级约定使用显式分析、计划工具、`rg` 和本地自动验证。
- 核对 `Program.Main`、`GlobalHotkey` 生命周期、窗体 `Dispose` 及现有 `MessageBox` 风格，选择官方 `System.Threading.Mutex` 作为进程间互斥机制。
- 新增 `SingleInstanceGuard`，首实例持有 `Global\\QuickKeyTips.SingleInstance` 到应用消息循环结束；后续实例显示“应用程序已启动”并在创建 `MainForm` 前退出。
- 新增首次获取、重复拒绝、释放后重获、重复释放和空名称测试；完整 Debug 测试 64/64 通过，默认 Debug 构建 0 警告、0 错误。
- 自动化桌面冒烟测试启动两个真实 EXE，读取到第二实例标题 `QuickKeyTips`、正文“应用程序已启动”，关闭提示后首实例仍存活；测试只终止自身创建的两个进程。

## 功能：系统全局快捷键结果排序

- 复核 `ConfigForm` 列表创建、扫描填充、`GlobalHotkeyScanner` 默认排序及 UI 构造测试；发现表头被显式设置为 `Nonclickable`，且没有 `ListViewItemSorter`。
- 新增六列比较器：快捷键、进程、来源按忽略大小写文本比较；PID/TID 按十进制无符号数值；窗口句柄去除 `0x` 后按十六进制无符号数值比较。
- 列标题首次点击升序、同列再次点击降序，切换列时恢复升序；扫描刷新后重新应用当前列和方向。
- 新增 5 项比较器测试，并增强 UI 构造测试以触发真实列点击事件；隔离输出下完整 Debug 测试 69/69 通过。
- 默认输出测试两次被用户运行中的 PID 39112 锁定 EXE/DLL，均未进入测试执行；第三次使用 `.codex/sort-test-bin` 隔离输出成功，未终止用户进程，临时目录在验证后清理。
- 用户退出 PID 39112 后恢复默认构建；因此前清理 `obj`，首次 `--no-restore` 仅报告缺少 `project.assets.json`，执行标准 `dotnet restore` 后原位构建成功，0 警告、0 错误。
- 默认 Debug 输出完整测试 69/69 通过；JSON 解析、`git diff --check` 和测试进程残留检查均通过，未生成 `artifacts`。

## 功能：运行中添加应用列表排序

- 复核 `ProcessPickerForm` 的进程名/窗口标题 ListView、搜索刷新流程和勾选状态保存逻辑；发现表头不可点击且没有排序器。
- 新增两列文本比较器，首次点击升序、同列重复点击降序、切换列恢复升序；`RefreshList` 重建项目后重新应用当前排序。
- 新增比较器单元测试和 UI 列点击测试；隔离输出完整测试 73/73 通过。
- 默认 Debug 构建首次被用户运行中的 PID 247556 锁定 apphost，未终止用户进程；改用隔离输出完成测试。
- 用户退出 PID 247556 后，默认 Debug 原位构建成功，0 警告、0 错误；默认输出完整测试 73/73 通过，隔离目录已清理，未生成 artifacts。

## 功能：完成三个配置中心预期

- 复核 `MainForm.EditConfig_Click`、`ConfigForm.LoadDriver_Click`、`DriverServiceManager` 和 `Grid_EditingControlShowing`；确认三个缺口分别是模态消息循环重入、管理员失败只显示文本、编辑控件保留内置快捷键。
- `MainForm` 新增活动 `ConfigForm` 引用；重复托盘双击会恢复、激活并置顶已有窗口，关闭后引用在 `finally` 中清除。
- `DriverServiceManager` 新增 UAC `runas` 重启入口；新实例通过 `--wait-for-process PID` 等待旧实例退出后再获取全局单实例锁；用户取消 UAC 时保留当前进程。
- 按键录入模式下，快捷键说明编辑控件设置 `ShortcutsEnabled=false`；切换手动输入恢复内置快捷键和多行编辑行为。
- 新增 UI 回归断言；默认 Debug 构建 0 警告、0 错误，完整测试 73/73 通过。真实 UAC 确认流程未自动触发，避免改变当前权限会话。

## 构建：Release x64 安装包

- 复核仓库没有现成 WiX/Inno Setup 工程，使用 Windows 自带 IExpress 生成单文件自解压安装包；未生成 `artifacts` 目录。
- `dotnet publish` 以 `Release`、`win-x64`、自包含和单文件选项发布主程序；MSVC BuildTools 以 `Release|x64` 重建 `QuickKeyTipsDrv.sys`，均无警告和错误。
- 安装包内置 `QuickKeyTips.exe`、`QuickKeyTipsDrv.sys`、`QuickKeyTipsDriverTest.cer` 和 `install.cmd`，安装脚本写入当前用户 `%LOCALAPPDATA%\\QuickKeyTips` 后启动程序，不自动安装测试证书或启用测试模式。
- 生成 `QuickKeyTips/bin/Release/net8.0-windows/win-x64/x64-setup.exe`；PE Machine 为 `0x8664`，文件大小 53,211,136 字节。
- 从安装包内嵌 CAB 解出 4 个文件并逐一比对 SHA-256，全部一致；验证未执行安装脚本，临时打包目录随后清理。
