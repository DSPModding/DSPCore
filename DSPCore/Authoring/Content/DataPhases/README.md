# 数据阶段

在阶段开始前用绑定后的模组登记回调。DSPCore 传入的 `ProtoPhaseContext` 自带模组归属和当前阶段。可在第二个回调中用 `o => o.After("other.mod").Before("last.mod")` 指定顺序，用 `o.Priority` 和 `o.Purpose` 设置优先级和用途。可执行的回调中优先级数值小的先执行，相同优先级按登记顺序执行。

- `mod.Data(...)` 用[流式构建器](../Builders/README.md)声明基础内容。
- `mod.DataUpdates(...)` 用 `data.GetItem(...)`、`data.GetRecipe(...)` 或 `data.GetTech(...)` 读取和调整前面阶段声明的数据。
- `mod.DataFinalFixes(...)` 做最终调整。原地修改原版原型后，可调用 `data.RefreshVanillaProtos()` 重新预加载未由 DSPCore 注册的原版原型。
- `mod.DataPostLoad(...)` 在模型挂载和 LDB 派生缓存重建完成后执行，可读取最终预制体。模型注册须在最终修正结束前完成。

已有原型可用 `data.RegisterItem`、`data.RegisterRecipe`、`data.RegisterTech` 或 `data.RegisterTutorial`。每个方法接收对应类型的原型并返回原对象。向已开始的阶段追加回调，或向已关闭的阶段声明原型，会抛出 `InvalidOperationException`。

在回调中用 `data.Items`、`data.Recipes`、`data.Techs` 遍历当前阶段可见的原型。每次读取都取得新的[集合快照](../ProtoAccess/README.md)。跨模组修改请放在 `DataUpdates` 或 `DataFinalFixes`。

## 迁移已有存档

创建物品、配方或科技时使用稳定的本地键和 `preferredId`。编号被占用时可能另行分配。用 `data.RegisterLegacyId` 为已识别的来源格式声明旧编号。特定建筑的旧模型编号用 `data.RegisterLegacyBuildingModel`。参见[稳定身份](../ProtoRegistration/README.md)和[建筑示例](Examples/BuildingMigrationExample.cs)。

`data.AddBuildingModel("model-key", item, prefabPath)` 沿用 `item.DescFields` 和 `item.BuildIndex`，未设置属性数组时使用空数组。新建建筑可直接使用 `data.CreateBuilding`。
