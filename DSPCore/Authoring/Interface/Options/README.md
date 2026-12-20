# 配置项

Options 模块让模组声明简单配置项，由 DSPCore 统一绑定到 BepInEx `ConfigFile`，并提供原版设置窗口内的 DSPCore 分页。公开表面包含 `mod.OptionsPage(...).Section(...)` 页面上下文入口、`mod.OptionsScope()` 模组作用域注册表、`String`、`Bool`、`Int`、`Float`、`Enum`、`IntRange`、`FloatRange` 短入口、底层字符串注册、设置页面描述、设置版本描述、配置导入/导出和 `Options.OpenWindow()`。

## 整数与枚举直绑

从已绑定的模组上下文取得设置分区。对已有的整数或枚举配置调用 `BindExisting`，保留原类型、当前值、分区、键和文件说明。新键用 `BindInt` 和 `BindEnum` 获取实时句柄。新建枚举配置沿用字符串名称存储。

```csharp
var section = mod.OptionsSection("Display").ForSettingsPage();
var rows = section.BindInt("Rows", 3, "Number of rows in the panel.",
    new OptionUi { Tooltip = "Display.Rows.Help" });
var mode = section.BindEnum("Mode", DisplayMode.Normal, "Layout mode.");
```

绑定时 `description` 用作 `.cfg` 注释。界面提示单独读取 `OptionUi.Tooltip` 或 `rows.Tooltip`。清空提示后隐藏帮助文字，保留文件注释。见[示例](Examples/OptionRegistrationExample.cs)。

## 这个模块带来什么便利

- 模组可以在作者侧声明配置项，不需要拿到 DSPCore 插件实例。
- 配置项按所属模组 GUID 隔离：不同模组可以使用相同的配置分区、配置键和页面 ID，互不覆盖配置值、页面描述、版本和变更监听。
- 通过 `mod.OptionsPage(...)` / `OptionSection` 或 `ModContext` 注册时自动带上页面所属模组 GUID；直接操作注册表时可用 `mod.OptionsScope()` 取得稳定的模组作用域视图。
- `mod.OptionsSection(...)` 在插件提供 BepInEx `ConfigFile` 时自动绑定该文件。
- 简单配置可以用 `Options.Bool(...)`、`Options.IntRange(...)`、`Options.Enum(...)` 这类短入口一次完成注册和读取；同一设置页面下有多行配置时，先用 `mod.OptionsPage(...).Section(...)` 固定页面和分区，再在 `OptionSection` 上调用同名短入口。
- 需要显示名、排序或重置按钮时，仍用同名方法传入 `OptionUi`；页面上下文会自动携带 `PageId`。
- DSPCore 启动后会绑定已注册配置项；启动后新增的配置项也会立即绑定。
- DSPCore 运行时尚未绑定配置文件时，短入口会返回 descriptor 默认值，不会给作者返回空字符串。
- 原版设置窗口末页的「模组设置」分页采用类似 Tutorial 的双栏布局：左侧按模组分组列出已注册模组及条目数，右侧滚动展示所选模组的配置项，切换时顶部滑块沿用原版动画，模组设置内容按原版分页的节奏淡入。
- **默认不侵入原版设置页**：`OptionUi.ShowInSettingsPage` 默认为 `false`。只有模组作者显式开启（`new OptionUi(...) { ShowInSettingsPage = true }`、对句柄链式调用 `.ShowInSettings(...)`，或使用 `section.ForSettingsPage()`），该配置项才会出现在原版「模组设置」页中；未开启的配置项依然享受强类型 `.cfg` 持久化、导入导出、`Changed` 通知以及直接绑定到模组自定义面板（或 `UiOptionPanelWindow`）。
- 底层按真实强类型（`bool`/`int`/`float`/`double`/`string`）绑定 BepInEx `ConfigEntryBase`，并支持通过 `BindExisting(ConfigEntry<T>, ...)` 直接托管模组已有公开强类型配置项，避免字符串类型冲突。
- 联机或存档兼容检查可以读取 `OptionVersionDescriptor`。
- 需要复制、保存或跨系统传递设置时，可以导出结构化快照或文本快照，再导回当前已注册配置项。

## 功能：短入口注册并读取

```csharp
bool enabled = Options.Bool("Example", "Enabled", true, "Enable example feature.");
int rowCount = Options.Int("Example", "Rows", 2, "Build bar row count.");
float scale = Options.Float("Example", "Scale", 1.0f, "UI scale.");
string mode = Options.String("Example", "Mode", "Normal", "Example mode.");
ExampleMode displayMode = Options.Enum("Example", "DisplayMode", ExampleMode.Normal, "Example display mode.");
int maxRows = Options.IntRange("Example", "MaxRows", 3, "Maximum rows.", minimum: 1, maximum: 6);
float opacity = Options.FloatRange("Example", "Opacity", 0.8f, "Panel opacity.", minimum: 0.2f, maximum: 1.0f, step: 0.05f);
```

这些方法会先注册配置项，再返回当前值。适合普通开关、数字、文本、枚举下拉和范围滑条配置。

同一设置页里有多行配置时，推荐先创建页面上下文，避免每行重复传 `pageId` 和 `section`：

```csharp
OptionSection settings = mod
    .OptionsPage("Example Settings", pageId: "settings")
    .Section("Example");

bool enabled = settings.Bool("Enabled", true, "Enable example feature.");
int maxRows = settings.IntRange("MaxRows", 3, "Maximum rows.", minimum: 1, maximum: 6);
```

如果同一页面下偶尔需要跨配置分区，可以直接在 `OptionPage` 上调用同名方法并显式传入 `section`。

需要更细展示控制时，仍使用同名短入口，只额外传入 `OptionUi`：

```csharp
bool enabled = settings.Bool(
    "Enabled",
    true,
    "Enable example feature.",
    new OptionUi(DisplayName: "Enable Example")
    {
        Order = 10,
        CanReset = true
    });
```

`OptionUi.PageId` 控制原版设置窗口内的 DSPCore 分页里的分组；使用 `OptionPage` 或 `OptionSection` 时，页面 ID 由上下文覆盖。`OptionUi.DisplayName` 控制玩家看到的行标题；`OptionUi.Order` 控制同页内排序；`OptionUi.CanReset` 控制是否显示 Reset 按钮。没有这些需求时继续使用最短重载。

## 功能：按模组隔离配置项

```csharp
// alphaMod 和 betaMod 分别由两个插件绑定。
OptionSection alpha = alphaMod
    .OptionsPage("Alpha Settings", pageId: "settings")
    .Section("config");
OptionSection beta = betaMod
    .OptionsPage("Beta Settings", pageId: "settings")
    .Section("config");

var alphaMessage = alpha.BindBool("ShowMessageBox", true, "Alpha message toggle.");
var betaMessage = beta.BindBool("ShowMessageBox", false, "Beta message toggle.");

OptionRegistry alphaScope = alphaMod.OptionsScope();
bool alphaValue = alphaScope.GetBool("config", "ShowMessageBox", true);
```

`mod.OptionsPage(...)`、`OptionPage` 和 `OptionSection` 会把页面所属的 `OwnerModGuid` 写到注册的配置项上。`OptionRegistry` 内部按 `(OwnerModGuid, Section, Key)` 索引配置项，按 `(OwnerModGuid, PageId)` 索引页面，按 `OwnerModGuid` 索引设置版本。`mod.OptionsScope()` 返回按模组过滤的快照和查询视图，导出/导入也只作用于该模组注册的配置项。

`mod.OptionsSection(...)` 自动绑定插件配置文件，保留原分区名。模组共用 DSPCore 文件时，分区名为 `guid.section`。只传分区和键的旧查询优先读取无归属条目，其次读取最先登记的模组。遇到重名键时请通过模组作用域查询。

## 功能：配置导入和导出

```csharp
string text = Options.ExportText();
OptionImportReport report = Options.ImportText(text);
```

`ExportValues()` 会返回带 `OwnerModGuid` 的 `OptionValueSnapshot` 集合，适合给其他系统直接消费；在模组作用域注册表上调用时只导出该模组的配置项，全局调用会导出所有配置项并保留每个配置项的所属模组。`ExportText()` 会生成可复制、可保存的文本，带所属模组的条目会追加一列 Base64 编码的模组 GUID，旧的三列文本仍可导入。`ImportText(...)` / `ImportValues(...)` 只会写入当前已经注册并已绑定到 BepInEx config 的配置项；作用域导入会按快照所属模组定位条目。未知 key、格式错误行或当前无法写入的项会进入 `OptionImportReport.SkippedKeys`。

## 功能：直接托管已有强类型 ConfigEntry 与 Double 配置

如果模组已经通过 BepInEx `Config.Bind<T>` 暴露了公开强类型字段（例如 `public static ConfigEntry<double>` 给其他模组读取），可以直接托管到 DSPCore 设置页，无需转为字符串或维护副本：

```csharp
var section = mod.OptionsSection("config", "MyMod");
var speed = section.BindExisting(MySpeedEntry, new OptionUi(DisplayName: "速度倍率") { CanReset = true });
var level = section.BindExisting(MyLevelEntry, minimum: 1, maximum: 5, new OptionUi(DisplayName: "等级"));
var ratio = section.BindDouble("Ratio", 0.25d, "双精度倍率", new OptionUi(DisplayName: "倍率"));
```

`OptionRuntime` 会直接复用原 `ConfigEntry<T>` 实例并与之双向同步，同时原 `.cfg` 分区、键名与类型完全不变。

## 功能：打开原版设置窗口内的 DSPCore 分页

```csharp
Options.OpenWindow();
```

原版设置窗口末页的「模组设置」分页采用左侧模组列表 + 右侧滚动配置区的双栏布局：`Bool` 使用复选框，`Enum` 使用下拉框，`IntRange` / `FloatRange` / `DoubleRange` 使用滑条，`String`、`Int`、`Float` 和 `Double` 使用输入框。窗口必须在 `UIRoot` 初始化后打开；作者代码可以从自己的按钮、快捷键或 UI 回调调用 `Options.OpenWindow()`。`Options.OpenGlobalSavesWindow()` 只保留源码兼容，不再创建玩家窗口。

## 配置项展示与条件元数据

`UiOptionPanelWindow` 和原版设置页会读取同一份描述。自建下拉框可用 `combo.WithOptionEntry(mode)` 绑定 `BindChoice` 的结果，窗口销毁时自动退订。

```csharp
var mode = section.BindChoice("Mode", "auto", new[]
{
    new OptionChoice("auto", "自动"),
    new OptionChoice("manual", "手动")
}, "运行模式");
mode.Tooltip = "选择自动或手动运行。";
mode.EnabledWhen = () => !Multiplayer.IsMultiplayerActive;
mode.VisibleWhen = () => true;
mode.ReadOnlyWhen = () => false;

var rate = section.BindPercent("Rate", 0.25f, "处理比例", step: 0.05f);
rate.DisplayName = "处理比例";
```

`OptionEntry<T>` 提供 `Choices`、`DisplayName`、`Tooltip`、`Format`、`EnabledWhen`、`VisibleWhen`、`ReadOnlyWhen` 七个元数据成员；写入后落到同一条配置描述，原版设置窗口的「模组设置」分页与作者自定义 `UiWindow` 控件读取同一份描述。`BindChoice` 注册离散选择项，候选项可带显示名称，界面显示名称、写回原始值；`BindPercent` 注册 0..1 的比例配置，默认按 `P0` 显示为百分比并按 `0.05`（5%）步进对齐。`EnabledWhen` 返回 false 时两处控件都不可编辑（例如联机时用 `() => !Multiplayer.IsMultiplayerActive` 禁用），`VisibleWhen` 返回 false 时隐藏该项，`ReadOnlyWhen` 返回 true 时保持显示但禁止编辑；条件抛出异常时按可用、可见、可编辑处理并记录警告。

`OptionUi` 也携带同样字段，直接调用 `Options.Bool(...)` 等短入口时可用对象初始化器一次声明；`Format` 同时作用于滑条标签，`Choices` 显示名称同时作用于下拉框与离散滑条。条件会在分页或面板打开、切换与重建时求值；运行中修改配置值或 `OptionEntry` 元数据时，原版「模组设置」分页、`UiOptionPanelWindow` 与 `UiWindow` 绑定控件会刷新可见性、可用性和提示，自建下拉框绑定 `WithOptionEntry` / `SetOptionEntry` 也会同步刷新。依赖非配置外部状态的控件仍由作者在状态变化后重建。

配置项的描述若为本地化键，绑定 `.cfg` 时会按当前语言翻译，缺失翻译则保留原键文本。原版设置页与 `UiOptionPanelWindow` 会按换行后的实际行数计算长提示行高，避免多行提示与下一行控件重叠。`Float` / `Double` 写入会拒绝 `NaN`、`Infinity` 和 `-Infinity`；非法输入框值会回滚为当前值，滑条步进纠正不会因同步重入重复提交。`OptionEntry<T>.Changed` 逐个隔离订阅者异常，单个订阅者抛错不会阻断其他订阅者或缓存更新。

`Enum` 下拉同时识别 `Choices` 与 `ChoiceOptions`：只有 `ChoiceOptions` 时仍显示下拉框，两者并存时按同一索引取显示名称并写回对应的原始值。非法数字 `Format` 会回退到默认格式，不会因单个模组的声明错误在切换分页时中断其他模组的设置页；范围滑条遇到非有限上下界会归一化为有限范围，非法输入和步进不会写入 `NaN` 或 `Infinity`。


## 边界

- 底层按 `ConfigEntryBase` 绑定真实强类型（`Bool`/`Int`/`Float`/`Double` 等），并自动复用同文件同键已有条目；枚举和文本仍按字符串序列化存储。
- 配置行直接挂在原版设置窗口的 DSPCore 分页；按键行直接注入原版按键页，由原版 UIKeyEntry 和 overrideKeys 处理。
- `Int` / `Float` 输入非法时会回滚为当前配置值；range 滑条会按最小值、最大值和步进值写回。
- `mod.OptionsPage(...)` 会注册页面并返回上下文；`Options.RegisterPage(...)` 仍保留给只想登记页面 descriptor 的旧调用。
- `OptionUi.Order` 只影响窗口里的同页排序，不改变配置加载顺序。
- Reset 按钮只写回 descriptor 默认值，不执行迁移、重启或自定义副作用。
- 文本导出格式用于 DSPCore 自己的 `ImportText(...)` 回读，不作为人工编辑格式承诺。
- 导入只覆盖已注册配置项，不会创建新的配置 descriptor。
- 配置 key 应保持稳定，避免玩家本地配置失效。
- 不同模组相同 `Section` 和 `Key` 的配置项彼此隔离；普通无归属注册的 `Options.GetString(...)` 等旧入口保持兼容，单个匹配时会解析到该作用域配置项，多个模组使用相同 `Section` 和 `Key` 时应通过对应的 `mod.OptionsScope()` 或页面/分区上下文查询。
- `OptionRegistry.GetAll()`、`GetPages()`、`GetVersions()` 返回快照集合；全局注册表返回所有配置项，作用域注册表只返回该模组条目。
- `OptionRegistry.Register` 及各 `Options` 快捷声明入口拒绝为空白或 null 的 `Section` / `Key`，校验在替换已有描述前完成。注册和查询会 Trim 所属模组 GUID；空分区、空键或缺失项查询返回空字符串或默认值，`SetString` 返回 `false`，不会抛出异常。

## 示例

- `Examples/OptionRegistration.md`
- `Examples/OptionRegistrationExample.cs`

`OptionEntry<T>.Value` 直接读取类型化缓存。配置变化、导入或重新绑定文件时刷新。每帧取值请复用已绑定的句柄。
