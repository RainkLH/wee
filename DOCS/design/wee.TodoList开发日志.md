# wee.TodoList 开发日志

> 基于现有代码（截至 2026-06-28）记录实际实现细节，作为 Claude Code 未来工作的上下文参考。

## 一、项目概要

| 项目 | 说明 |
|------|------|
| 路径 | `wee.TodoList/` |
| 框架 | WPF + .NET 8.0-windows |
| UI 主题 | 引用 `wee.UI` 项目，复用 `Colors.xaml` 暗色主题画刷 |
| 数据库 | SQLite（`sqlite-net-pcl` + `SQLitePCLRaw.bundle_e_sqlcipher`） |
| 数据路径 | `%LocalAppData%\wee\todo.db` |
| 图标位置 | `%LocalAppData%\wee\widget_position.json` |
| 启动行为 | 单例模式（Mutex），二次启动时通过 NamedPipe 通知已有实例打开详情窗口 |
| 窗口关系 | `DesktopIconWindow` 常驻桌面 → 打开 `DetailWindow`（单例） → 打开 `EditTodoWindow`（模态） |

## 二、实际代码文件清单

```
wee.TodoList/
├── App.xaml / App.xaml.cs                # 启动入口（单例、IPC、托盘）
├── GlobalUsings.cs                       # 全局 using 声明
├── wee.TodoList.csproj               # net8.0-windows, UseWPF+UseWindowsForms
├── Models/
│   ├── TodoItem.cs                       # 数据模型（INotifyPropertyChanged + SQLite 注解）
│   └── PriorityLevel.cs                  # 枚举：None=0, Low=1, Medium=2, High=3
├── Services/
│   ├── DatabaseService.cs                # SQLite 连接初始化、建表
│   ├── TodoService.cs                    # 任务 CRUD 业务封装
│   ├── IconPositionService.cs            # 桌面图标位置 JSON 持久化（静态方法）
│   └── AutoStartUpService.cs             # 开机自启注册表操作（静态方法）
├── ViewModels/
│   ├── IconViewModel.cs                  # 桌面图标的统计数字绑定
│   ├── DetailViewModel.cs                # 详情窗口：Tab 切换、分组、折叠
│   └── EditTodoViewModel.cs              # 新增/编辑窗口（复用同一 VM，IsNew 区分）
├── Views/
│   ├── DesktopIconWindow.xaml/.cs         # 桌面 52×52 悬浮图标
│   ├── DetailWindow.xaml/.cs             # 550×450 任务详情窗口
│   └── EditTodoWindow.xaml/.cs           # 新增/编辑弹窗（复用）
├── Controls/
│   ├── TodoItemCard.xaml/.cs             # 单条任务卡（CheckBox+标题+优先级+Tag+删除）
│   ├── DateGroupHeader.xaml/.cs          # 日期分组标题行（含折叠按钮）
│   └── MonthDayPicker.xaml/.cs           # 自定义月份+日期选择器（替代 DatePicker）
├── Converters/
│   └── PriorityColorConverter.cs         # 含 6 个 Converter（优先级色、布尔可见、Tab背景、字符串可见）
└── Assets/
    ├── todo.ico
    └── todo.png
```

## 三、与原始设计的差异汇总

以下是在实际编码过程中对 [开发设计文档.md](../wee.TodoList/开发设计文档.md) 做出的调整：

| # | 设计文档 | 实际实现 | 原因/说明 |
|---|----------|----------|-----------|
| 1 | `AddTodoWindow` + `AddTodoViewModel`（批量添加弹窗） | `EditTodoWindow` + `EditTodoViewModel`（单条新增/编辑复用） | 批量添加体验差，实际使用中逐条添加更自然；通过 `IsNew` 属性区分新增/编辑模式 |
| 2 | DatePicker 控件 | `MonthDayPicker` 自定义控件 | 内置 DatePicker 交互不佳，改为月份+日期双下拉框，月份显示"今年X月"/"明年X月"，滚动范围 7 个月 |
| 3 | 桌面图标显示 `"3/12"` 格式 | 分开两行：大号待办数 + 小号 "已完成: X" | 信息更清晰 |
| 4 | 折叠按钮用 `"▶"/"▼"` 或 `"👉"/"👇"` | 表情符号 `👊`（展开）/ `🖐`（折叠） | 视觉风格偏趣味化 |
| 5 | 右侧面板有关闭按钮 | 关闭按钮移到顶部标题栏 | 布局更紧凑，标题栏显示 "wee.TodoList" |
| 6 | 历史 Tab 按"已完成排下方"排序 | 按 `CompletedAt` 倒序 | 简化排序逻辑 |
| 7 | 无系统托盘 | 有 `NotifyIcon` 托盘图标（含"显示图标"/"查看待办"/"开机自启(注册/取消)"/"退出"菜单） | 方便后台常驻 |
| 8 | 无单例启动机制 | Mutex + NamedPipe IPC 实现单例 | 二次启动时通知已有实例打开详情窗口 |
| 9 | `ShowDialog` 模态弹窗 | EditTodoWindow 使用 `Topmost="True"` + `ShowDialog` 但它不是严格的 DialogResult 模式 | 通过 VM 中遍历 Application 窗口来设置 `DialogResult` 并关闭 |
| 10 | 图标右键菜单有"添加任务/打开详情/开机自启/退出" | 右键菜单只有"添加任务/打开详情" | 开机自启和退出移到托盘菜单 |
| 11 | 拖拽后位置自动记忆 | 只在 `MouseLeftButtonUp` 中保存（拖拽结束时），并带屏幕边界约束 | 防止图标被拖出屏幕 |

## 四、核心实现机制

### 4.1 应用启动与单例（App.xaml.cs）

**单例机制**：
1. 通过 `Global\wee.TodoList.Singleton` Mutex 检测是否已有实例运行
2. 如果是新实例：创建 NamedPipe 服务端，启动数据库，显示桌面图标和托盘
3. 如果是第二实例：通过 NamedPipe 客户端发送 `"SHOW_DETAIL"` 消息，已有实例收到后打开详情窗口，然后当前进程 `Shutdown()`

**数据库初始化**（同步等待）：
```csharp
// App.xaml.cs:27 - 注意：用了 .GetAwaiter().GetResult() 阻塞等待
Task.Run(() => dbService.InitializeAsync()).GetAwaiter().GetResult();
```

**启动顺序**：数据库初始化 → 加载图标位置 → 创建 IconViewModel → 显示 DesktopIconWindow → 异步刷新图标数据 → 创建托盘图标

**退出清理**：释放 Mutex、保存图标位置 `IconPositionService.Save()`、隐藏托盘图标、`Shutdown()`

### 4.2 数据模型（TodoItem.cs）

- 实现 `INotifyPropertyChanged`，所有属性 setter 都调用 `OnPropertyChanged()`
- `Priority` 变更时额外触发 `PriorityLabel` 属性变更通知
- `PriorityLabel` 是 `[Ignore]` 计算属性（不会存入 SQLite），返回"高/中/低/无"
- `CreatedAt` 默认值为 `DateTime.Now`
- `TargetDate` 默认值为 `DateTime.Today`

### 4.3 数据服务（TodoService）

**待办 Tab 查询逻辑**：
```csharp
// GetIncompleteItemsAsync: 今天及之后 + 所有未完成（含过期的未完成任务）
t.TargetDate >= today || !t.IsCompleted
```

**历史 Tab 查询逻辑**：
```csharp
// GetHistoryItemsAsync: 仅今天之前的（不含今天），不区分是否完成
t.TargetDate < today
```

**今日统计**：
- `GetTodayIncompleteCountAsync`: 目标日期 ≤ 今天且未完成的数量
- `GetTodayCompletedCountAsync`: 目标日期 = 今天且已完成的数量（注意：有个多余的分号 `;` 在代码中）

**已完成切换**：`ToggleCompleteAsync` — 反转 `IsCompleted`，完成时设置 `CompletedAt = DateTime.Now`，取消完成时置 null

### 4.4 桌面图标窗口（DesktopIconWindow）

**视觉规格**：52×52 像素，`WindowStyle="None"`, `AllowsTransparency="True"`, `Topmost="True"`, `ShowInTaskbar="False"`, `Background="Transparent"`

**布局**：Border (CornerRadius=10, Opacity=0.85) → StackPanel → 两个 TextBlock（待办数 + 已完成数）

**拖拽逻辑**（code-behind）：
- `MouseLeftButtonDown` → 记录起始点，双击则触发打开详情
- `MouseMove` → 鼠标移动超过 3px 阈值后调用 `DragMove()`
- `MouseLeftButtonUp` → 拖拽结束后做屏幕边界约束（限制在工作区内），保存位置

**BringToVisiblePosition**：检查图标是否在屏幕可见区域（各方向 20px 容差），不在则重置到右上角

**右键菜单**：通过 XAML `<Window.ContextMenu>` 定义，仅"添加任务"和"打开详情"两项

### 4.5 详情窗口（DetailWindow）

**布局结构**：
```
┌────────────────────────────────┬──────┐
│  wee.TodoList        [✕]  │      │  ← 标题栏（可拖拽，双击切换最大化）
├────────────────────────────────┤      │
│  [+]  共 X 项待办              │ 待办 │  ← 待办 Tab 显示加号和汇总，历史 Tab 隐藏
├────────────────────────────────┤      │
│  ┌─ 2026-06-26 (3项) [👊]──┐│ 历史 │
│  │  ☐ 标题    [高] tag  [✕]││      │
│  │  ☐ 标题    [中]      [✕]││      │
│  └────────────────────────────┘│      │
│  ┌─ 2026-06-25 (2项) [🖐]──┐│      │
│  │   (折叠隐藏)              ││      │
│  └────────────────────────────┘│      │
└────────────────────────────────┴──────┘
```

**关键特性**：
- 单例窗口：`static DetailWindow? _instance`
- `ShowOrActivate(todoService)` 静态方法：已存在则激活，不存在则创建新实例
- `RefreshIfOpen()` 静态方法：外部调用刷新数据（如 EditTodoWindow 保存后）
- Closing 时将 `_instance` 置 null
- 关闭按钮直接 `Close()` 并将 `_instance` 置 null
- `Loaded` 事件中调用 `CenterToScreen()` 居中
- 标题栏双击切换最大化/还原

**窗口尺寸**：550×450，Min=400×300，Max=800×600，`ResizeMode=CanResizeWithGrip`

### 4.6 详情 ViewModel（DetailViewModel）

**事件通知**：`static event DataRefreshed` — 数据刷新时触发，IconViewModel 订阅此事件来更新图标数字

**Tab 切换**：
- `ActiveTab` 变更时自动触发 `IsPendingTab` 和 `ShowAddButton` 属性变更
- `SwitchTabCommand` 带参数 "待办"/"历史"，相同 tab 不做任何操作

**分组逻辑** (`BuildGroups`)：
- 按 `TargetDate.Date` 分组
- 按键升序排列（同一天为一个 group）
- 待办 Tab：组内先未完成、再已完成，各自按 `CreatedAt` 倒序
- 历史 Tab：组内按 `CompletedAt` 倒序

**TodoGroup**：
- `DateLabel` = `Date.ToString("yyyy-MM-dd")`
- `IsCollapsed` 默认 `false`
- `ExpandIcon` = 展开时 `"👊"`，折叠时 `"🖐"`

**操作流**：
- 勾选完成 → `ToggleCompleteAsync` → `LoadDataAsync`（全量重载）
- 删除 → MessageBox 确认 → `DeleteAsync` → `LoadDataAsync`
- 新增/编辑 → 打开 EditTodoWindow（ShowDialog 阻塞）→ 关闭后 `LoadDataAsync`

### 4.7 编辑窗口（EditTodoWindow）

**复用模式**：通过 `EditTodoViewModel(service, source?)` 构造函数的 `source` 参数区分：
- `source` 为 null → 新增模式（`WindowTitle="新增任务"`, `IsNew=true`）
- `source` 不为 null → 编辑模式（`WindowTitle="任务详情"`, `IsNew=false`）

**布局**（380×300, Min=340×300, Max=560×420）：
```
┌────────────────────────────────┐
│  新增任务 / 任务详情      [✕]  │  ← 标题栏（可拖拽）
├────────────────────────────────┤
│  [MonthDayPicker]  [优先级▼]  │  ← 日期 + 优先级下拉
├────────────────────────────────┤
│  待办事项                       │
│  [输入框]                       │
├────────────────────────────────┤
│  备注                           │
│  [多行文本框]                   │
├────────────────────────────────┤
│                   [取消] [保存] │  ← 右下角按钮
└────────────────────────────────┘
```

**保存**（SaveAsync）：
- 空标题 → MessageBox 警告，不关闭
- 编辑模式：直接修改 `_original` 对象的属性并 `UpdateAsync`
- 新增模式：创建新 `TodoItem` 并 `InsertAsync`（注意是单条插入，不是批量）
- 保存成功后遍历 `Application.Current.Windows` 找到对应 EditTodoWindow 设置 `DialogResult=true` 并关闭

**取消**：设置 `DialogResult=false` 并关闭（无未保存确认，因为单条编辑模式下不太需要）

**注意**：EditTodoWindow 关闭通过 VM 中查找窗口的方式，而非 Window 自身处理 `DialogResult`。`CloseButton_Click` 调用 `CancelCommand.Execute(null)`。

### 4.8 自定义控件

#### MonthDayPicker

**双下拉框设计**：
- 左：月份选择器，显示"今年 X 月"/"明年 X 月"，使用 `Tag` 存储 `DateTime`（该月 1 日）
- 右：日期选择器，显示"X 日"，使用 `Tag` 存储 int（日期数字）
- 滚动范围：当前月往后 7 个月
- 依赖属性 `SelectedDate`，支持双向绑定，默认值 `DateTime.Today`
- 内部有 `_suppressEvents` 标志防止递归触发事件

#### TodoItemCard

**布局**：5 列 Grid
| 列 | 内容 |
|----|------|
| 0 (28px) | CheckBox（自定义模板，勾选时蓝色填充并显示勾号路径） |
| 1 (*) | 标题 TextBlock（完成时加删除线+灰色） |
| 2 (Auto) | 优先级标签 Border（背景色+文字色由 PriorityColorConverter 控制） |
| 3 (Auto) | Tag TextBlock（仅非空时显示，使用 StringToVisibilityConverter） |
| 4 (32px) | 删除按钮 "✕"（Command 绑定到父级 Window 的 DataContext.DeleteCommand） |

**交互**：
- `CompleteCheckBox_Click`：`e.Handled = true` 阻止默认 CheckBox 行为，通过 `FindVisualParent<DetailWindow>` 获取 DetailViewModel 执行 `ToggleCompleteCommand`
- `Border_MouseLeftButtonDown`：双击未完成任务触发编辑 `EditCommand`
- 删除按钮：通过 `RelativeSource AncestorType=Window` 绑定到 DetailViewModel 的 `DeleteCommand`

#### DateGroupHeader

**显示**：日期标签（yyyy-MM-dd）+ 任务数量 + 折叠/展开按钮
- 折叠按钮绑定到父级 Window 的 `DataContext.ToggleCollapseCommand`，`CommandParameter` 为当前 `TodoGroup`

### 4.9 Converters（PriorityColorConverter.cs）

共 6 个 Converter 类：

| Converter | 作用 |
|-----------|------|
| `PriorityColorConverter` | 优先级→颜色（高=红 #FF6B6B, 中=橙 #FFA500, 低=蓝 #4CC2FF, 无=灰），`ConverterParameter="bg"` 时返回半透明背景色 |
| `BoolToVisibilityConverter` | `true`→Visible, `false`→Collapsed |
| `BoolToVisibilityInverseConverter` | `true`→Collapsed, `false`→Visible |
| `TabActiveBgConverter` | 布尔值（IsPendingTab）→ 高亮/透明背景 |
| `TabInactiveBgConverter` | 布尔值（IsPendingTab）取反 → 高亮/透明背景 |
| `StringToVisibilityConverter` | 非空字符串→Visible, 空→Hidden |

### 4.10 其他服务

**IconPositionService**（静态类）：
- `Load()`：读取 JSON 文件反序列化为 `IconPositionData`，文件不存在或异常返回 null
- `Save(left, top)`：序列化并写入
- `GetDefaultPosition()`：计算桌面右上角位置（`WorkArea.Right - 60 - 56`, `WorkArea.Top + 20`）

**AutoStartUpService**（静态类）：
- `SetStartup()`：注册到 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`，键名 `wee.TodoList`，值=当前 exe 路径。路径未变时提示"已设置过"
- `CancelStartup()`：删除注册表键值
- `IsStartupEnabled()`：检查是否已注册

## 五、关键代码路径

### 用户操作 → 代码路径

```
桌面图标点击 → DesktopIconWindow.MouseLeftButtonDown (双击)
  → IconViewModel.OpenDetailCommand
  → DetailWindow.ShowOrActivate(todoService)
  → DetailViewModel 构造 → LoadDataAsync → DetailWindow.Show()

桌面图标拖拽 → Window_MouseLeftButtonDown → Window_MouseMove (DragMove)
  → Window_MouseLeftButtonUp → IconPositionService.Save()

"+"按钮 → DetailViewModel.OpenAddWindowCommand
  → new EditTodoViewModel(todoService) → new EditTodoWindow()
  → ShowDialog() → 保存后 LoadDataAsync

CheckBox 勾选 → TodoItemCard.CompleteCheckBox_Click
  → FindVisualParent<DetailWindow> → ToggleCompleteCommand
  → ToggleCompleteAsync → LoadDataAsync

双击任务项 → TodoItemCard.Border_MouseLeftButtonDown (e.ClickCount==2)
  → FindVisualParent<DetailWindow> → EditCommand
  → EditTodoWindow (编辑模式, 传入现有 TodoItem)

标题编辑 → EditTodoWindow → SaveCommand
  → EditTodoViewModel.Save()
  → InsertAsync (新增) / UpdateAsync (编辑)
  → 遍历窗口设置 DialogResult=true → Close()
  → DetailWindow.LoadDataAsync (刷新)
  → DetailViewModel.DataRefreshed 事件 → IconViewModel.RefreshAsync

托盘图标双击 → DetailWindow.ShowOrActivate()

第二实例启动 → TryAcquireSingleton 失败
  → NamedPipeClient 发送 "SHOW_DETAIL"
  → IPC Server 收到 → Dispatcher.Invoke → DetailWindow.ShowOrActivate
  → 当前进程 Shutdown()
```

## 六、数据流与事件链

```
TodoService (CRUD)
    ↑↓
DetailViewModel (数据+状态)
    ├─ LoadDataAsync() → BuildGroups() → ObservableCollection<TodoGroup>
    ├─ DataRefreshed 静态事件 ←────────── IconViewModel 订阅
    │      └─ IconViewModel.RefreshAsync() → 更新 TodayIncomplete/TodayCompleted
    └─ 操作命令 (ToggleComplete/Delete/Edit/OpenAddWindow/SwitchTab/ToggleCollapse)
         ↑
    ───── 绑定 ─────
         ↓
DetailWindow (View)
    ├─ ItemsControl → DateGroupHeader + TodoItemCard
    └─ EditTodoWindow (模态弹窗)
         └─ EditTodoViewModel → Save/Cancel
```

## 七、注意事项 & 已知问题

1. **`DetailViewModel.cs:25` 的 `GetTodayCompletedCountAsync`** 中有两个多余的分号 `;`（line 25），不影响功能但属于笔误。

2. **`GetIncompleteItemsAsync`** 的查询逻辑是 `TargetDate >= today || !IsCompleted`，意味着：所有未来任务（无论是否完成）+ 所有未完成任务（包括过去未完成的）。这与需求文档描述的"所有未完成任务（含今天及之前未完成的过期任务）"不完全一致——实际上未来已完成的任务也会出现在待办列表中。

3. **`GetTodayIncompleteCountAsync`** 使用 `TargetDate <= today` 而 `GetTodayCompletedCountAsync` 使用 `TargetDate == today`，两者对"今天"的定义不一致。

4. **EditTodoWindow 关闭方式**：VM 中通过 `foreach (Window win in Application.Current.Windows)` 查找窗口实例，如果同时存在多个 EditTodoWindow 可能会有问题（但实际上不会，因为 `ShowDialog` 是模态的）。

5. **NamedPipe IPC 服务端**：`App.xaml.cs:128` 中的 IPC 服务器在每次收到消息后都会新建一个 `DatabaseService` 和 `TodoService`，而不是复用已有的 `_todoService`。这意味着两个 DatabaseService 实例各自维护一个 SQLiteAsyncConnection。

6. **`DetailsViewModel`** 没有显式调用 `PropertyChanged` 来通知 `IsPendingTab` 变化到 UI。Tab 按钮的样式依赖 `IsPendingTab` 属性的绑定，但由于 `ActiveTab` setter 中调用了 `OnPropertyChanged(nameof(IsPendingTab))`，所以绑定工作正常。

7. **`UseWindowsForms`** 被设为 `true`，这是为了使用 `System.Windows.Forms.NotifyIcon` 来实现系统托盘图标。

8. **EditTodoWindow 没有未保存确认**：关闭编辑窗口（含新增模式）时如果用户有修改但未保存，不会有任何提示。这是有意为之——原始的批量添加弹窗设计（AddTodoWindow）才有未保存确认需求，改为单条编辑后该需求被移除。

9. **MonthDayPicker 初始日期为 `DateTime.Today`**（而非需求的"明天"）。`EditTodoViewModel` 构造时默认 `_targetDate = DateTime.Today.AddDays(1)` 会设置到绑定源，然后 MonthDayPicker 的双向绑定会被更新为明天。

10. **DesktopIconWindow 拖拽阈值**：移动超过 3px 才触发拖拽，可以通过调整这个阈值来改变拖拽灵敏度。
