# QuickKeyTips

<img src="QuickKeyTips/Resources/quickkeytips-v2.png" alt="QuickKeyTips 图标" width="72">

QuickKeyTips 是一个 Windows x64 托盘工具。切换到已配置的应用时，它会在该应用所在显示器的指定角落显示快捷键提示。提示窗不抢焦点，鼠标点击可以穿透。

## 快速开始

1. 解压发布包并运行 `QuickKeyTips.exe`，然后双击托盘图标打开配置中心。
2. 在「快捷键显示」页点击「从运行中选择」或「新增应用」。选中应用后，可以手动填写多行说明，也可以切到「按键录入」追加组合键。
3. 在「快捷键样式」页选择紧凑样式或键帽样式。可调整字体、字号、颜色、不透明度、最大宽度和屏幕边距，预览会实时更新。字体框聚焦且列表关闭时可用滚轮切换字体。
4. 点击「保存并应用」更新桌面提示，或点击「取消」恢复上次保存。两个按钮都会让配置窗口保持打开。
5. 默认用 `Ctrl+Alt+Q` 暂停或恢复所有提示，也可以使用托盘菜单。在「全局快捷键」页可以更改这个开关热键；应用列表里的开关则单独控制每个进程。

## 配置与备份

配置文件位于 `%APPDATA%\QuickKeyTips\shortcuts.json`。「文件 → 导入配置」打开 JSON 供编辑，点击「保存并应用」后生效。「文件 → 导出配置」备份最近一次保存的设置。直接编辑文件后，可从托盘菜单选择「重新加载配置」。

```json
{
  "shortcuts": {
    "notepad.exe": "Ctrl+S: 保存\nCtrl+O: 打开",
    "explorer.exe": "Alt+D: 地址栏\nF2: 重命名"
  },
  "disabledProcesses": ["explorer.exe"],
  "toggleDisplayHotkey": "Ctrl+Alt+Q",
  "overlayStyle": {
    "styleType": 1,
    "backgroundColor": "#181B22",
    "transparentBackground": false,
    "textColor": "#FFFFFF",
    "fontFamilyName": "",
    "fontSize": 9,
    "opacity": 0.94,
    "maximumWidth": 520,
    "margin": 16,
    "position": 1
  }
}
```

`styleType` 的 `0` 为紧凑样式，`1` 为键帽样式。`position` 的 `0`、`1`、`2`、`3` 依次对应左上、左下、右上、右下。`fontFamilyName` 留空表示使用系统默认字体。旧版纯字典配置仍可导入。

## 查看系统全局快捷键

在「全局快捷键」页点击「扫描快捷键」。可选的 `QuickKeyTipsDrv.sys` 可提供进程名、PID、TID 和窗口句柄。驱动不可用时，程序会探测常用组合键的占用情况。驱动构建、加载方式及 Windows 兼容范围见[驱动文档](QuickKeyTips.Driver/README.md)。

## 开发与发布

桌面程序使用 C#、.NET 8、WinForms 和 AntdUI。在 Windows 上安装 .NET 8 SDK 后，用下面的命令运行本地测试。

```sh
dotnet test QuickKeyTips.sln -c Debug -p:SelfContained=false -p:PublishSingleFile=false
```

此构建依赖本机的 **.NET 8 x64 Windows 桌面运行时**。调试程序位于 `QuickKeyTips/bin/Debug/net8.0-windows/win-x64/QuickKeyTips.exe`。

用下面的命令生成 Windows x64 自包含发布文件。

```sh
dotnet publish QuickKeyTips/QuickKeyTips.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish/win-x64
```

可将 `artifacts/publish/win-x64` 中的发布文件打包为 ZIP，上传到 GitHub Releases。
