项目名：wee.Guid
GUID 快速生成小工具，配合 wee.Launcher 用——原来每次要拿 GUID 都得开终端敲命令。
WPF，主题色直接复用 wee.UI/Themes/Colors.xaml。

--------
界面：一个窗口，打开就已经生成好，六种常用写法一行一种
    D（带连字符）/ B（花括号）/ N（无连字符）三种各配小写与大写，共 6 行
    每行 = 格式名（SemiBold）+ 只读文本框 + 右侧「复制」按钮，行距 4px
    点一下 = 整段选中，可 Ctrl+C，也可右键用系统菜单复制；已经聚焦后再点一下交回原生
            （放光标、拖选局部、双击选词、三击选行都还在）
    底部：左侧状态提示（只报格式名，不重复制一遍 GUID），右侧「重新生成」「关闭」；Esc 等同关闭
    宽度靠 MinWidth=520 撑：探针实测不加的话最长那行只剩 4 的余量，长提示也会被按钮挤掉
窗体：无边框、不能最大化/最小化、不能拖拽缩放；大小用 SizeToContent 自适应，把文本显示全为准

--------
实现要点
- 位置在 `wee.Tools/wee.Guid/`，同层的 JsonTool 在 `wee.Tools/wee.JsonTool/`——两个目录名都带
  `wee.` 前缀，跟项目名、sln 里的条目一致。
- **"点一下先全选、马上又掉全选（闪一下）"这个坑别再退回 `GotFocus → SelectAll` 一行解决**：
  那一次 SelectAll 确实执行了（探针实测 `SelectionLength=36`），但紧接着 TextBox 处理这次鼠标
  输入时把选区收成空光标（探针里模拟 `Select(5,0)` 后 `SelectionLength=0`），全选只活一帧。
  现在的做法：`PreviewMouseLeftButtonDown` 里判断"这个框还没拿到键盘焦点 && 是单击"，就自己
  `Focus()+SelectAll()` 并把事件 `Handled=true`（不让它去放光标）；已聚焦/双击/三击直接 return
  留给原生。另配 `PreviewMouseMove` 记下是否真拖过（超过 `SystemParameters.MinimumHorizontalDragDistance`
  就不许再覆盖用户选区），`PreviewMouseLeftButtonUp` 在没有拖过的情况下补一次全选兜底。
- **命名空间陷阱**：本项目命名空间就是 `wee.Guid`，在其中裸写 `Guid.NewGuid()` 会把 `Guid`
  解析成命名空间 `wee.Guid`（CS0118 "Guid 是命名空间但被当作类型使用"）。代码里用
  `using GuidType = global::System.Guid;` 起别名，别改成裸 `Guid`。
- 剪切板是全局独占资源，别的进程占着时 `Clipboard.SetText` 会抛；重试 3 次 / 20ms，
  与 wee.Launcher 的剪切板处理保持一致。
- 按钮样式是窗口资源里自带的 `ToolButton`（扁平、悬停描 Accent）。默认 Button 的浅色渐变
  放在暗色卡片上很脏，但没去改共享主题——Colors.xaml 是四个程序共用的。
- 图标：`GUID.ico` 放项目根 + csproj 里 `<ApplicationIcon>GUID.ico</ApplicationIcon>`，跟 JsonTool 一样；
  `Assets/GUID.png`（256×256）只是源图，代码不引用（JsonTool 的 Assets/JsonTool.png 同样没人引用）。
  XAML 里别写 `Icon="pack://application:,,,/GUID.ico"`——大写文件名在 WPF 资源表里查不到，实测
  `IOException: 找不到资源"guid.ico"`，窗口初始化直接抛；无边框窗体的任务栏/Alt-Tab 图标本来就取 exe。
  Launcher 的应用卡片图标走 `Icon.ExtractAssociatedIcon(exe)`，实测从新 exe 拿到 32×32、有实际像素，
  所以卡片显示的就是这个图标（那个 ico 里只有 256×256 一档，小尺寸是 GDI 缩出来的；要更利落就
  往 ico 里补 16/32/48 三档）。

--------
与 wee.Launcher 搭配
在 Launcher 的应用管理里加一条，路径填：
    仓库调试：D:\Code\raink\YWTools\wee.Tools\wee.Guid\bin\Release\net8.0-windows\wee.Guid.exe
    日常使用：`dotnet publish wee.sln -c Release` 后 D:\Program Files\wee.Guid\wee.Guid.exe
ShortKey 起个短的（g / guid），Alt+Space 一呼一招就能拿到。
复制出来的 GUID 会进 wee.Launcher 的剪切板历史（它的事件+轮询双通道捕获，见
dev-log/wee剪切板历史修复日志.md），所以贴完还能从历史里再捞。
