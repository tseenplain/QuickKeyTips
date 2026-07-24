# QuickKeyTips 自有热键枚举驱动

- 日期：2026-07-24
- 执行者：Codex

`QuickKeyTipsDrv.sys` 是 x64 WDM 只读驱动。应用短暂注册 Alt 占位热键，并通过协议 v2 把实际注册成功的槽位位图传给驱动。驱动优先调用 `win32ksgd.sys!SGDGetUserSessionState` 获取当前会话状态，并从 `win32kfull.sys` 的 `HKInsertHashElement` 指令特征解析热键表偏移；旧版系统再回退到数据节扫描。版本化 IOCTL 返回快捷键、PID、TID、64 位 HWND 和进程短名。

驱动提供两个只读枚举入口：`IOCTL_QKT_ENUM_HOTKEYS_OPENARK` 先复现 OpenArk 旧版数据节判据，再使用 OpenArk 2026 的会话状态路径；`IOCTL_QKT_ENUM_HOTKEYS` 优先使用会话状态路径，并保留成功槽位、链表锚点和动态偏移回退。两者都不提供任意内存读写、热键删除或其他内核修改功能。应用先执行 OpenArk 兼容路径，再执行增强路径；都失败时分别显示定位阶段并自动降级为 `RegisterHotKey` 占用探测。

## 构建

依赖 Visual Studio 2022 C++ Build Tools。WDK 与 Windows SDK 从微软官方 NuGet 包还原，不要求在系统中安装 WDK：

```text
dotnet restore QuickKeyTips.Driver\QuickKeyTips.Driver.Wdk.csproj
MSBuild.exe QuickKeyTips.Driver.sln /t:Rebuild /p:Configuration=Debug /p:Platform=x64
```

生成文件直接写入：

```text
QuickKeyTips\bin\Debug\net8.0-windows\win-x64\QuickKeyTipsDrv.sys
```

## 测试签名

在 PowerShell 中创建当前用户代码签名证书并签名：

```powershell
$cert = New-SelfSignedCertificate `
  -Type CodeSigningCert `
  -Subject "CN=QuickKeyTips Driver Test" `
  -CertStoreLocation Cert:\CurrentUser\My `
  -HashAlgorithm SHA256 `
  -KeyLength 3072 `
  -KeyExportPolicy NonExportable `
  -NotAfter (Get-Date).AddYears(3)

Export-Certificate `
  -Cert $cert `
  -FilePath QuickKeyTipsDriverTest.cer

signtool.exe sign /v /fd SHA256 /sha1 $cert.Thumbprint /s My QuickKeyTipsDrv.sys
```

每次重新构建 `.sys` 后都需要重新签名。

## 允许测试驱动

以下操作需要管理员权限，并会改变本机驱动信任/启动配置。仅在专用测试机器上执行：

```text
certutil.exe -addstore Root QuickKeyTipsDriverTest.cer
certutil.exe -addstore TrustedPublisher QuickKeyTipsDriverTest.cer
bcdedit.exe /set testsigning on
```

重启 Windows 后，以管理员身份运行 QuickKeyTips，在“全局快捷键”页点击“加载自有驱动”。完成后可点击“卸载自有驱动”。如需关闭测试模式：

```text
bcdedit.exe /set testsigning off
```

再次重启后生效。Secure Boot、内存完整性或组织安全策略可能阻止测试驱动；应用会显示错误码并继续使用降级探测。

## 兼容边界

- 仅构建 x64 驱动，目标 WDK 为 `10.0.26100`。
- 热键表和内部节点属于未公开结构，Windows 更新后可能定位失败。
- 表定位只验证用户态实际注册成功的槽位，并沿每个槽位的有限链表查找对应 VK 与占位 ID；至少需要 12 个成功占位锚点。
- OpenArk 2026 路径解析 `win32ksgd.sys!SGDGetUserSessionState`，并在 `win32kfull.sys` 可执行节唯一匹配 `48 8B 94 D8 [disp32] 48 89 57 30`，将 `disp32` 作为会话状态内的热键哈希表偏移。
- Windows 11 23H2 Build 22631 的节点布局为：ThreadInfo `0x00`、WindowInfo `0x10`、Modifiers `0x20`、AdditionalModifiers `0x22`、VK `0x24`、ID `0x28`、Next `0x30`；所有权字段没有随新插入字段整体平移。
- 旧版回退仍可按 OpenArk 的结构特征扫描连续 128 槽，并对 9 个分散 VK 样本执行掩码槽号校验；增强路径还会按实际成功槽位和有限链表验证占位锚点。
- 模块、会话导出、指令特征、真实表候选、数据节或占位锚点不匹配时会返回分阶段诊断；未知布局不会返回猜测结果。
- 内核驱动异常可能导致系统崩溃。首次加载应在有恢复点或快照的测试环境进行。
- Windows 11 23H2 Build 22631.7219 实机验证已通过：OpenArk 2026 兼容模式返回非空真实热键，并至少解析出一个非零 PID 与进程名。
