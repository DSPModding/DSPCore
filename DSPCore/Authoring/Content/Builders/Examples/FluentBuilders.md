# Fluent Proto Builders Scenario / 流式原型构建与 ModContext 示例

## 适用时机 / When to Use

希望像异星工厂一样直接用字符串键声明新物品、克隆原版建筑（带独立模型/速度）并跨模组引用原料，彻底避免手写大量 `PluginGuid` 与硬编码整数 ID 时，首选 `DspCore.Bind(this)` + 流式构建器。

## 关键参数 / Key Parameters

- `DspCore.Bind(this)`：自动绑定当前插件 GUID、插件目录资源根、程序集与 BepInEx `ConfigFile`。
- `data.CloneBuilding("quantum-assembler", 2305).Name("quantum.assembler")`：自动克隆原版制造台 Mk.III（2305）及其模型与预制体。
- `.Input("com.other.mod:super-alloy", 2)`：跨模组按字符串稳定键引用原料。

把 `Example.Icons.dll` 与插件放在同一目录。将 `tab.png`、`chip.png`、`assembler.png` 和 `tech.png` 嵌入该 DLL 的 `icons/` 下。`Awake` 中登记分页和 `CreateProtos` 中创建原型共用同一个来源。配方耗时两秒，量子制造台和配方共用 `mod.RegisterRecipeType("quantum-forging")` 返回的类别，配方关闭手搓。

Ship `Example.Icons.dll` beside the plugin with `tab.png`, `chip.png`, `assembler.png` and `tech.png` embedded under `icons/`. The tab in `Awake` and the protos in `CreateProtos` share that source. Pass the category from `mod.RegisterRecipeType("quantum-forging")` to the quantum assembler and its two-second recipe. The recipe disables handcrafting.

## 科技与升级 / Technology and upgrades

玩家解锁 1303 后，科技页显示“量子工程”。研究需要 20 个引力矩阵（7200 × 10 ÷ 3600）。解锁量子芯片后，升级页会显示“量子强化”。该升级用 5 个芯片解锁，隐式前置 `quantum-tech` 不画跨页连线。两个页面各自使用独立坐标。

Quantum Engineering appears on the technology page after tech 1303 and costs 20 gravity matrices. Unlocking the chip reveals Quantum Upgrade on the upgrade page. It costs five chips and requires `quantum-tech` implicitly, avoiding a line across pages. Each page has its own coordinates.

## 常见误用 / Common Mistakes

- 对建筑模型使用 `CreateBuilding` 或 `CloneBuilding`，再调用 `ConfigurePrefab` 或 `ConfigureModel`。普通 `CloneItem` 只复制物品字段。
- 在 `ModifyProtos` 中修改其他模组的数据时，可通过 `mod.ModifyProtos(ModifyRecipes).After("com.other.mod")` 声明显式先后顺序。
