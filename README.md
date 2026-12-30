# wee

个人 Windows 桌面小工具合集。    
原因：UTools工具使用习惯后，在无网环境没法用Utools以及类似的强联网插件化的软件    
Powertoys又过于庞大且过多功能用不到。    
因而诞生本项目    
即 期望用最简单最省资源的方式实现一些提交工具

## 组成模块

解决方案 `wee.sln` 包含 8 个项目，其他工具按需编译放到固定目录后，可以在 wee.Launcher 中注册并呼出，类似 UTools 的使用方式。

### wee.UI

基于 net8.0-windows 的 WPF 类库，为各工具提供统一的深色主题画刷。共享资源位于 `Themes/Colors.xaml`，便于保持界面风格一致。

### wee.Launcher

主入口，基于 net8.0-windows，采用 WPF + WinForms。通过 `Alt+Space` 呼出快速启动器，并在托盘常驻。

软件采用手动注册而不是全局程序扫描与索引：常用软件通常不过百个，且安装后长期不变。注册时可自定义名称，搜索时通过短键或模糊匹配快速定位，省资源也更省心。它还提供剪切板历史、窗口置顶高亮和阻止休眠功能。

### wee.Calculaper

基于 net8.0-windows 的 WPF 独立计算稿纸，使用 Jace 表达式引擎处理计算内容。

### wee.JsonTool

基于 net8.0-windows 的 WinForms JSON 工具，借用 VS Code 完成日常编辑与查看。

只需新建 JSON 文件并用 VS Code 打开，格式化、折叠等交互都交给 VS Code 完成；这个工具只负责快捷创建和打开文件，避免自己重复实现一套界面，也不用引入过于臃肿的编辑器组件。

### wee.Guid

基于 net8.0-windows 的 WPF GUID 生成器。打开时立即生成 GUID，支持 D、B、N 三种格式，每种格式同时提供小写和大写，共 6 行逐行可复制。

### wee.TodoList

基于 net8.0-windows 的 WPF + WinForms 桌面待办工具，包含悬浮图标、详情窗口、编辑弹窗，并使用 SQLite 持久化数据。

### wee.Memo

基于 net8.0-windows 的 WPF + WinForms 桌面便笺工具。支持主列表、多实例便笺、富文本编辑、固定到桌面、颜色标记和 SQLite 持久化。

它参考 Windows 便笺的使用方式，为无法安装微软便笺的环境提供一个更轻量的替代方案。

### wee.Ocr

基于 net10.0-windows 的 WPF 图片转文字工具。基于纯托管 [Sdcb.SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) 与 PP-OCRv6 Small 模型识别中英文及常见标点，全部在本机完成、不联网、不常驻，也不监听剪贴板。

可通过剪贴板、拖放或打开文件导入 PNG / JPEG / BMP / GIF / TIFF / WebP 图片，并自动纠正手机照片的 EXIF 方向。识别完成后可选中并复制文本；运行需预装 .NET 10 桌面运行时，发布目录约 35.6 MB。

## 构建与运行

需要 Visual Studio 2022（17.13+）或 .NET SDK（含 .NET 10 SDK 以构建 wee.Ocr）。

```bash
# 构建整个解决方案
dotnet build wee.sln

# 发布（Release）
dotnet publish wee.sln -c Release

# 单独发布 wee.Ocr（框架依赖，win-x64）
dotnet publish wee.Tools/wee.Ocr/wee.Ocr.csproj -c Release -r win-x64 --self-contained false -o "D:\Program Files\wee.Ocr"
```

没有自动化测试项目，迭代时直接运行对应 exe 验证功能。wee.Ocr 另带一个 `bench/` 控制台基准项目用于引擎回归测量（不参与主项目构建与发布）。

日常运行的程序约定装在 `D:\Program Files\wee.<项目名>\`；改仓库代码后需 `dotnet publish` 覆盖发布目录才对日常运行生效。wee.Ocr 可在 wee.Launcher 的应用管理界面注册（短键 `ocr`）后由启动器呼出。

## 共享约定

- **主题**：WPF 工具统一引用 `wee.UI` 的深色画刷，无边框圆角窗口（圆角 12、外阴影），规范见 [wee_UI_StyleGuide.md](wee_UI_StyleGuide.md)。
- **单实例**：Mutex + 命名管道 IPC，二次启动激活已有实例。
- **用户数据**：统一落在 `%LocalAppData%\wee\`（如 `todo.db`、`memo.db`、`clipboard_history.json`、`ocr_settings.json`）。
- **开机自启**：注册表 Run 键（TodoList / Memo）。

## 目录结构

```
wee/
├─ wee.Launcher/        主程序（Services/ 业务与 Win32、Views/ 子窗口、Controls/ 控件）
├─ wee.UI/              共享主题（Themes/Colors.xaml）
├─ wee.Calculaper/      计算器
├─ wee.TodoList/        待办
├─ wee.Memo/            便笺（含需求/设计/计划三份开发文档）
├─ wee.Tools/           小工具，一层一个项目
│  ├─ wee.JsonTool/
│  ├─ wee.Guid/
│  └─ wee.Ocr/          图片转文字（含 需求与设计.md、bench/）
├─ DOCS/design/         共享设计/实现文档（如 TodoList 开发日志）
├─ CLAUDE.md            仓库整体架构与注意事项（AI 协作指引）
└─ wee_UI_StyleGuide.md 深色主题规范
```

## 开发文档

- [CLAUDE.md](CLAUDE.md)：仓库整体架构、各程序核心数据流与实测注意事项。
- [DOCS/design/](DOCS/design/)：共享设计/实现文档（如 [wee.TodoList 开发日志](DOCS/design/wee.TodoList开发日志.md)），记录实际实现与设计差异、关键代码路径。个人调试历史与踩坑在 `.cadeez/`（不入库）。
- [wee.Tools/wee.Ocr/需求与设计.md](wee.Tools/wee.Ocr/需求与设计.md)：wee.Ocr 的需求、选型、架构与实测数据。
- `wee.Memo/` 下含需求描述 / 开发设计 / 开发计划三份文档。

## 许可证

[GPL-3.0](LICENSE)。wee.Ocr 内嵌的第三方组件（Sdcb.SimdPaddleOCR 系列 Apache-2.0、PaddlePaddle 模型资产、Sdcb.SimdCodecs MIT）见 [wee.Tools/wee.Ocr/THIRD-PARTY-NOTICES.md](wee.Tools/wee.Ocr/THIRD-PARTY-NOTICES.md)。