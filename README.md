# wee

个人 Windows 桌面小工具合集。一个仓库承载多个相互独立的小程序，统一深色主题、统一单实例与托盘约定，按需取用。

## 项目一览

解决方案 `wee.sln` 含 8 个项目：

| 项目 | 框架 / UI | 功能 |
| --- | --- | --- |
| **wee.Launcher** | net8.0-windows · WPF + WinForms | **主程序**：`Alt+Space` 呼出的快速启动器，托盘常驻；剪切板历史、窗口置顶高亮、阻止休眠 |
| **wee.UI** | net8.0-windows · WPF 类库 | 共享深色主题画刷（`Themes/Colors.xaml`），被各 WPF 工具引用 |
| **wee.Calculaper** | net8.0-windows · WPF | 独立计算器（Jace 表达式引擎） |
| **wee.JsonTool** | net8.0-windows · WinForms | JSON 处理工具 |
| **wee.Guid** | net8.0-windows · WPF | GUID 生成器，打开即生成，D/B/N 三种格式各大小写共 6 行逐行可复制 |
| **wee.TodoList** | net8.0-windows · WPF + WinForms | 桌面待办：悬浮图标 + 详情窗口 + 编辑弹窗，SQLite 持久化 |
| **wee.Memo** | net8.0-windows · WPF + WinForms | 桌面便笺：主列表 + 多实例便笺，富文本、固定到桌面、颜色标记，SQLite 持久化 |
| **wee.Ocr** | net10.0-windows · WPF | 图片转文字：本机离线 OCR，中英文 + 符号，用完关窗即退出 |

## wee.Ocr · 图片转文字

把一张图片里的文字识别成可复制的纯文本，**全过程在本机完成、不联网**，识别中英文与常见标点符号。工具按需启动，关窗即退出，不常驻、不监听剪贴板、空闲零占用。

引擎为纯托管 [Sdcb.SimdPaddleOCR](https://github.com/sdcb/SimdPaddleOCR) + PP-OCRv6 Small 模型（内嵌于程序集，无原生依赖、无 VC++ 运行库前置条件）。

**用法**：先用系统截图（`Win+Shift+S`）截到剪贴板再启动本工具，会自动导入并识别；也可以拖放图片文件、`Ctrl+V` 粘贴、`Ctrl+O` 打开。左侧原图可滚轮缩放 / 拖动平移，右侧文本只读可选中，一键复制全部。

| 快捷键 | 动作 |
| --- | --- |
| `Ctrl+O` | 打开图片 |
| `Ctrl+V` | 粘贴剪贴板图片 |
| `Ctrl+Shift+C` | 复制全部文本 |
| `Ctrl+R` | 重新识别 |
| `Ctrl+0` | 图片恢复自适应缩放 |
| `Esc` | 关闭窗口 |

支持 PNG / JPEG / BMP / GIF / TIFF / WebP，自动纠正手机照片 EXIF 方向。按钮栏「GPU 加速」开关可在 Auto（有 GPU 用 GPU、无 GPU 用 CPU）与强制 CPU（省内存）之间切换。

> 运行 wee.Ocr 需预装 **.NET 10 桌面运行时**（框架依赖发布）；其余项目为 .NET 8。发布目录约 35.6 MB。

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