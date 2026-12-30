# wee UI 风格指南

基于 `wee.Launcher` 提取的深色主题 (Dark Theme) 设计规范，可以在您的“计算稿纸”以及其他工具中复用。

## 颜色规范 (Color Palette)

### 背景色 (Backgrounds)

- **Main Background (#2D2D2D)**: 用于应用主窗口、底层背景（如窗体主 Border）。
- **Card/Panel Background (#3C3C3C)**: 用于列表项 (ListViewItem)、搜索面板等内部卡片元素的背景。
- **Hover Background (#4A4A4A)**: 鼠标悬浮时的反馈背景色。
- **Selected Background (#3A3A4A)**: 列表项等被选中时的背景色。

### 文本与图标颜色 (Foregrounds & Icons)

- **Primary Text (#E0E0E0)**: 主行文本、标题、输入框文字。
- **Secondary Text/Icon (#888888)**: 辅助说明文本、副标题、未激活状态的图标。
- **Tertiary Text (#A0A0A0)**: 次要操作按钮文本（如“目录”按钮）。

### 强调与状态色 (Accents & States)

- **Accent (Primary) (#4CC2FF)**: 强调色。用于主操作按钮文字、光标颜色 (CaretBrush)、选中状态下的边框 (BorderBrush)。
- **Danger (#FF6B6B)**: 危险/警告操作。用于“删除”等毁灭性操作的按钮。

## 布局与效果样式规范

- **圆角 (CornerRadius)**:
  - 主窗体背景：`12`
  - 内部次要元素（如搜索框、卡片式列表项）：`6` - `8`
- **阴影 (DropShadow)**:
  - 推荐外阴影参数: Color `#000000` (Black), Opacity `0.5`, BlurRadius `16`, ShadowDepth `2`

---

## 在新项目中使用该主题资源

我已为您抽离出了一个独立的 WPF 类库项目 `wee.UI`。
在您构建“计算稿纸”等新应用时，只需要：

1. 引用 `wee.UI` 这个项目。
2. 在新应用项目（例如 wee.Calculaper）的 `App.xaml` 中全局引入颜色字典：

```xml
<Application.Resources>
    <ResourceDictionary>
        <ResourceDictionary.MergedDictionaries>
            <ResourceDictionary Source="pack://application:,,,/wee.UI;component/Themes/Colors.xaml" />
        </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
</Application.Resources>
```

3. 随后便可以在各个 Window 和 UserControl 中直接使用名称，如：

```xml
<Border Background="{DynamicResource BgDarkBrush}" CornerRadius="12">
    <TextBlock Foreground="{DynamicResource TextPrimaryBrush}" Text="Hello World"/>
</Border>
```
