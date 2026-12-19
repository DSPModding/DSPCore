# 数据阶段

已有存档绑定数字 ID 时，在 `Data` 回调内用 `data.AddItem`、`AddRecipe`、`AddTech` 传入原编号与翻译键。编号范围为 1 到 11999。`AddItem` 的两种颜色用于传送带货物的正面和侧面。配方图标留空时由原版预加载解析首个产物。编号冲突会在批量合并时报告。

DataPhases 负责作者侧四阶段生命周期：`Data`、`DataUpdates`、`DataFinalFixes`、`PostLoad`。

- `Data`：初始声明，通常注册自己的物品、配方、科技、指引等 proto。
- `DataUpdates`：跨模组调整，可以通过 `ProtoPhaseContext.FindItem(...)` / `FindRecipe(...)` 或 `data.Access` 读取和修改前面阶段已注册的数据。
- `DataFinalFixes`：最终修正，在系统写入和缓存重建前做收口；若原地修改了原版原型，可调用 `data.RefreshVanillaProtos()`（或 `Protos.RefreshVanillaProtos()`）统一重跑未由 DSPCore 注册的原版原型预加载。
- `PostLoad`（通过 `mod.DataPostLoad(...)` / `Protos.DataPostLoad(...)` 注册，同样支持 `after`/`before` 与 `priority`）：在 DSPCore 完成 AssetBundle 模型挂载与全部 LDB 派生缓存重建后触发，适合读取最终 `prefabDesc`、调整材质或刷新最终缓存，无需手写 `VFPreload.InvokeOnLoadWorkEnded` 的 `HarmonyAfter` 补丁。

`ProtoPhaseContext.RegisterItem(ItemProto)`、`RegisterRecipe(RecipeProto)`、`RegisterTech(TechProto)` 和 `RegisterTutorial(TutorialProto)` 会返回传入的原对象，便于在阶段回调内继续链式设置图标、建造栏或其他作者侧元数据。`object` 版本继续作为低层兼容入口保留。

固定编号声明会在登记前校验参数，失败时不登记原型、不占用稳定模型编号：`data` 不能为 `null`；`AddItem` 要求 `stackSize` 大于 0；`AddBuildingModel` 要求 `item`、非空 `prefabPath` 和 `descFields` 均有效，并在分配模型前完成校验；`AddRecipe` 要求输入与产物数组非 null、非空、长度匹配，`ticks` 以及全部物品 ID 和数量均为正，并复制传入数组；`AddTech` 要求数组非 null、`items` 与 `points` 非空且长度一致、`hashes` 非负、全部点数与引用 ID 为正，并复制传入数组。

`StableContent.AddBuildingModel(item, stableKey, prefabPath, descFields, buildIndex)`（按稳定键给建筑绑定独立模型）同样要求 `item` 非 null、非空 `prefabPath` 和 `descFields` 非 null。

具体 proto 类型注册应优先看 Items、Recipes、Techs、Tutorials；跨模组读取和修改看 ProtoAccess；底层兼容和聚合入口仍保留在 ProtoRegistration。
