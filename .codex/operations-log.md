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
- 使用 `git diff --check` 和关键旧实现检索执行提交前审查。

## 后续功能：本地进程发现与搜索

- 新增 `LocalProcessCatalog`，自动枚举、释放、规范化并去重本机运行进程。
- 新增 `ProcessPickerForm`，支持按进程名或窗口标题搜索、刷新和多选。
- 配置中心加入“从运行中选择”，自动跳过已有配置并定位到说明输入框。
- 新增真实进程枚举和搜索去重测试；最终测试扩展为 7/7 通过。
