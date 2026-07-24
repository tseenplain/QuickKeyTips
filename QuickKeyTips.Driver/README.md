# QuickKeyTips 自有热键枚举驱动

- 日期：2026-07-24
- 执行者：Codex

`QuickKeyTipsDrv.sys` 是 x64 WDM 只读驱动。应用短暂注册 Alt 占位热键，并通过协议 v2 把实际注册成功的槽位位图传给驱动。驱动在当前交互会话的 `win32k.sys` / `win32kfull.sys` 数据段中定位热键表，通过版本化 IOCTL 返回快捷键、PID、TID、64 位 HWND 和进程短名。

驱动提供两个只读枚举入口：`IOCTL_QKT_ENUM_HOTKEYS_OPENARK` 严格复现 OpenArk 的表定位判据，`IOCTL_QKT_ENUM_HOTKEYS` 使用本项目的成功槽位、链表锚点和动态偏移增强定位。两者都不提供任意内存读写、热键删除或其他内核修改功能。应用先执行 OpenArk 兼容路径，再执行增强路径；都失败时分别显示定位阶段并自动降级为 `RegisterHotKey` 占用探测。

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
- 强匹配失败时按 OpenArk 的结构特征回退：要求连续 128 个内核指针，并对 9 个分散 VK 样本执行掩码槽号校验。
- 独立 OpenArk 兼容 IOCTL 使用原始占位 ID `0x99887766`、实时 `.data`、固定 VK 偏移 `0x1C` 和槽 5 至 45 的 9 个样本；只增加 SEH、输出上限和安全的进程引用，不改变定位判据。
- 候选表优先按实际注册成功的槽位筛选，不要求注册失败的槽位也非空；旧 VK 偏移不匹配时，会在其后 224 字节内按 4 字节边界动态搜索。
- 模块、数据节或占位锚点不匹配时会返回分阶段诊断；未知布局不会返回猜测结果。
- 内核驱动异常可能导致系统崩溃。首次加载应在有恢复点或快照的测试环境进行。
- Windows 11 23H2 Build 22631.7219 实机上，两条路径均注册成功 126 个占位热键并找到连续 128 槽候选表；OpenArk 固定 9 样本仍不匹配。因此 OpenArk 当前源码的原始定位器在该系统布局上同样不能确定热键表。
