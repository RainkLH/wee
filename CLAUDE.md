# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 构建与运行

- 使用 Visual Studio 打开 `wee.sln`（VS 2022 17.13+），或使用 dotnet CLI：
  - 构建: `dotnet build wee.sln`
  - 发布: `dotnet publish wee.sln -c Release`
- 该方案 sln 中有 7 个项目（Launcher/UI/JsonTool/Guid/Calculaper/TodoList/Memo），另有 2 个独立项目（`KeyLink/*`）不在 sln 中。AutoStarter 已在 `c57536a` 移除，目录和跟踪文件都不在了。
- 没有自动化测试项目，迭代时直接运行对应 exe 验证功能。
- 开发文档按 cadeez 规范分区：共享的实现/设计文档在 `DOCS/design/`（如 `wee.TodoList开发日志.md`，入 git）；个人调试历史在 `.cadeez/sessions/`（如 `wee剪切板历史修复日志.md`，gitignore 不入库），踩坑提炼进 `.cadeez/lessons.md`。

## 高层面架构

### 方案概览

该仓库是一个 Windows 桌面工具箱合集，包含多个独立功能的子程序：

| 项目                   | 框架/UI                          | 功能                                                                                                                                                                                                                 |
| ---------------------- | -------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `wee.Launcher`         | net8.0-windows, WPF+WinForms     | **主程序** — Alt+Space 热键呼出的快速启动器，带系统托盘常驻                                                                                                                                                          |
| `wee.UI`               | net8.0-windows, WPF 类库         | 共享 UI 资源（颜色主题 `Themes/Colors.xaml`），被 WPF/Calculaper/TodoList/Memo 引用                                                                                                                                  |
| `wee.Calculaper`       | net8.0-windows, WPF              | 独立计算器应用（Jace 表达式引擎）                                                                                                                                                                                    |
| `wee.JsonTool`         | net8.0-windows, WinForms         | 独立 JSON 处理工具（目录已移到 `wee.Tools/wee.JsonTool/`）                                                                                                                                                          |
| `wee.Guid`             | net8.0-windows, WPF              | GUID 快速生成小工具 — 打开即生成，D/B/N 三种格式各配小写与大写共 6 行，逐行可复制；无边框不可缩放。在 `wee.Tools/wee.Guid/`，详见 `GUID生成器.md`。**注意命名空间 `wee.Guid` 会让裸写 `Guid` 变成命名空间（CS0118），代码里用 `using GuidType = global::System.Guid;`** |
| `wee.TodoList`         | net8.0-windows, WPF+WinForms     | 桌面待办管理 — 桌面悬浮图标 + 详情窗口 + 编辑弹窗，SQLite 持久化                                                                                                                                                     |
| `wee.Memo`             | net8.0-windows, WPF+WinForms     | 桌面便笺管理 — 主列表 + 多实例便笺窗口，富文本（RichTextBox/FlowDocument XAML 序列化）+ 固定到桌面 + 颜色标记                                                                                                        |
| `KeyLink/Phase1Verify` | net9.0-windows, WinForms Console | KeyLink 阶段1：Win32 SendInput + Hook 技术验证，不在 sln 中                                                                                                                                                          |
| `KeyLink/Phase2Remote` | net9.0-windows, WinForms Console | KeyLink 阶段2：单向 TCP 远程桌面控制（Client/Host 模式），不在 sln 中                                                                                                                                                |

### wee.Launcher（主程序）核心架构

**生命周期**：`App.xaml.cs` → 启动时通过 `AppRegister` 加载应用列表（`AppInfoList.json`），首次使用会注册一个"关于"条目。`MainWindow.Loaded` 中初始化通知栏图标、剪切板服务和全局热键，然后主窗口自动隐藏（最小化到托盘）。

**全局热键**（通过 NHotkey 包注册）：

- `Alt+Space` → 切换主搜索窗口显隐
- `Ctrl+Shift+V` → 呼出剪切板历史弹窗
- `Ctrl+Win+T` → 切换当前前台窗口的置顶状态（含紫色高亮边框）

**核心数据流**：用户输入搜索关键词 → `SearchBox_TextChanged` 启动 300ms 防抖定时器 → `DoSearchAndRender` 按 `ShortKey` 模糊匹配 → 更新 `AppListView.DataSource` → 渲染 `AppCard` 列表。选中后 `AppRunner.RunApp()` 通过 `Process.Start(UseShellExecute=true)` 启动外部程序。

**App 持久化**：`AppRegister` 将 `List<AppInfo>` 序列化为 `AppInfoList.json`（在 exe 同目录），通过 `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` 写入。启动时反序列化并用 `AsParallel()` 并发初始化图标。

**剪切板服务**：`ClipboardService` 用 `AddClipboardFormatListener` + `WM_CLIPBOARDUPDATE` 监听文本变化——**不再走 `SetClipboardViewer` 查看器链**（旧链在 `WndProc` 里同步 `SendMessage` 转发，上游窗口挂死会卡死本程序 UI 线程；别人摘链不干净则本程序再也收不到通知）。历史记录用 `ObservableCollection<string>`（直接作为列表 `ItemsSource`，避免 UI 快照索引与内部列表漂移）并持久化到 `%LocalAppData%\wee\clipboard_history.json`（上限 50 条，重启不丢）。`ClipboardHistoryWindow` 在**光标所在显示器**的光标处弹出，用实测 `ActualHeight` + DPI 换算做钳制（`SizeToContent="Height"` 下 `Height` 恒为 NaN，旧版用它判断底部边界导致条件永不成立）。粘贴后**保留并置顶**（`MoveToTop(index)`，按索引而非按内容——历史里同一段文字可重复出现）；唯一的真删除入口是 Delete 键（`RemoveAt`）。另外必须声明"接下来那次剪切板变更是我自己写的"（`SuppressNextChange`，换行规范化比对），否则自家写入会被监听起来变成第二条重复记录。切不回目标窗口（`SetForegroundWindow` 失败，含 `AttachThreadInput`/`SwitchToThisWindow` 兜底后仍失败）就**放弃注入**，绝不把 Ctrl+V 打进碰巧在前台的别的窗口。

**捕获必须是双通道，不许回退成纯事件驱动**：`WM_CLIPBOARDUPDATE` 之外还有每 1 秒比一次 `GetClipboardSequenceNumber()` 的轮询兜底。原因不是理论担忧——**这台机器上（包括用户的交互桌面）实测通知一次都没投到过**（真机日志：`历史 3 条｜通知 0 次｜轮询补捕 3 次`），怀疑与亿赛通 TSD/DLP 拦截剪切板消息有关（未做驱动级确认）。旧版纯事件驱动，通知一被拦就永远 0 条而界面看着正常，这就是"这功能能用的时间很少"的根因。每次呼出弹窗都会打一行 `历史 N 条｜通知 x｜轮询补捕 y｜非文本跳过 z｜记录 w`，"空列表是没复制过还是没抓到"直接可判。诊断走 `SimpleLog`（`%LocalAppData%\wee\logs\launcher.log`，`WEE_DEBUG=1` 开 DEBUG 级）。

**单实例**：`App.OnStartup` 用 Mutex `Global\wee.Launcher.Singleton` + NamedPipe `wee.Launcher.IPC`（消息 `SHOW_MAIN`）保证只有一份在跑，第二实例负责唤起已有实例主窗口后退出；主窗口改由 `OnStartup` 显式创建（`App.xaml` 的 `StartupUri` 已移除，否则第二实例会先把窗口建出来）。这一层是必需的：实测日志里 13 秒内起过三份，其中一份 `Alt+Space`/`Ctrl+Shift+V` 全注册失败，而**抢到热键的那份可能是别的版本的 exe**（表现为"改了代码现象没变"），多份还会互相覆盖 `clipboard_history.json`。

**唤醒服务**：`AwakeService` 封装 `SetThreadExecutionState` API，阻止系统休眠/屏幕关闭。托盘图标根据唤醒状态切换（`yw.ico` / `ywa.ico`）。

**置顶服务**：`AlwaysOnTopService` 维护 `Dictionary<IntPtr, HighlighterWindow>` 映射。`HighlighterWindow` 通过 `CompositionTarget.Rendering` 实时跟随目标窗口位置/尺寸并叠加紫色边框，使用 WS_EX_TRANSPARENT+WS_EX_LAYERED 确保点击穿透，另外 **XAML 的 `ShowActivated="False"` + `WS_EX_NOACTIVATE`** 是必需的：点击穿透不阻止键盘焦点/前台落到边框上，否则剪切板历史记录的"目标窗口"会变成边框自己、模拟粘贴打进空气。`ToggleAlwaysOnTop` 用 `ResolveTargetWindow` 过滤掉 wee 自身窗口（托盘/弹窗/边框），并在每个高亮窗体上订阅 `Closed` 同步清映射（旧版残留死 hwnd）。

### KeyLink 远程控制架构

**Phase1Verify**：纯技术验证 — 演示 Win32 `SendInput`（键盘/鼠标注入）、`SetWindowsHookEx`（低级全局 Hook 捕获）、以及带 `_isInjecting` 防循环标记的"捕获→回放"管道。

**Phase2Remote**：基于 TCP 的 C/S 架构 —

- **Host 模式**（被控端）：`TcpListener` 监听端口 9527，接收 JSON 事件（`key_down/key_up/mouse_move/mouse_down/mouse_up/mouse_wheel`），解析后通过 `SendInput` 注入本机。
- **Client 模式**（主控端）：通过 Hook 捕获本机输入，以 JSON 格式发送到 Host。键盘和鼠标点击被拦截（不在本机生效），鼠标移动不拦截。鼠标移动有 5ms 节流以降低网络压力。

### wee.TodoList 架构（与 wee.Memo 共用同一架构模板）

**生命周期**：`App.xaml.cs` → Mutex `Global\wee.TodoList.Singleton` 单例检测 → `DatabaseService.InitializeAsync()`（`%LocalAppData%\wee\todo.db`，sqlite-net-pcl）→ 显示 `DesktopIconWindow`（52×52 桌面悬浮图标）→ 创建托盘图标。二次启动通过 NamedPipe `wee.TodoList.IPC` 发送 `"SHOW_DETAIL"` 激活已有实例的 `DetailWindow`。

**窗口关系**：`DesktopIconWindow`（常驻桌面，Topmost）→ 双击打开 `DetailWindow`（单例 550×450）→ "+"/双击任务项打开 `EditTodoWindow`（模态，新增/编辑复用同一 VM 通过 `IsNew` 区分）。

**数据模型**：`TodoItem`（Id/Title/Notes/Priority 枚举/TargetDate/Tag/IsCompleted/CompletedAt/CreatedAt），`[Table("TodoItems")]`。`DetailViewModel` 按 `TargetDate.Date` 分组 + 日期升序，组内待办 Tab 先未完成再已完成（按 CreatedAt 倒序），历史 Tab 按 `CompletedAt` 倒序。折叠状态通过 `TodoGroup.IsCollapsed` + 表情符号 👊/🖐 控制。

**自定义控件**：`TodoItemCard`（5 列 Grid：CheckBox + 标题 + 优先级标签 + Tag + 删除）、`DateGroupHeader`（日期 + 任务数 + 折叠按钮）、`MonthDayPicker`（双下拉月份+日期选择器，替代内置 DatePicker，滚动范围当前月往后 7 个月）。

**关键差异**（相对设计文档）：批量添加弹窗改为单条 `EditTodoWindow` 复用新增/编辑；`DetailWindow` 单例+`RefreshIfOpen` 静态方法；`IconPositionService` JSON 持久化图标位置（`%LocalAppData%\wee\widget_position.json`）；开机自启注册表键名 `wee.TodoList`。详见 [DOCS/design/wee.TodoList开发日志.md](DOCS/design/wee.TodoList开发日志.md)。

### wee.Memo 架构

**生命周期**：`App.xaml.cs` → Mutex `Global\wee.Memo.Singleton` 单例 → `DatabaseService.InitializeAsync()`（`%LocalAppData%\wee\memo.db`，独立于 todo.db）→ `RestorePinnedMemos()`（查询 `IsPinned=true` 的便笺，逐个恢复位置+Topmost+ShowInTaskbar=false）→ 创建托盘。二次启动通过 NamedPipe `wee.Memo.IPC` 发送 `"SHOW_MAIN"` 激活 `MainWindow`。

**窗口关系**：`MainWindow`（主列表，500×560，单例，关闭仅 `Hide()`）→ 双击列表项或"+"按钮 → `MemoWindow`（多实例，默认 350×350，WindowStyle=None + AllowsTransparency + 10px 圆角）。每个 `MemoWindow` 注册到 `App._openMemoWindows`，`Closed` 时自动移除。

**便笺窗口布局**：3 行 Grid — 28px 标题栏（颜色背景 + `[+] [⋯] [📌] [✕]` 按钮 + 中间区域 DragMove）→ 28px 格式栏（暗色底 + B/I/U/ol/ul/📷 ToggleButton）→ `RichTextBox` 编辑区（`BgMediumBrush` 背景，`TextPrimaryBrush` 文字，`#334CC2FF` 选区，`AccentBrush` 光标）。

**富文本持久化**：`XamlWriter.Save(FlowDocument)` → `MemoItem.ContentXaml`（字符串，可能含 base64 图片，无 MaxLength）；`TextRange.Text` 截前 200 字 → `PlainText`（用于搜索和列表预览）。加载时 `XamlReader.Parse`。图片三种来源：📷 按钮 `OpenFileDialog`、Ctrl+V 剪贴板（`Clipboard.GetImage()` 转 PNG 缓存到 `BitmapImage`）、DragDrop 文件（png/jpg/bmp/gif）。

**自动保存触发**：`Editor.LostFocus` → `AutoSaveAsync`；`Window.Closing` → 同步保存 + `SaveWindowPositionAsync`；`LocationChanged`/`SizeChanged` → 500ms `DispatcherTimer` 防抖 → 保存窗口位置。颜色/固定状态变更触发 `AutoSaveWithoutDocAsync`。

**颜色系统**：6 色 `MemoColors.BuiltIn`（Yellow/Green/Blue/Pink/Purple/Gray），每色含 `BarBackground`（深色，标题栏背景）+ `AccentColor`（亮色，列表小色块 + Pin 按钮高亮 + 格式按钮高亮）。色值与 `Colors.xaml` 暗色主题兼容。

**固定与恢复**：`📌` ToggleButton 双向绑定 `IsPinned`，选中 → `Topmost=true` + `ShowInTaskbar=false` + 按钮背景 `#334CC2FF`。`App.RestorePinnedMemos` 启动时恢复，屏幕外检测（VirtualScreen ±200）超出则重置到 (100, 100)。

**开发文档**：项目下有三份 Markdown（`需求描述文档.md` 23 个 US / `开发设计文档.md` 技术选型与架构 / `开发计划文档.md` Phase 1-7 任务清单），改动前应回看相关 US 编号与 Phase 节。Phase 1-6 已完成，Phase 7（MemoCard 控件抽取、ContextMenu 暗色样式、边界条件）未完成。

## 文件组织说明

- `wee.Launcher/Services/` — 所有业务逻辑、Win32 API 封装都在此。`NativeMethods.cs` 提供通用的 Win32 P/Invoke 声明。
- `wee.Launcher/Views/` — 子窗口（应用管理、编辑、剪切板历史、高亮边框）
- `wee.Launcher/Controls/` — 可复用 WPF UserControl（AppListView、AppCard）
- `wee.Launcher/Models/` — 数据模型，目前仅 `AppInfo`
- `wee.UI/Themes/` — 跨项目共享的颜色画刷（暗色主题）
- `wee.Tools/` — 小工具的中转目录，一层一个项目：`wee.Tools/wee.JsonTool/`、`wee.Tools/wee.Guid/`（目录名带 `wee.` 前缀，和项目名、sln 里的条目一致）
- `wee.TodoList/` — 参见 [DOCS/design/wee.TodoList开发日志.md](DOCS/design/wee.TodoList开发日志.md) 了解实际实现细节与设计差异
- `wee.Memo/` — 项目下含三份开发文档（`需求描述文档.md` / `开发设计文档.md` / `开发计划文档.md`），改动前应回看相关章节
- `DOCS/design/` — 共享设计/实现文档（入 git）；个人开发记录（plans/sessions/lessons）在 `.cadeez/`（gitignore 不入库）

## 注意事项

- Win32 API 的 P/Invoke 已收拢到 `wee.Launcher/Services/NativeMethods.cs`（剪切板监听、前台窗口切换 `TrySetForeground`、`SendCtrlV` 的 `INPUT` 结构、扩展窗口样式都在这里）；`AwakeService.cs` / `AlwaysOnTopService.cs` 仍有少量本地声明。新增 P/Invoke 时优先放 `NativeMethods.cs`，公共判定（如 `IsOwnWindow`/`GetForegroundProcessId`）写成 helper 而不是各窗体重复。
- `wee.Launcher` 的日志用 `Services/SimpleLog.cs`（不引第三方库），落 `%LocalAppData%\wee\logs\launcher.log`，超 512KB 截断、写失败静默；`DEBUG` 级只在环境变量 `WEE_DEBUG=1` 时输出——排查剪切板/热键这类"看不到现象"的问题时先带上它复现。
- `AppInfoList.json` 会被序列化到 exe 输出目录，不要删除 `bin/` 下的副本。
- `KeyLink` 项目目标 `net9.0`，而其他项目为 `net8.0`，修改时注意 API 兼容差异。
- 全局热键通过 NHotkey 注册，`RegisterGlobalHotkeys()` 对**每个**热键单独 try/catch：被别的程序占用（`Alt+Space` 极可能被抢）时只记 `SimpleLog.Warn` 并把失败项攒到 `_hotkeyFailures`，在 `OnLoaded` 末尾（已 Hide 之后）合并成一次托盘提示——**一个热键失败不再让构造函数抛出、整个程序连托盘一起没**。`App.xaml.cs` 另有 `DispatcherUnhandledException` + `AppDomain.UnhandledException` 兜底（dispatcher 异常置 `Handled=true`），提示 30 秒内去重。
- `wee.TodoList` / `wee.Memo` 的退出路径必须逐项 try/catch：`OnExit` 里 `NotifyIcon.Visible = false` 会踩到内部窗口已销毁的 NRE，且 `Mutex(true, name, out createdNew)` 在**未创建**的实例上并不持有锁，无条件 `ReleaseMutex()` 抛 ApplicationException——表现是"退出时崩一下 + 通知区留僵尸图标"（事件日志 `Application Error` 0xe0434352）。两个程序都用 `_ownsMutex` 标志守护。
- `wee.TodoList` 和 `wee.Memo` 共用同一架构模板（Mutex + NamedPipe IPC + Forms.NotifyIcon 托盘 + 注册表 Run 开机自启 + `%LocalAppData%\wee\*.db`），但使用各自的独立数据库文件（`todo.db` / `memo.db`）和独立的 Mutex/Pipe/注册表键名，互不冲突。
- `wee.Memo` 的富文本持久化使用 `XamlWriter.Save(FlowDocument)` 序列化为 XAML 字符串存入 SQLite，`ContentXaml` 字段可能很大（含 base64 图片），不可加 MaxLength；`PlainText` 仅存前 200 字用于搜索和列表预览。
