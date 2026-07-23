# QuickKeyTips 快捷键提示

QuickKeyTips 是一个 Windows 托盘工具：当用户切换到已配置的应用时，在该应用所在显示器的左下角显示快捷键提示，不抢占当前窗口焦点。

## 功能

- 自动识别当前活动窗口及进程名。
- 使用不激活、鼠标穿透的置顶覆盖层显示提示。
- 支持多显示器、DPI 缩放和长文本自动换行。
- 通过配置中心新增、删除、查找和校验应用快捷键。
- 自动获取本机运行进程，支持按进程名或窗口标题搜索并批量添加。
- 系统托盘支持打开配置中心、重新加载配置、打开配置目录和退出。
- 进程名大小写无关，并自动补全 `.exe`。
- 配置采用临时文件替换方式保存；损坏的 JSON 不会被默认值覆盖。

## 使用方法

1. 运行 `QuickKeyTips.exe`。
2. 双击托盘图标，或右键选择“打开配置中心”。
3. 点击“从运行中选择”自动获取本机进程，搜索并勾选需要配置的应用；也可以手动新增。
4. 填写快捷键说明，点击“保存并应用”。
5. 切换到对应应用，提示会自动出现在该窗口所在显示器左下角。

配置文件位于：

```text
%APPDATA%\QuickKeyTips\shortcuts.json
```

也可以直接编辑 JSON，然后在托盘菜单选择“重新加载配置”：

```json
{
  "notepad.exe": "Ctrl+S: 保存\nCtrl+O: 打开",
  "explorer.exe": "Alt+D: 地址栏\nF2: 重命名"
}
```

## 开发与验证

开发环境：.NET 8、Visual Studio 2022、C#、WinForms。

```text
dotnet restore QuickKeyTips.sln
dotnet build QuickKeyTips.sln --configuration Release
dotnet test QuickKeyTips.sln --configuration Debug
```

主项目配置为 Windows x64、自包含、单文件发布。开源同类工程的调研与设计取舍见 [docs/open-source-research.md](docs/open-source-research.md)。
