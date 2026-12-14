# Builders（流式原型构建器与字符串稳定 ID 联动）

`Builders` 在 `ProtoPhaseContext` 上提供类似异星工厂（Factorio）的**字符串 ID 优先**流式构建体验，大幅减少创建物品、克隆建筑（联动模型与预制体）、配方和科技时的模板代码与隐式空字段坑。

`data.CreateItem("chip").CargoColors(face, side).StackSize(100)` 可为稳定 ID 物品设置传送带货物配色。`CargoColors` 返回同一构建器，和 `ItemProto.SetCargoColors` 共用设置。

## 解决什么问题

- **彻底告别硬编码整数 ID 冲突**：每个物品、配方、科技以模组内字符串键声明（跨模组引用格式为 `"modGuid:key"`），DSPCore 自动分配严格低于原版 `12000` 数组上限的安全运行时 ID，并在存档中持久化记录。
- **一键克隆新建筑 + 独立模型与预制体**：`data.CloneBuilding(...)` 自动克隆源 `ItemProto`、分配空闲 `ModelIndex`、深拷贝 `ModelProto` 与 `PrefabDesc` 数组，并直接在链式调用中提供 `.ConfigurePrefab(...)` 与 `.ConfigureModel(...)`。
- **支持前向/跨模组字符串引用**：`CreateRecipe` 的 `.Input("com.other.mod:item-key", 2)`、`.Output(...)`、`.UnlockByTech(...)` 以及 `CreateTech` 的 `.PreTech(...)`、`.Matrix(...)`、`.UnlockRecipe(...)` 均可在 `DataFinalFixes` 后自动解析为最终运行时整数 ID，无需担心注册先后顺序。
- **自动填充安全默认值并执行原版 `Preload`**：自动初始化空数组/字符串、`TechProto.Published = true`、双语中英文翻译，并在缓存重建期自动调用原版 `Preload` / `Preload2`。

## 公开 API

在 `mod.Data(data => ...)`、`mod.DataUpdates(data => ...)` 或 `ProtoRegistration.Data(...)` 回调内使用：

- `data.CreateItem(stableKey, zh, en, preferredId)` -> `ItemProtoBuilder`
- `data.CloneItem(stableKey, sourceItemId, zh, en, preferredId)` -> `ItemProtoBuilder`
- `data.CloneBuilding(stableKey, sourceItemId, zh, en, preferredId, modelIndex)` -> `ItemProtoBuilder`
- `data.CreateRecipe(stableKey, type, timeSpend, zh, en, preferredId)` -> `RecipeProtoBuilder`
- `data.CreateTech(stableKey, zh, en, hashNeeded, preferredId)` -> `TechProtoBuilder`

## 默认值、冲突与边界

- **本地 vs 跨模组字符串键**：不带冒号的字符串键（如 `"quantum-chip"`）自动解析为当前模组；带冒号的字符串键（如 `"com.other.mod:super-alloy"`）按 `modGuid:key` 跨模组解析。
- `CreateBuilding(key, prefabPath)` 创建新建筑，`CloneBuilding(key, sourceItemKey)` 从当前阶段可见的来源克隆全部模型变体。`CreateSignal(key, iconPath, gridIndex)` 和 `CreateTutorial(key, layoutFileName, determinatorName)` 直接返回原型。编号范围见[稳定身份](../ProtoRegistration/README.md)。
- **缺失跨模组目标**：当引用的可选联动模组未安装时，无法解析的符号项会记录警告日志而不抛出未处理异常。
- **底层逃生舱**：物品、配方、科技构建器都暴露 `.Proto` 属性、`.Configure(...)` 回调以及到原生 `ItemProto`/`RecipeProto`/`TechProto` 的隐式转换，可随时微调任何原生字段。

## 示例

- [FluentBuilders.md](Examples/FluentBuilders.md)
- [FluentBuildersExample.cs](Examples/FluentBuildersExample.cs)
