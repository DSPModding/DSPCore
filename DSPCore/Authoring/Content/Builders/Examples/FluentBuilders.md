# Fluent Proto Builders Scenario / 流式原型构建与 ModContext 示例

## 适用时机 / When to Use

希望像异星工厂一样直接用字符串键声明新物品、克隆原版建筑（带独立模型/速度）并跨模组引用原料，彻底避免手写大量 `PluginGuid` 与硬编码整数 ID 时，首选 `DspCore.Bind(this)` + 流式构建器。

## 关键参数 / Key Parameters

- `DspCore.Bind(this, assetsSubdir: "assets")`：自动绑定当前插件 GUID、插件目录下 `assets/` 资源根、程序集与 BepInEx `ConfigFile`。
- `data.CloneBuilding("quantum-assembler", sourceItemId: 2305, zh: ..., en: ...)`：自动克隆原版制造台 Mk.III（2305）及其模型与预制体。
- `.Input("com.other.mod:super-alloy", 2)`：跨模组按字符串稳定键引用原料。

## 常见误用 / Common Mistakes

- `ConfigurePrefab` 和 `ConfigureModel` 仅适用于 `CloneBuilding` 返回的构建器（因为只有 `CloneBuilding` 会自动分配独立 `ModelProto` 克隆）。
- 在 `DataUpdates` 中修改其他模组的数据时，可通过 `after: new[] { "com.other.mod" }` 声明显式先后顺序。
