# 开发设计文档：wee - AlwaysOnTop 模块

## 1. 需求概述

为 `wee` 添加一个“窗口置顶”功能模块。通过全局快捷键切换当前活动窗口的置顶状态，并在置顶窗口周围显示彩色边框作为视觉反馈。

- **快捷键**: `Ctrl + Win + T` (使用 `NHotkey` 库)
- **配置**: 边框颜色、线宽通过配置文件（如 JSON/App.config）读取。
- **核心特性**:
  1. 窗口置顶/取消置顶。
  2. 高性能边框同步（支持 DPI 缩放）。
  3. 忽略鼠标点击（点击边框不影响操作目标窗口）。

---

## 2. 技术栈

- **框架**: .NET / WPF (C#)
- **第三方库**: `NHotkey.Wpf` (用于全局热键)
- **API 调用**: `User32.dll` (Win32 API)

---

## 3. 核心功能实现逻辑

### A. 窗口置顶逻辑 (Win32 Interop)

需要调用以下 API：

- `GetForegroundWindow`: 获取当前正在操作的窗口句柄。
- `GetWindowLong` / `SetWindowLong`: 读取/设置窗口样式（判断是否已置顶）。
- `SetWindowPos`: 执行 `HWND_TOPMOST` 或 `HWND_NOTOPMOST` 操作。

### B. 视觉边框实现 (The Border Overlay)

创建一个专门的 WPF Window (`HighlighterWindow.xaml`)：

1.  **窗口属性设置**:
    - `WindowStyle="None"`, `AllowsTransparency="True"`, `Background="Transparent"`.
    - `Topmost="True"`, `ShowInTaskbar="False"`.
2.  **样式交互**:
    - 设置扩展样式 `WS_EX_TRANSPARENT` 和 `WS_EX_LAYERED`，确保鼠标点击能够“穿透”边框窗口。
3.  **同步机制**:
    - 使用 `CompositionTarget.Rendering` 事件或高精度定时器。
    - 实时调用 `GetWindowRect` 获取目标窗口的物理坐标。
    - **关键点**: 必须考虑 **DPI 缩放**。使用 `VisualTreeHelper.GetDpi` 或物理像素转 WPF 单位逻辑，确保边框严丝合缝地贴在窗口边缘。

---

## 4. 详细实施步骤 (给 Agent 的指令)

### 第一步：定义 Win32 API 封装类

创建一个 `NativeMethods.cs` 类，封装 `SetWindowPos`, `GetWindowRect`, `GetForegroundWindow` 等函数。

### 第二步：实现置顶逻辑服务

创建 `AlwaysOnTopService.cs`:

1.  集成 `NHotkey` 注册 `Ctrl+Win+T`。
2.  逻辑逻辑：按下时获取当前窗口，切换其 `ExtendedStyle` 的 `WS_EX_TOPMOST` 位。
3.  维护一个 `Dictionary<IntPtr, HighlighterWindow>`，记录当前所有已置顶的窗口及其对应的边框实例。

### 第三步：开发边框渲染窗口

`HighlighterWindow.xaml` 结构：

- 容器为一个 `Canvas` 或空 `Grid`。
- 内部放置一个 `Border` 控件，通过 `Binding` 或后端代码读取配置文件的 `Color` 和 `Thickness`。

### 第四步：位置同步算法

```csharp
// 在同步循环中执行
NativeMethods.GetWindowRect(targetHandle, out var rect);
// 物理像素转WPF逻辑像素
double dpiScale = ...;
this.Left = rect.Left / dpiScale;
this.Top = rect.Top / dpiScale;
this.Width = (rect.Right - rect.Left) / dpiScale;
this.Height = (rect.Bottom - rect.Top) / dpiScale;
```

---

## 5. 配置文件结构 (JSON 示例)

在 `wee` 根目录或配置模块中加入：

```json
{
  "AlwaysOnTop": {
    "BorderColor": "#FF0078D7",
    "BorderThickness": 4,
    "Opacity": 0.8
  }
}
```

---

## 6. 注意事项

1.  **性能优化**: 当目标窗口关闭或最小化时，必须销毁或隐藏对应的 `HighlighterWindow`，防止内存泄漏。
2.  **多显示器支持**: 确保 `GetWindowRect` 获取的是全局坐标，并能跨显示器渲染。
3.  **Z-Order 冲突**: 边框窗口自身必须始终保持在所有窗口的最顶层（`HWND_TOPMOST`），且级别需高于目标窗口。
