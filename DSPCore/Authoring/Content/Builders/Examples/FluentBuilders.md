# Fluent Proto Builders Scenario / 流式原型构建与 ModContext 示例

## 适用时机 / When to Use

希望像异星工厂一样直接用字符串键声明新物品、克隆原版建筑（带独立模型/速度）并跨模组引用原料，彻底避免手写大量 `PluginGuid` 与硬编码整数 ID 时，首选 `DspCore.Bind(this, ModKind.Standard)` + 流式构建器。

## 关键参数 / Key Parameters

- `DspCore.Bind(this, ModKind.Standard, assetsSubdir: "assets")`：自动绑定当前插件 GUID、插件目录下 `assets/` 资源根、程序集与 BepInEx `ConfigFile`。
- `data.CloneBuilding("quantum-assembler", sourceItemId: 2305, nameKey: "quantum.assembler")`：自动克隆原版制造台 Mk.III（2305）及其模型与预制体。
- `.Input("com.other.mod:super-alloy", 2)`：跨模组按字符串稳定键引用原料。

将芯片 PNG 以清单名 `ExampleMod.Icons.chip.png` 嵌入插件，并在 `assets/chip.png` 放置配方图标。配方耗时两秒，按建筑稳定键限定量子制造台。另一条配方可以调用 `RecipeType("quantum-forging")` 加入已登记的类型。

Embed the chip PNG in the plugin as `ExampleMod.Icons.chip.png` and put the recipe icon at `assets/chip.png`. The two-second recipe identifies the quantum assembler by its stable key. A later recipe can join the registered type with `RecipeType("quantum-forging")`.

## 科技与升级 / Technology and upgrades

玩家解锁 1303 后，科技页显示“量子工程”。研究需要 20 个引力矩阵（7200 × 10 ÷ 3600）。解锁量子芯片后，升级页会显示“量子强化”。该升级用 5 个芯片解锁，隐式前置 `quantum-tech` 不画跨页连线。两个页面各自使用独立坐标。

Quantum Engineering appears on the technology page after tech 1303 and costs 20 gravity matrices. Unlocking the chip reveals Quantum Upgrade on the upgrade page. It costs five chips and requires `quantum-tech` implicitly, avoiding a line across pages. Each page has its own coordinates.

## 常见误用 / Common Mistakes

- 对建筑模型使用 `CreateBuilding` 或 `CloneBuilding`，再调用 `ConfigurePrefab` 或 `ConfigureModel`。普通 `CloneItem` 只复制物品字段。
- 在 `DataUpdates` 中修改其他模组的数据时，可通过 `after: new[] { "com.other.mod" }` 声明显式先后顺序。
