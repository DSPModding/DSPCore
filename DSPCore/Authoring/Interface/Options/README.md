# 配置项

`page.ShowInSettings()` 返回一个新视图。通过该视图的分区绑定的选项都会显示在模组设置中，原页面保持不变。单项可用 `entry.HideFromSettings()` 隐藏。

Options 模块让模组在 `ModContext` 上声明强类型配置项，由 DSPCore 统一绑定到 BepInEx `ConfigFile`，并提供原版设置窗口内的 DSPCore 分页。作者入口集中在 `mod.OptionsPage(...)`、`mod.OptionsSection(...)` 以及分区上的 `Bind*` 方法；全部返回可链式配置的 `OptionEntry<T>`。公开静态 `Options` 只保留 `OpenWindow()` 和全局快照导入导出工具。

## 整数与枚举直绑

从已绑定的模组上下文取得设置分区。对已有整数或枚举配置调用 `BindExisting`，保留原类型、当前值、分区、键和文件说明；新键使用 `BindInt`、`BindEnum` 等 `Bind*` 方法获取实时句柄。

```csharp
var section = mod.OptionsSection("Display").ShowInSettings();
var rows = section.BindInt("Rows", 3, "Number of rows in the panel.")
    .Tooltip("Display.Rows.Help")
    .Order(10)
    .CanReset();
var mode = section.BindEnum("Mode", DisplayMode.Normal, "Layout mode.").DisplayName("Layout");
```

`description` 用作 `.cfg` 注释；界面提示通过 `.Tooltip(...)` 单独设置。清空提示后隐藏帮助文字，保留文件注释。见[示例](Examples/OptionRegistrationExample.cs)。

## 添加立即执行的按钮

```csharp
var section = mod.OptionsSection("Display");
var rows = section.BindInt("Rows", 3, "Number of rows.").ShowInSettings();
section.AddButton("copy-rows", "Example.CopyRows",
    () => UnityEngine.GUIUtility.systemCopyBuffer = rows.Value.ToString());
```

`section.AddButton(key, labelKey, onClick)` 会直接在模组设置页显示按钮。即使分区内只有按钮，也无需调用 `ShowInSettings()`。`labelKey` 可以是原版或模组翻译键，也可以直接写按钮文字。按钮继承页面和模组归属，同一模组在同一分区重复使用按钮键会替换标签和回调。配置值可以独立使用同名键。

点击一次立即调用一次 `onClick`。示例复制已生效的行数，未应用的编辑仍留在设置页。关闭窗口或销毁界面会丢弃待应用值，已执行的动作不会撤销。按钮没有配置值和重置项，不写入 `.cfg`，也不参与导入导出。回调异常会按所属模组记录。

## 这个模块带来什么便利

- 模组无需持有 DSPCore 插件实例即可声明配置项；`mod.OptionsPage(...)` / `mod.OptionsSection(...)` 自动携带当前模组归属，不再要求作者手填自身 GUID。
- 配置项按所属模组 GUID 隔离：不同模组可以复用相同的配置分区、配置键和页面 ID，值、页面描述、变更监听与元数据互不覆盖。
- `mod.OptionsSection(...)` 在插件提供 BepInEx `ConfigFile` 时自动将该分区绑定到模组独立 `.cfg` 文件。
- `OptionSection` 提供 `Bind*` 方法；全部返回 `OptionEntry<T>`，可直接流式配置显示名、提示、条件、排序、重置与设置页可见性，并通过隐式转换直接参与条件判断。
- 配置项默认隐藏，包括 `BindExisting` 托管的已有配置。通过 `page.ShowInSettings()` 或 `section.ShowInSettings()` 批量开启显示，也可以通过 `entry.ShowInSettings()` 单独开启。隐藏项仍支持持久化、快照、`OnChanged` 和自定义控件。
- 底层按真实强类型（`bool`/`int`/`float`/`double`/`string`）绑定 BepInEx `ConfigEntryBase`，并可通过 `BindExisting(ConfigEntry<T>, ...)` 直接托管模组已有的公开强类型配置项。
- 需要复制、保存或跨系统传递设置时，可导出结构化快照或文本快照，再导回当前已注册且已绑定的配置项。

## 功能：页面、分区与响应式句柄

`OptionSection` 提供以下绑定方法：`BindString`、`BindBool`、`BindInt`、`BindFloat`、`BindDouble`、`BindEnum<TEnum>`、`BindChoice`、`BindPercent`、`BindIntRange`、`BindFloatRange`、`BindDoubleRange`、`BindExisting`。这些方法先注册描述符，再返回当前值句柄。

```csharp
var settings = mod.OptionsSection("Example").ShowInSettings();

var enabled = settings.BindBool("Enabled", true, "Enable example feature.");
var maxRows = settings.BindIntRange("MaxRows", 3, (1, 6), "Maximum rows.");
var opacity = settings.BindFloatRange("Opacity", 0.8f, (0.2f, 1.0f), step: 0.05f);

bool enabledValue = enabled;       // 通过 implicit operator T 读取当前值
int maxima = maxRows + 1;          // 句柄可直接参与表达式
var subscription = maxRows.OnChanged(value => UnityEngine.Debug.Log(value));
```

调用 `page.Section(name)` 后在分区绑定。范围方法使用 `(key, defaultValue, (minimum, maximum), description, step)`，后两项可省略。`OnChanged` 返回独立的 `IDisposable`，在卸载时调用 `subscription.Dispose()`。

## 功能：流式配置 `OptionEntry<T>`

`OptionEntry<T>` 提供以下流式配置方法，全部返回当前句柄以便链式调用：

| 方法 | 作用 |
| --- | --- |
| `.DisplayName(name)` | 显示名称或本地化键 |
| `.Tooltip(text)` | 悬停提示文本或本地化键 |
| `.Format(fmt)` | 数值显示格式，例如 `"P0"` |
| `.Choices(params OptionChoice[])` | 离散候选项及显示名称 |
| `.EnabledWhen(fn)` | 返回 `false` 时禁用控件 |
| `.VisibleWhen(fn)` | 返回 `false` 时隐藏配置项 |
| `.ReadOnlyWhen(fn)` | 返回 `true` 时保持显示但禁止编辑 |
| `.Order(int)` | 同页排序值，越小越靠前 |
| `.CanReset(bool = true)` | 是否显示重置按钮 |
| `.ShowInSettings()` | 显式显示到原版模组设置分页 |
| `.HideFromSettings()` | 隐藏出原版模组设置分页，保留持久化与自定义绑定 |

```csharp
var mode = section.BindChoice("Mode", "auto", new[]
{
    new OptionChoice("auto", "自动"),
    new OptionChoice("manual", "手动")
}, "运行模式")
    .DisplayName("运行模式")
    .Tooltip("选择自动或手动运行。")
    .EnabledWhen(() => !Multiplayer.IsMultiplayerActive)
    .VisibleWhen(() => true)
    .ReadOnlyWhen(() => false)
    .Order(5)
    .CanReset()
    .ShowInSettings();

var rate = section.BindPercent("Rate", 0.25f, "处理比例", step: 0.05f)
    .DisplayName("处理比例")
    .Format("P0");
```

`BindChoice` 注册离散选择项，候选项可带显示名称，界面显示名称、写回原始值；`BindPercent` 注册 0..1 的比例配置，默认按 `P0` 显示为百分比并按 `0.05`（5%）步进对齐。`EnabledWhen` 返回 `false` 时两处控件都不可编辑；`VisibleWhen` 返回 `false` 时隐藏该项；`ReadOnlyWhen` 返回 `true` 时保持显示但禁止编辑。条件抛出异常时按可用、可见、可编辑处理并记录警告。

## 功能：按模组隔离配置项

```csharp
var alpha = alphaMod.OptionsSection("config", "Alpha Settings", pageId: "settings");
var beta = betaMod.OptionsSection("config", "Beta Settings", pageId: "settings");

var alphaMessage = alpha.BindBool("ShowMessageBox", true, "Alpha message toggle.");
var betaMessage = beta.BindBool("ShowMessageBox", false, "Beta message toggle.");
```

页面、分区和句柄自动把所属模组 GUID 写入配置描述。不同模组即使使用相同 `Section`、`Key`、`PageId` 也互不影响；查询应始终通过对应的 `mod` 上下文或句柄完成，不需要也不支持作者手填自己的 GUID。

`mod.OptionsSection(...)` 自动绑定插件配置文件，保留原分区名。没有专用文件的配置项使用 DSPCore 默认配置文件。

## 功能：配置导入和导出

```csharp
string text = Options.ExportText();
OptionImportReport report = Options.ImportText(text);

IReadOnlyList<OptionValueSnapshot> values = Options.ExportValues();
OptionImportReport valueReport = Options.ImportValues(values);
```

`ExportValues()` 返回带 `OwnerModGuid` 的 `OptionValueSnapshot` 集合；`ExportText()` 生成可复制、可保存的文本，带所属模组的条目会追加一列 Base64 编码的模组 GUID，三列文本仍可导入。`ImportText(...)` / `ImportValues(...)` 只会写入当前已经注册并绑定到 BepInEx config 的配置项；未知 key、格式错误行或当前无法写入的项会进入 `OptionImportReport.SkippedKeys`。导入不会创建新的配置描述符。

## 功能：直接托管已有强类型 ConfigEntry 与 Double 配置

如果模组已经通过 BepInEx `Config.Bind<T>` 暴露了公开强类型字段（例如 `public static ConfigEntry<double>`），可以直接托管到 DSPCore 设置页，无需转为字符串或维护副本：

```csharp
var section = mod.OptionsSection("config", "MyMod");
var speed = section.BindExisting(MySpeedEntry).DisplayName("速度倍率").CanReset().ShowInSettings();
var level = section.BindExisting(MyLevelEntry, 1, 5).DisplayName("等级").ShowInSettings();
var ratio = section.BindDouble("Ratio", 0.25d, "双精度倍率").DisplayName("倍率");
```

`BindExisting` 复用传入的 `ConfigEntry<T>`，即使分区另有默认文件，也保留原文件、分区、键名和类型。重复托管同一项或链式调整展示时不会创建副本或写入值。修改原项或任一句柄都会同步更新各句柄，每个有效订阅只收到一次变更。

## 功能：打开原版设置窗口内的 DSPCore 分页

```csharp
Options.OpenWindow();
```

原版设置窗口末页的「模组设置」分页采用左侧模组列表 + 右侧滚动配置区的双栏布局：`BindBool` 使用复选框，`BindEnum` / `BindChoice` 使用下拉框，`BindIntRange` / `BindFloatRange` / `BindDoubleRange` 使用滑条，`BindString` / `BindInt` / `BindFloat` / `BindDouble` 使用输入框。窗口必须在 `UIRoot` 初始化后打开；作者代码可从自己的按钮、快捷键或 UI 回调调用 `Options.OpenWindow()`。GlobalSaves 不提供玩家窗口，也没有全局存档设置窗口入口。

## 配置项展示与条件行为

`UiOptionPanelWindow` 和原版设置页读取同一份描述。自建下拉框可绑定 `BindChoice` 返回的句柄，窗口销毁时自动退订。

`OptionEntry<T>` 的流式元数据写入后落到同一份配置描述，原版「模组设置」分页与作者自定义 `UiWindow` 控件读取同一来源。`Format` 同时作用于滑条标签，`Choices` 用于下拉框与离散滑条；条件会在分页或面板打开、切换与重建时求值。运行中修改配置值或 `OptionEntry` 元数据时，原版「模组设置」分页、`UiOptionPanelWindow` 与绑定控件会刷新可见性、可用性和提示；依赖非配置外部状态的控件仍由作者在状态变化后重建。

配置项的描述若为本地化键，绑定 `.cfg` 时会按当前语言翻译，缺失翻译则保留原键文本。设置页会按换行后的实际行数计算长提示行高，避免多行提示与下一行控件重叠。`Float` / `Double` 写入会拒绝 `NaN`、`Infinity` 和 `-Infinity`；非法输入框值会回滚为当前值，滑条步进纠正不会因同步重入重复提交。`OptionEntry<T>.OnChanged(...)` 逐个隔离订阅者异常，单个订阅者抛错不会阻断其他订阅者或缓存更新。

`OptionDescriptor.Choices` 是唯一的候选列表，类型为 `OptionChoice[]`，每项同时提供原始值与可选显示名称；`BindEnum` 会以枚举名称生成候选项，`BindChoice` 与 `.Choices(...)` 可替换显示名称。`OptionDescriptor.ShowInSettings` 控制原版设置页可见性；`OptionDescriptor.Format` 的非法数字格式会回退到默认格式，不会因单个模组的声明错误在切换分页时中断其他模组的设置页；范围滑条遇到非有限上下界会归一化为有限范围，非法输入和步进不会写入 `NaN` 或 `Infinity`。

## 边界

- 底层按 `ConfigEntryBase` 绑定真实强类型（`Bool`/`Int`/`Float`/`Double` 等），并自动复用同文件同键已有条目；枚举和文本仍按字符串序列化存储。
- `OptionSection` 的 `Bind*` 全部返回 `OptionEntry<T>`，不再提供一次性返回裸值的 `String`/`Bool`/`Int` 等方法，也不需要重复的静态无主注册入口。
- `.Order(...)` 只影响同页排序，不改变配置加载顺序。重置按钮写回声明的默认值。
- `Options` 静态类只保留 `OpenWindow()` 与全局快照导入导出工具（`ExportValues` / `ExportText` / `ImportValues` / `ImportText`）；配置项注册、查询与作用域视图均通过 `mod` 上下文完成或为 `internal` 运行时设施。
- 文本导出格式只用于 DSPCore 自己的 `ImportText(...)` 回读，不作为人工编辑格式承诺；导入只覆盖已注册且已绑定的配置项。
- 配置 key 应保持稳定，避免玩家本地配置失效。不同模组的相同分区、键和页面 ID 彼此隔离；页面标题、页面 ID 与配置键为空白或 null 的注册会被拒绝。
- `OptionRuntime`/`OptionRegistry` 为内部运行时设施，不属于作者公开表面；测试可通过同程序集内部访问核对快照与隔离行为。

## 示例

- `Examples/OptionRegistration.md`
- `Examples/OptionRegistrationExample.cs`

`OptionEntry<T>.Value` 直接读取类型化缓存，配置变化、导入或重新绑定文件时刷新。每帧取值请复用已绑定的句柄。
