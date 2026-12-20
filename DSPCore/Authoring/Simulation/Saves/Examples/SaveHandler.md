# SaveHandler

本场景用于注册 DSPCore 模组存档处理器。简单对象优先用 `mod.SaveAuto`，需要直接控制二进制读写时再用委托或 `ICoreSaveHandler`。

## 适用时机

- 模组需要随游戏存档保存自己的状态。
- 希望在加载没有本模组数据的存档时获得初始化回调。
- 简单状态类有无参构造函数，希望 DSPCore 直接创建并注册。

## 关键参数

- `mod`：插件绑定后得到的 `ModContext`。
- `CoreSaveField`：自动 schema 中的稳定字段 tag。
- `mod.SaveAuto<TState>(...)`：创建并注册带无参构造函数的自动 schema 状态对象。
- `ICoreSaveHandler.Export`：写出模组数据。
- `ICoreSaveHandler.Import`：读入模组数据。
- `ICoreSaveHandler.IntoOtherSave`：进入无本模组数据存档时重置状态。
- `legacyDspModSaveImport`：需要读取旧 DSPModSave `.moddsv` 中缺失块时传入 `DspModSaveImport`；为 null 不做兜底。

## 运行时前提

在启动时从示例的 `Register`、`RegisterDelegates` 和 `RegisterHandler` 中选择一种。跨存档状态单独调用 `RegisterGlobal(mod)`，之后才能调用 `RecordProfileEvent()`。复杂或可变字段建议结合 `SaveBlockFormat`。

示例中的 `SelectedItemId` 随自动存档块读取，缺失时默认值为 0。`mod.OnProtoIdsRemapped` 在 Postload 后将它从存档编号转为本机编号。`Counter` 是数量，保持原值。若已在 `Import` 中使用 `Saves.CurrentProtoIdRemap` 处理同一字段，请省略该字段的回调转换。

## 常见误用

- 不要漏写格式版本。
- 不要给自动 schema 字段使用临时 tag；tag 改名等同于新字段。
- 需要构造参数或注册前预填默认值时，不要用无参短入口，改用 `mod.SaveAuto(state)`。
- 不要在 `IntoOtherSave` 中保留上一份存档的运行时状态。

代码示例见 `SaveHandlerExample.cs`。
