# 开源同类工程调研

- 日期：2026-07-23
- 执行者：Codex
- 目的：为 QuickKeyTips 的覆盖层交互、托盘操作和配置中心布局提供可追溯参考。

## 调研对象

### Keyviz

- 仓库：https://github.com/mulaRahul/keyviz
- 许可证：GPL-3.0
- 定位：跨平台按键与鼠标操作可视化工具。
- 借鉴点：设置面板按任务组织；显示位置、尺寸和样式对用户可见；配置变更有明确入口。

### Carnac

- 仓库：https://github.com/Code52/carnac
- 许可证：MS-PL
- 定位：C# 编写的键盘演示与使用分析工具。
- 借鉴点：常驻型桌面工具通过快速状态控制减少对当前工作的干扰；运行状态应通过托盘集中管理。

### Microsoft PowerToys

- 仓库：https://github.com/microsoft/PowerToys
- 许可证：MIT
- 相关能力：Shortcut Guide 等 Windows 原生生产力工具。
- 借鉴点：覆盖层应服务当前任务而不是抢占焦点；设置入口、状态反馈和 Windows 原生视觉保持一致。

### OpenArk

- 仓库：https://github.com/tseenplain/OpenArk
- Fork 上游：https://github.com/yyl-20020115/OpenArk
- 原始项目：https://github.com/BlackINT3/OpenArk
- 许可证：LGPL-2.1 / LGPL-3.0（源码文件许可头）
- 相关实现：`src/OpenArkDrv/kwingui/ops-hotkey/ops-hotkey.cpp`、`src/OpenArkDrv/arkdrv-api/api-wingui/api-wingui.cpp`。
- 机制：用户态先注册一组 Alt 占位热键，内核驱动据此在 `win32k.sys` 或 `win32kfull.sys` 数据段定位内部热键表，再返回修饰键、虚拟键、PID、TID、HWND 和进程名。
- 定位细节：原实现先寻找连续 128 个内核指针，再读取槽 5、10、15、20、25、30、35、40、45 的节点，并以 `vk & 0x7F` 校验槽号；源码：https://github.com/tseenplain/OpenArk/blob/master/src/OpenArkDrv/kwingui/ops-hotkey/ops-hotkey.cpp 。
- 同机复现：项目新增独立兼容 IOCTL，沿用原始占位 ID `0x99887766`、实时 `.data` 读取、连续指针循环、9 个样本及固定 `HOT_KEY.vk` 偏移 `0x1C`。Windows 11 23H2 Build 22631.7219 实测找到候选表但样本失败，证明当前上游源码并不包含适配该布局的额外逻辑。
- 取舍：Windows 没有公开的完整枚举 API；OpenArk 方案能提供进程归属，但依赖管理员加载的内核驱动及未公开、可能随系统版本变化的结构。

## 在本项目中的落地

本次没有复制上述项目代码，仅采用通用交互模式：

1. 覆盖层增加非激活窗口样式，跟随活动窗口所在显示器。
2. 托盘菜单集中提供配置中心、重新加载、打开配置目录和退出。
3. 配置中心采用“标题说明—文件位置—编辑工具—数据表格—状态与保存”的层次。
4. 配置文件位置和保存结果对用户可见，保存前执行重复项和空值校验。
5. 保持 WinForms 和 .NET 标准库，不引入额外 UI 依赖或许可证维护面。
6. OpenArk 仅作为机制研究参考；项目已改用独立设计的版本化协议和自有只读驱动，不复制、不捆绑 OpenArk 驱动或连接其设备接口。
7. 自有驱动仅返回热键与归属信息，不提供热键删除或任意内核内存读写；不可用时保留 Win32 注册探测降级路径。
8. OpenArk 兼容定位与增强定位使用独立 IOCTL，便于同机输出两条路径的可比诊断，不把兼容算法混入增强定位器。

## 检索说明

项目规范首选的 Exa 与浏览器控制入口在当前会话不可用，因此使用 GitHub 公共 API 与仓库原始 README 完成只读核实。
