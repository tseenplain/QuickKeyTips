# 快捷键提示 (QuickKeyTips)

一个 Windows 小工具：当你聚焦某个软件时，在屏幕左下角显示其自定义快捷键。

## 开发环境
- .NET 8.0
- Visual Studio 2022
- C# + WinForms


## 功能
- 自动识别当前活动窗口
- 显示用户定义的快捷键说明
- 配置文件 `shortcuts.json` 可自由编辑
- 系统托盘常驻，支持退出和编辑配置

## 使用方法
1. 运行 `QuickKeyTips.exe`
2. 右键系统托盘图标 → “编辑快捷键”
3. 在 `shortcuts.json` 中添加 `"进程名.exe": "快捷键说明"`，例如：
   ```json
   {
     "notepad.exe": "Ctrl+S: 保存\nCtrl+Z: 撤销"
   }