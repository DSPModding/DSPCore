# SaveHandler

简单对象优先用 `mod.Save.RegisterAuto`。需要直接控制二进制格式时，用 `mod.Save.Register` 注册读写回调，也可以直接传入现有对象的方法。

Use `mod.Save.RegisterAuto` for simple state. For a custom binary format, pass callbacks or existing instance methods to `mod.Save.Register`.

## 适用时机

- 模组需要随游戏存档保存自己的状态。
- 希望在加载没有本模组数据的存档时获得初始化回调。
- 简单状态类有无参构造函数，希望 DSPCore 直接创建并注册。

## 关键参数

- `mod`：插件绑定后得到的 `ModContext`。
- `CoreSaveField`：自动 schema 中的稳定字段 tag。
- `mod.Save.RegisterAuto<TState>(...)`：创建并注册带无参构造函数的自动 schema 状态对象。
- `mod.Save.Register(export, import)` 可直接复用已有方法，第三个参数可传入无参重置方法或 `SaveOptions` 配置回调。
- `SaveOptions.IntoOtherSave` 用于进入新游戏或缺少本模组数据时重置状态。
- `SaveOptions.LegacyDspModSaveImport` 可在缺块时从旧 DSPModSave `.moddsv` 导入，默认为 `null`。

## 运行时前提

在启动时从示例的 `Register`、`RegisterDelegates` 和 `RegisterHandler` 中选择一种。跨存档状态单独调用 `RegisterGlobal(mod)`，之后才能调用 `RecordProfileEvent()`。`RecordProfileEvent()` 用 `DspCore.SaveGlobal()` 保存所有模组的全局数据。复杂或可变字段建议结合 `SaveBlockFormat`。

Choose `Register`, `RegisterDelegates`, or `RegisterHandler` at startup. `RegisterHandler` returns the object whose methods handle export, import and reset. Call `RegisterGlobal(mod)` separately before `RecordProfileEvent()`, which calls `DspCore.SaveGlobal()` to save global data for all mods.

示例中的 `SelectedItemId` 用 `[CoreSaveProtoId(ProtoKind.Item)]` 标注，缺失时默认值为 0。`RecipesByItem` 的键和值分别按物品和配方转换，`CountsByItem` 只转换物品键。数量和 `Counter` 保持原值。`mod.Save.RegisterAuto` 读取时转换一次，`migrate` 已能使用本机编号。不要在 `mod.Save.OnProtoIdsRemapped` 中重复转换同一字段。

`mod.Save.RegisterAuto` reads `SelectedItemId` as an item ID and keeps its default of zero if absent. `RecipesByItem` maps item keys and recipe values independently. `CountsByItem` maps only its item keys. Quantities and `Counter` stay unchanged. `migrate` already receives local IDs. Avoid remapping the same fields again in `mod.Save.OnProtoIdsRemapped`.

## 常见误用

- 不要漏写格式版本。
- 不要给自动 schema 字段使用临时 tag；tag 改名等同于新字段。
- 需要构造参数或注册前预填默认值时，不要用无参短入口，改用 `mod.Save.RegisterAuto(state)`。
- 不要在 `IntoOtherSave` 中保留上一份存档的运行时状态。

代码示例见 `SaveHandlerExample.cs`。
