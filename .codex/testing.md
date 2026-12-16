# 测试记录

- 日期：2026-07-24
- 执行者：Codex
- 验证方式：仅本地自动执行

## 单元与冒烟测试

命令：

```text
dotnet test QuickKeyTips.sln --no-restore --configuration Debug
```

最终结果：

```text
失败: 0，通过: 69，已跳过: 0，总计: 69
```

覆盖范围：

1. 配置不存在时创建默认配置。
2. 保存和加载会规范化进程名，并支持大小写无关查询。
3. 损坏 JSON 会抛出明确异常且原文件内容保持不变。
4. `.exe` 扩展名只补全一次。
5. 配置中心和覆盖层可在 STA 线程构造，覆盖层包含非激活窗口样式。
6. 进程搜索可同时匹配进程名和窗口标题，并按进程名去重。
7. 真实本地进程枚举返回规范化且不重复的进程名。
8. 完整配置可保存并加载提示样式，旧版纯字典 JSON 使用默认样式。
9. 异常颜色和越界数值会规范化到有效范围。
10. 组合键、数字键、数字小键盘和 OEM 符号可格式化，单独修饰键不会被录入。
11. 配置窗体接受并返回样式，相关窗口均设置启动程序图标。
12. 透明背景配置可持久化，旧配置默认关闭，并可在覆盖层中启用后再次关闭。
13. 透明背景文字进行位图逐像素扫描，不允许出现透明色与文字色之外的抗锯齿混合杂色。
14. 全局开关热键支持组合键、数字键、数字小键盘和 OEM 键解析，拒绝无修饰键及重复修饰键。
15. 禁用进程和全局热键可完成 JSON 往返，旧配置及无效热键使用明确默认值。
16. 配置中心加载“显示”复选列、禁用进程状态和全局开关热键。
17. 常用全局热键候选覆盖 Ctrl、Alt、Shift、Win 及其组合，且不重复。
18. 指定 JSON 配置可导入并沿用进程名、热键和旧格式规范化。
19. 配置中心包含三个指定分页，以及“文件 → 导入配置”和“帮助 → 关于”。
20. 自有驱动协议响应可解析 Windows Build、标志、进程、64 位 HWND、修饰键、VK、ID、PID 和 TID。
21. Magic、协议版本、结构尺寸、精确响应长度和 1024 项上限均强制校验。
22. 自有驱动修饰键和虚拟键可格式化为与现有配置一致的快捷键文本。
23. 服务状态查询不改变系统状态；签名错误 577 和策略阻止 1275 返回可执行说明。
24. 设置页显示真实枚举所需的六个结果列，并可管理自有驱动加载状态。
25. 协议 v2 请求编码 Magic、版本、结构尺寸、占位 ID 基址及 128 位成功槽位位图，VK 128 正确映射到槽 0。
26. 定位失败可区分未找到 win32k 模块、未找到数据节和占位锚点不匹配，并包含实际 Windows Build。
27. 新增 128 槽候选指针表阶段诊断；强匹配失败后使用 9 个 VK 掩码样本执行 OpenArk 风格结构性回退。
28. 动态 VK 偏移标志可编码节点位移，并在界面中还原为实际十六进制字段偏移。
29. 动态偏移编码覆盖最大 224 字节位移，对应实际 VK 偏移 `0xFC`。
30. 单实例守卫覆盖首次获取、重复获取拒绝、释放后重获、重复释放和空名称边界。
31. 系统全局快捷键结果表支持六列升降序；PID/TID 按十进制、窗口句柄按十六进制比较，空数值和非法列参数也有测试覆盖。

## 自有驱动构建

命令：

```text
dotnet restore QuickKeyTips.Driver\QuickKeyTips.Driver.Wdk.csproj
MSBuild.exe QuickKeyTips.Driver.sln /t:Rebuild /p:Configuration=Debug /p:Platform=x64
```

结果：C 源码在 `/W4 /WX` 下通过，x64 Native Driver 链接成功；生成 `QuickKeyTips/bin/Debug/net8.0-windows/win-x64/QuickKeyTipsDrv.sys`。

PE 验证：Machine `8664 (x64)`、Subsystem `Native`、入口 `DriverEntry`，仅导入 `ntoskrnl.exe`。协议 v2 驱动已使用现有测试证书嵌入 SHA-256 签名；新增导入 `RtlFindExportedRoutineByName` 由 `ntoskrnl.exe` 提供。

## Debug 构建

命令：

```text
dotnet build QuickKeyTips.sln --no-restore --configuration Debug
```

结果：0 警告、0 错误；生成可执行文件 `QuickKeyTips/bin/Debug/net8.0-windows/win-x64/QuickKeyTips.exe`。

## Release 构建

命令：

```text
dotnet build QuickKeyTips.sln --no-restore --configuration Release
```

最终结果：0 警告、0 错误。

## 修复过的验证失败

- 第一次重构构建：43 个错误，原因是项目未启用隐式 using；补齐显式命名空间后解决。
- 第一次测试编译：`Assert.ThrowsExactly` 与 MSTest 3.6.4 不兼容；替换为 `Assert.ThrowsException` 后解决。
- 本次首次 Debug 测试：运行中的 `QuickKeyTips.exe` 锁定 Debug apphost；使用 `-p:SelfContained=false -p:UseAppHost=false` 绕开 EXE 输出后通过，未中断用户进程。
- 本次按用户新约定主动退出旧实例后直接构建默认 Debug 输出，不再生成 `artifacts/debug-bin`。
- 协议 v2 首次测试未执行：运行中的 `QuickKeyTips.exe` 锁定 Debug apphost；退出旧实例后解决。
- 协议版本异常测试原先把版本 `2` 写死；协议升级为 v2 后改用“当前版本 + 1”。
- 首次重建 v2 驱动时旧服务仍在运行并锁定 `.sys`；普通令牌停止服务被拒绝，经 UAC 正常停止后重建成功。
- 用户实测首版 v2 返回“126 个占位热键未匹配”；对照 OpenArk 原始源码后补充连续 128 指针与 9 个 VK 样本回退，并再次经 UAC 停止旧服务完成覆盖构建。
- 用户实测结构性回退返回“128 槽候选指针表存在但 VK 字段不匹配”；新增 0 至 64 字节动态位移搜索与偏移诊断。
- 动态偏移版本仍返回旧 VK 不匹配提示；结合 126/128 占位注册结果，确认实际表可能因两个未注册空槽被全非空条件跳过，改为先验证全部成功槽位并将搜索范围扩展至 224 字节。

## OpenArk 兼容路径验证

- 新增 OpenArk 占位请求编码、两个 IOCTL 固定值、兼容响应标志、双路径失败组合、成功模式和原算法阶段诊断测试。
- 恢复环境门控后的默认 Debug 测试：58/58 通过，0 跳过、0 失败。
- x64 驱动使用 MSVC v143、WDK 10.0.26100、`/W4 /WX` 原位重建：0 警告、0 错误。
- 新驱动已嵌入 SHA-256 测试签名并由 SCM 成功加载为 Running；`signtool /kp` 仍因本机自签名根不受通用内核信任提供程序信任而返回链不受信任。
- 管理员集成测试记录：`.codex/openark-integration.trx`。该测试按预期失败并保留完整诊断，证明 IOCTL 已执行而定位未成功：OpenArk 兼容路径与增强路径均注册 126 个占位并找到 128 槽候选表，固定/动态 VK 校验均失败。
- 最终驱动工程启用 MSVC `/utf-8` 后再次原位重建并签名；恢复集成测试环境门控后的解决方案测试为 58/58 通过，QuickKeyTipsDrv 最终状态为 Stopped。

## OpenArk 2026 会话状态路径验证

- 反汇编本机 `OpenArk64.exe` 及内嵌 2026-05-18 版驱动，确认新版通过 `win32ksgd.sys!SGDGetUserSessionState` 获取当前会话状态。
- 本机 `win32kfull.sys` 可执行节唯一匹配 `48 8B 94 D8 [disp32] 48 89 57 30`，解析得到热键表偏移 `0x31C0`。
- Build 22631 显式节点布局验证为 ThreadInfo `0x00`、WindowInfo `0x10`、Modifiers `0x20`、AdditionalModifiers `0x22`、VK `0x24`、ID `0x28`、Next `0x30`。
- 驱动 `/W4 /WX` 原位构建为 0 警告、0 错误；默认 Debug 解决方案测试 61/61 通过。
- 首次最终集成运行成功枚举 218 条，但测试把 128 个哈希槽误当作 VK 上限并在 `VirtualKey <= 0x7F` 断言失败；Windows VK 可到 `0xFF`，修正为字节范围后重新运行。
- 管理员集成测试最终通过：模式为 `OpenArkCompatible`，返回 217 条真实热键，并解析到 `explorer.exe`、`QQ.exe`、`Snipaste.exe` 等非零 PID；测试后驱动状态为 `Stopped`。原始 TRX 已在提交前作为可再生成测试产物清理，结果保留在本文件和验证报告中。

## 单实例启动验证

- `dotnet test QuickKeyTips.sln --no-restore --configuration Debug`：64/64 通过，0 跳过、0 失败。
- `dotnet build QuickKeyTips.sln --no-restore --configuration Debug`：0 警告、0 错误，默认 Debug 输出已更新。
- 自动化桌面冒烟测试启动两个真实 `QuickKeyTips.exe`：首实例持续运行，第二实例显示标题 `QuickKeyTips` 和正文“应用程序已启动”；关闭提示后首实例仍保持运行，测试随后只终止自身创建的进程。

## 系统全局快捷键排序验证

- 首次默认测试和禁用 apphost 重试均被用户正在运行的 `QuickKeyTips.exe`（PID 39112）锁定 EXE/DLL，未进入测试执行，也未终止该用户进程。
- 第三次使用项目内临时隔离输出执行 `dotnet test`：69/69 通过，0 跳过、0 失败；完成后清理隔离目录。
- 比较器测试覆盖快捷键/进程/来源文本、PID/TID 十进制数值、HWND 十六进制数值、缺失数值、升降方向和参数边界。
- UI 构造测试通过反射触发真实 `ListView.OnColumnClick`：第一次点击 PID 列设置升序，第二次点击同列切换为降序。
- 用户退出 PID 39112 后，先执行 `dotnet restore QuickKeyTips.sln` 恢复已清理的 NuGet 资产清单，再原位构建默认 Debug 解决方案：0 警告、0 错误。
- 默认 Debug 输出上的完整测试最终为 69/69 通过，0 跳过、0 失败；主程序成品保留在既有 `QuickKeyTips/bin/Debug/net8.0-windows/win-x64`。

## 运行中添加应用列表排序验证

- 新增 `ProcessListItemComparer`，覆盖进程名和窗口标题的忽略大小写文本排序、并列次级键、缺失列和构造参数边界。
- UI 构造测试通过反射触发真实 `ListView.OnColumnClick`：进程名首次升序、同列再次降序，切换到窗口标题恢复升序。
- 搜索/刷新重建列表后重新应用排序器，勾选状态仍由进程名集合保存。
- 默认 Debug 构建在用户退出 PID 247556 后完成：0 警告、0 错误，默认 apphost 已更新。
- 隔离输出先行测试和随后默认 Debug 输出测试均为 73/73 通过，0 跳过、0 失败；隔离临时目录已清理。

## 三个配置中心预期验证

- UI 构造测试注入已有 `ConfigForm` 引用并重复调用托盘配置入口，确认不会创建或处置第二个配置中心。
- UI 构造测试切换“按键录入/手动输入”，确认快捷键说明编辑控件分别关闭/恢复 `ShortcutsEnabled`，并分别保持单行/多行编辑行为。
- 驱动管理员重启路径通过默认 Debug 编译和调用链检查；未自动点击 UAC 确认，避免改变当前权限会话。
- 默认 Debug 构建：0 警告、0 错误；默认输出完整测试：73/73 通过，0 跳过、0 失败。

## Release x64 安装包验证

- `dotnet publish QuickKeyTips/QuickKeyTips.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true`：发布成功，主程序为 x64 PE。
- MSBuild BuildTools `QuickKeyTips.Driver.vcxproj /t:Rebuild /p:Configuration=Release /p:Platform=x64`：0 警告、0 错误，驱动为 x64 PE。
- IExpress 生成 `QuickKeyTips/bin/Release/net8.0-windows/win-x64/x64-setup.exe`，PE Machine `0x8664`，大小 53,211,136 字节。
- 通过扫描内嵌 `MSCF` CAB 并使用 `expand.exe` 解包，得到 4 个预期文件；4 个文件 SHA-256 与打包输入全部匹配。
- 未执行安装脚本，避免改变当前用户目录和启动额外程序；安装目标由脚本固定为 `%LOCALAPPDATA%\\QuickKeyTips`。
