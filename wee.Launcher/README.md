# wee.Launcher

基于 .NET 8 WPF 重构的 Windows 桌面工具箱，以系统托盘常驻形式运行。相比于早期的 WinForms 版本，WPF 版本提供了更加现代化和流畅的页面，并在此基础上新增了内置系统功能的管理界面与剪切板历史记录等新特性。

## 需求目标与核心功能

1. **保持屏幕唤醒 (Awake)** — 模拟系统防休眠功能，调用底层系统 API 阻止屏幕自动锁屏和系统睡眠。
2. **快速启动程序 (Launcher)** — 类似 macOS Spotlight / Wox 或 Powertoys Run，通过全局快捷键呼出，输入关键字搜索并快速启动已注册在自建列表内的应用程序。
3. **剪切板历史记录** — 监听系统剪切板复制事件，记录最新触发的纯文本历史，方便以列表形式二次回看与选择粘贴。
4. **窗口置顶 (AlwaysOnTop)** — 提供全局快捷键将当前前台窗口置顶/取消置顶，并在置顶对象四周高亮边框以作提示。
5. **App 列表可视管理** — 增加配套的可视化页面，用于新增与查看、管理快捷指令列表。
6. **开机自启与托盘常驻** — 不占用任务栏空间，仅在系统右下角托盘活动。支持注册系统级别开机自启。

## 架构拆解 & 核心文件目录

当前项目采用典型的 WPF （部分视图-模型隔离）模式结构进行业务模块拆分：

| 目录/文件                           | 职责说明                                                                                                                    |
| ----------------------------------- | --------------------------------------------------------------------------------------------------------------------------- |
| `App.xaml` & `App.xaml.cs`          | 应用程序启动入口。启动时确保内置一个基础程序指令以防列表为空，初始化依赖资源。                                              |
| `MainWindow.xaml` & `.cs`           | 主界面（Launcher 核心页面）。包括搜索栏、基于网格的快捷程序卡片容器区。支持隐藏至后台，通过事件与防抖支持快捷程序搜索定位。 |
| `NotifyIconViewModel.cs`            | 控制托盘图标表现、鼠标双击逻辑与托盘右键菜单。包装了 `System.Windows.Forms.NotifyIcon` 以补充 WPF 的原生短板。              |
| `Models/AppInfo.cs`                 | 数据实体类，描述一个应用指令（包含名称、缩写/快捷字符、执行路径与启动参数等）。                                             |
| `Services/AppRegister.cs`           | 注册中心类，负责应用数据的硬盘读取和保存（反序列化与持久化 `AppInfoList.json`）。                                           |
| `Services/AppRunner.cs`             | 启动器，基于 `ProcessStartInfo` + `Process.Start` 发起目标进程执行。                                                        |
| `Services/AutoStartUp.cs`           | 开机自启服务，基于注册表操作 (`HKCU\...\Run`)。                                                                             |
| `Services/AwakeService.cs`          | 息屏控制服务，基于 Windows API （`SetThreadExecutionState`）。                                                              |
| `Services/AlwaysOnTopService.cs`    | 窗口置顶服务，基于 Win32 API 控制任意窗口置顶，并渲染高亮边框提示。                                                         |
| `Services/NativeMethods.cs`         | P/Invoke 统一入口，封装置顶逻辑所需的 Windows API。                                                                         |
| `Services/ClipboardService.cs`      | 剪切板拦截服务，利用 `HwndSource` 和 `WM_DRAWCLIPBOARD` 消息钩子实现系统级别复制内容的收集器机制。                          |
| `Views/AppListWindow.xaml`          | App 列表大盘，网格式或列表式直观展现当前注册的程序大全。                                                                    |
| `Views/AppEditWindow.xaml`          | GUI 视窗下对 App 指令列表内容进行可视化新建、编辑的弹窗视图。                                                               |
| `Views/ClipboardHistoryWindow.xaml` | 剪切板历史记录调出面板，展示 `ClipboardService` 收集到的条目列表供选择。                                                    |
| `Views/HighlighterWindow.xaml`      | 透明穿透的视觉边框层，附着在被置顶的窗口外围。                                                                              |

## 核心业务流程与实现细节

### 1. 全局热键呼起策略

- 采用 `NHotkey.Wpf` 库封装全局热键配置注册。
- **Alt + Space** (空格)：快速呼起并激活居中显示的 `MainWindow` 主控制台。
- **Ctrl + Shift + V**：全局调出 `ClipboardHistoryWindow`。
- **Ctrl + Win + T**：触发当前活动窗口置顶/取消置顶操作。
- 按下时检测目前 UI 是处于活动还是隐藏，若激活则触发对应页面的隐藏 (`Visibility.Hide` / `Visibility.Visible` 交替)。

### 2. Launcher 搜索启动与页面流

- 主窗口无边框展示，并由一个输入框与 `AppListView` 容器组成。
- 文本改变引发 300ms 计时器防抖 → 获取对应的匹配列表传递给底层展示区域。支持使用方向键接管焦点在网格区域中上下移动选中。按下 `Enter` 键执行应用或 `Escape` 重置搜索。
- 选中后程序脱离 WPF 生命管理独立执行并在报错时以 Dialog 提示。

### 3. 拦截式剪切板

- `MainWindow` 加载 (`OnLoaded`) 的同时启动了 `ClipboardService` 的挂载工作。
- 它通过 `SetClipboardViewer` (来自 `user32.dll`) 将窗口句柄注册到操作系统的查看器链当中。只要其他应用发送复制操作修改了系统的剪贴板，内部 `WndProc` 便收到相应通知，解析文本结构存入到泛型容体当中。
- `ClipboardHistoryWindow` 会提取这最多几十条的内容实现便捷回贴。

### 4. 唤醒与反唤醒拦截机制

- 使用的是 `kernel32.dll` 下的线程执行状态控制（`SetThreadExecutionState`）。
- 开启状态传入常量标签阻断操作系统的电源空闲检查（`ES_CONTINUOUS | ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED`），关闭则复原。配合了任务栏的小茶杯图标 `Awake(On)/Awake(Off)` 作为图文引导反馈。

### 5. 持久化存储机制

- 全局唯一持久化文件依然落实在程序执行目录同级的 `AppInfoList.json` 文件。
- `System.Text.Json` 在 `AppRegister.cs` 内包办其启动阶段提取或是新增一条后的热更新回写过程。同时辅以对执行文件的图标资源二次提取转 Bitmap 内存保留。

## 界面与交互层级设计

1. 主窗口设定小巧、取消默认边框和放大缩小按钮，只允许居中或者通过鼠标左键 `DragMove()` 实现拖动。使用 `FlowLayoutPanel` 等级的流式/网格排列 AppCard 组件。
2. 配置了大量从托盘层发起的窗口。使得 AppEdit 与 AppList 等页面独立呈现且不会污染 Launcher 弹框纯粹的搜索任务。

## 技术栈简述

- **框架支持**：.NET 8 的现代化 WPF 基础项目。
- **依赖引用**：采用 `NHotkey.Wpf` 完成系统级别的无损热键监控。
- **混合桥接**：由于 WPF 本身未提供纯净原生的托盘接口，项目混合借用了 WinForms 中的 `System.Windows.Forms.NotifyIcon` 以及相关菜单完成托盘交互模块。
- **底层 API 介入库 (P/Invoke)**：处理防休眠唤醒态与复制行为捕捉皆采用对上古 Win32 API 方法挂钩 (`DllImport("user32.dll")` 等)。
