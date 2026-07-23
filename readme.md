# QuickKeyTips 快捷键提示

QuickKeyTips 是一个 Windows 托盘工具：当用户切换到已配置的应用时，在该应用所在显示器的左下角显示快捷键提示，不抢占当前窗口焦点。

## 功能

- 自动识别当前活动窗口及进程名。
- 使用不激活、鼠标穿透的置顶覆盖层显示提示。
- 支持多显示器、DPI 缩放和长文本自动换行。
- 左下角提示支持透明背景，以及背景色、文字色、字号、透明度、最大宽度和屏幕边距配置，并提供实时预览。
- 通过配置中心新增、删除、查找和校验应用快捷键。
- 支持通过可配置的系统级热键全局暂停或启用提示，默认热键为 `Ctrl+Alt+Q`。
- 每个进程可独立启用或禁用提示，无需删除已有快捷键说明。
- 快捷键说明支持手动输入与键盘按键录入，两种方式可随时切换，录入不会覆盖已有内容。
- 自动获取本机运行进程，支持按进程名或窗口标题搜索并批量添加。
- 主窗口、配置窗口、进程选择窗口、任务栏和托盘统一使用启动程序图标。
- 系统托盘支持打开配置中心、重新加载配置、打开配置目录和退出。
- 系统托盘显示全局提示状态，也可用菜单手动暂停或启用。
- 设置中心使用“全局快捷键 / 快捷键显示 / 快捷键样式”三个分页。
- 可获取系统全局快捷键：检测到已加载的 OpenArkDrv 时枚举快捷键及进程、PID/TID、窗口句柄；否则自动探测常用组合的占用情况。
- 菜单栏支持从“文件”导入 JSON 配置，并可从“帮助”查看关于信息。
- 进程名大小写无关，并自动补全 `.exe`。
- 配置采用临时文件替换方式保存；损坏的 JSON 不会被默认值覆盖。

## 使用方法

1. 运行 `QuickKeyTips.exe`。
2. 双击托盘图标，或右键选择“打开配置中心”；托盘“启用快捷键提示”勾选时表示当前正在显示提示。
3. 点击“从运行中选择”自动获取本机进程，搜索并勾选需要配置的应用；也可以手动新增。
4. 选择“手动输入”编辑完整说明，或切换到“按键录入”后在快捷键单元格直接按组合键。
5. 在“显示”列按进程启用或禁用提示；禁用不会删除该进程的说明。
6. 在“全局快捷键”分页直接按下新的全局开关组合键，也可点击“获取系统全局快捷键”。若系统已加载兼容的 OpenArkDrv，将显示真实枚举及进程归属；否则自动降级为常用组合占用探测。
7. 在“快捷键样式”分页调整显示效果；需要导入配置时使用“文件 → 导入配置”。
8. 点击“保存并应用”；之后可按全局热键或使用托盘菜单暂停、恢复全部提示。
9. 切换到已启用的对应应用，提示会自动出现在该窗口所在显示器左下角。

配置文件位于：

```text
%APPDATA%\QuickKeyTips\shortcuts.json
```

也可以直接编辑 JSON，然后在托盘菜单选择“重新加载配置”：

```json
{
  "shortcuts": {
    "notepad.exe": "Ctrl+S: 保存\nCtrl+O: 打开",
    "explorer.exe": "Alt+D: 地址栏\nF2: 重命名"
  },
  "disabledProcesses": [
    "explorer.exe"
  ],
  "toggleDisplayHotkey": "Ctrl+Alt+Q",
  "overlayStyle": {
    "backgroundColor": "#181B22",
    "transparentBackground": false,
    "textColor": "#FFFFFF",
    "fontSize": 9,
    "opacity": 0.94,
    "maximumWidth": 520,
    "margin": 16
  }
}
```

旧版纯快捷键字典 JSON 仍可直接加载，保存后会自动使用包含提示样式的新格式。

## 开发与验证

开发环境：.NET 8、Visual Studio 2022、C#、WinForms。

```text
dotnet restore QuickKeyTips.sln
dotnet build QuickKeyTips.sln --configuration Debug
dotnet test QuickKeyTips.sln --configuration Debug
```

Debug 可执行文件默认生成到：

```text
QuickKeyTips\bin\Debug\net8.0-windows\win-x64\QuickKeyTips.exe
```

主项目配置为 Windows x64、自包含、单文件发布。开源同类工程的调研与设计取舍见 [docs/open-source-research.md](docs/open-source-research.md)。

> QuickKeyTips 不捆绑、安装或启动 OpenArkDrv。真实枚举依赖用户已自行加载的兼容驱动，并受 Windows 版本和 OpenArk 驱动实现限制；降级探测无法识别占用进程，也不包含低级键盘钩子或应用内快捷键。
