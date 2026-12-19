# 游戏枚举扩展

GameEnums 模块承接“扩展原版游戏枚举”的作者能力，例如新的配方类型、新的物品类型等。当前已实现自定义配方类型运行时限制、自定义物品类型声明，以及 DSPCore 预留 enum 槽的运行时映射。

## 这个模块带来什么便利

- 你不需要每个模组自己 patch 制作器选配方逻辑。
- 一组自定义配方可以集中声明类型 ID、显示名、配方 ID 和允许机器。
- 一组自定义物品可以集中声明类型 ID、显示名和物品 ID。
- DSPCore 会在 Proto 缓存重建后把目标配方标记为 `customEnumValue`（默认 `20`）。
- DSPCore Preloader 会在缺失时注入 `ERecipeType.Custom = 20` 和 `EItemType.Custom = 100`，运行时代码用 `GameEnums.CustomRecipeTypeValue` / `CustomItemTypeValue` 避免直接编译期依赖注入字段。
- 物品可以通过 `GameEnums.RegisterItemType(...)` 批量声明类型，也可以用 `ItemProto.SetCustomItemType()` 对单个已有物品直接打 marker。
- 制作器打开或刷新配方选择器时，DSPCore 会隐藏当前机器不能使用的自定义配方。
- `SetRecipe` 阶段仍保留最终保护，减少外部 patch 或非标准 UI 绕过选择器过滤后的错误设置。

## 当前能力：声明自定义配方类型

```csharp
GameEnums.RegisterRecipeType(
    id: "example-smelting",
    ownerModGuid: "com.example.my-mod",
    displayName: "ExampleSmelting",
    recipeIds: new[] { 9501, 9502 },
    assemblerItemIds: new[] { 2303 });
```

`RecipeIds` 指定已有的配方。默认值 20 保留原有机器名单的并集规则。指定独立数值且名单为空时，机器类型须与配方类型一致。匹配器也可以放行额外的机器。

配方类型的 `Id` 和 `ownerModGuid` 必填且不能为空白。同一 `Id` 只能由一个模组声明；其他模组复用同一 `Id` 会抛出 `InvalidOperationException` 并保留原声明。不同记录不能复用非预留的独立 `customEnumValue`（9 至 14、16 至 255），预留默认值 20 可由多个模组共用。

已有 `RecipeTypes.Register(...)` 继续保留为旧短入口，也支持同一组参数重载并转发到 `GameEnums.RegisterRecipeType(...)`。新文档和示例仍主推 `GameEnums.RegisterRecipeType(...)`，避免把 GameEnums 能力继续收窄成单一 RecipeTypes 概念。

## 当前能力：标记自定义物品类型

```csharp
GameEnums.RegisterItemType(
    id: "example-items",
    ownerModGuid: "com.example.my-mod",
    displayName: "Example Items",
    itemIds: new[] { 9501, 9502 });
```

`ItemIds` 指属于该类型的已有物品。派生缓存重建时，DSPCore 会把这些物品的 `ItemProto.Type` 设置为 `customEnumValue`（省略时为 `GameEnums.CustomItemTypeValue`，即 `100`），并保留 item id 到 descriptor 的查询映射。这个 stable id / runtime id 是 DSPCore 自己的作者层类型，不是 CLR enum literal 名称。

需要和其他物品类型区分时，可以指定独立的 `EItemType` 数值。原版占用 0 至 11，12 至 255 都是空闲槽位，下例使用 12 和 14：

```csharp
GameEnums.RegisterItemType(
    id: "example-star-ring-items",
    ownerModGuid: "com.example.my-mod",
    displayName: "Star Ring Items",
    itemIds: new[] { 9601 },
    customEnumValue: 12);
```

未指定的记录继续落在预留值 `100`，与其他模组的默认声明兼容。

物品类型的 `Id` 和 `ownerModGuid` 同样必填且不能为空白。不同模组不能复用同一 `Id`；非预留的独立 `customEnumValue`（12 至 255）也不能被其他记录占用。省略该值或显式使用预留值 `100` 的记录可以跨模组共存，按值查询返回最后登记的记录。

也可以在已经拿到 `ItemProto` 时直接标记：

```csharp
itemProto.SetCustomItemType();
bool isCustom = itemProto.IsCustomItemType();
```

直接 marker 只设置 `ItemProto.Type`，不会自动登记 item id -> descriptor。

## 调用后 DSPCore 会怎么处理

- 同一模组直接注册同一 `Id` 会替换整份声明，并清空构建器累计的配方 ID。同一模组用配方构建器的 `.RecipeType(...)` 为多条配方指定同一类型时，DSPCore 会合并配方 ID 和 `AssemblerItemIds` 并去重；显示名称以最后一次设置为准，后一次调用未列出机器时不会清空此前列出的机器。其他模组对同一 `Id` 的注册或构建器追加会被拒绝并保留原声明。机器限制不同的配方请分配不同的类型 ID。
- 声明校验失败、跨模组冲突或无效机器类型都会在写入前抛出异常，不改变已有声明、机器匹配器槽位或运行时 ID 分配；运行时 ID 分配在并发调用下保持稳定且不重复。
- 注册和构建器合并时会复制 `RecipeIds`、`ItemIds` 和 `AssemblerItemIds` 为只读快照；之后修改调用方传入的列表/数组或读取到的集合，不会改变校验索引、派生缓存或机器匹配结果。
- 派生缓存重建时，DSPCore 会给每个配方类型和物品类型分配运行时 ID，并查找 `RecipeIds` / `ItemIds` 指向的原型。
- 找到的配方会被设置为 `customEnumValue`（默认 `20`），并建立 recipe id 到 descriptor 的映射。
- 找到的物品会被设置为该记录的 `customEnumValue`（省略时为 `100`），并建立 item id 到 descriptor 的映射。
- `ItemProto.SetCustomItemType()` 会直接修改目标物品的 `Type` 字段，适合在 `DataUpdates` 或 `DataFinalFixes` 中对已存在物品做临时或手动 marker。
- `GameEnums.CanAssemblerUseRecipe(assemblerEntityId, recipeId)` 可复用同一套限制判断。
- `GameEnums.TryGetRecipeTypeForRecipe(...)` 和 `TryGetItemTypeForItem(...)` 可查询运行时映射。
- `GameEnums.TryGetItemType(id, out ...)` 按注册记录 ID 查询物品类型描述，`GameEnums.TryGetItemTypeByValue(enumValue, out ...)` 按游戏物品类型数值查询最后登记的记录；两者都不分配内存，不依赖派生缓存重建。
- 制作器窗口打开或刷新配方选择器时，DSPCore 会记录当前制作器实体，并在 `UIRecipePicker.RefreshIcons` 中隐藏该机器不允许使用的自定义配方。
- `AssemblerComponent.SetRecipe` 被调用时，如果目标 recipe 属于自定义类型，DSPCore 仍会检查当前制作器实体的 `protoId` 是否在 `AssemblerItemIds` 中。
- 对已有制作器执行 `BuildingParameters.PasteToFactoryObject` 或查询 `CanPasteToFactoryObject` 时，DSPCore 会在原版清空制作器物品、写入 `forceAccMode` 之前先校验 `AssemblerItemIds`；受限机器直接返回不可粘贴或粘贴失败。
- 不允许的机器会在选择列表里被隐藏；如果外部 UI 或其他 patch 绕过了选择列表，也会在设置阶段被阻止。

## 这个模块不负责什么

- 不创建 `RecipeProto`；配方创建属于 ProtoRegistration。
- 不创建 `ItemProto`；物品创建属于 ProtoRegistration / Items。
- 不处理 recipe id 变更带来的存档迁移；稳定 ID 仍由模组作者负责。
- 自定义物品类型提供 stable descriptor、runtime id、预留 enum 槽映射和查询，不提供完整物品分类 UI 或过滤逻辑。
- 不在运行时创建任意新的 CLR enum literal；新增 literal 只能由 Preloader 在游戏程序集加载前注入固定预留值。
- 不定义完整 UI 分类；显示和分页应结合 Tabs 或具体 UI 功能处理。

## 独立数值和复合制造台

请在 9 至 14 或 16 至 255 中选用空闲数值；非预留数值在已登记记录间互斥，冲突注册会被拒绝。请与其他模组协调编号；数值直接写入已有配方，不会新增 CLR 枚举名称。下例中的 12 号机器可以额外接受 Assemble、9 和 10 三类配方。

```csharp
GameEnums.RegisterRecipeType("mod.casting", "mod", "Casting", new[] { 9554 }, customEnumValue: 9);
var registration = GameEnums.RegisterRecipeTypeMatcher((ERecipeType)12,
    type => type == ERecipeType.Assemble || (int)type == 9 || (int)type == 10);
```

选择器、生产计算与原版蓝图复制/粘贴/预建体应用（`BuildingParameters` 的 5 处配方类型比较）共用匹配器。同一机器类型的多个匹配器按注册顺序组合，任一匹配器接受即放行；某个匹配器抛异常时 DSPCore 会上报并继续评估后面的匹配器。机器类型必须是 1 至 255 的有效字节值；`None`、负数或越界值会在登记前抛出 `ArgumentOutOfRangeException`，不会落入其他槽位。请保留返回的句柄，卸载时调用 `Dispose()`；释放句柄只移除本次登记，其他匹配器继续生效。

## 示例

- `Examples/RecipeTypeRegistration.md`
- `Examples/RecipeTypeRegistrationExample.cs`

## 弹药类型归属

`GameEnums.RegisterAmmoType` 保存物品编号快照。同一作者重复登记同一类型会替换原声明。不同作者抢占类型、物品归属重叠、独立枚举值重复都会在写入前抛出异常。不同物品组可以共用预留值 100。缓存重建后用 `GameEnums.TryGetAmmoTypeForItem` 查询。
