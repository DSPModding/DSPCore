# 配方类别与物品类别

## 让制造台加工多种配方

绑定后用本地键登记一次类别，再把返回的 `RecipeType` 同时交给建筑和配方。以下示例使用中文 `Vanilla.cs` 模板。

```csharp
var casting = mod.RegisterRecipeType("casting");
mod.CreateProtos(data =>
{
    data.CloneBuilding("press", Vanilla.Item.制造台MkIII)
        .AssemblerRecipeType(ERecipeType.Assemble, ERecipeType.Smelt, casting)
        .BuildBar(4);
    data.CreateRecipe("cast-gear", casting, 2.0, [new(Vanilla.Item.铁块, 2)], [new(Vanilla.Item.齿轮)])
        .Handcraft(false);
});
```

一条配方只有一个类别。`ERecipeType` 可直接用作原版类别。`None`、未初始化的类别和裸标记 20 不能创建配方。`CreateRecipe` 必填秒数、原料与产物。手搓与增产默认开启，可分别用 `.Handcraft(false)` 和 `.Productive(false)` 关闭。此示例只允许机器加工新配方。新建筑仍需可用的制造台模型和速度。

`CloneBuilding` 默认继承来源的类别。第一次 `AssemblerRecipeType` 替换继承值，后续调用按顺序追加并去重。普通物品构建器上调用会抛出异常。单一原版类别保留原生值，多类别和普通自定义类别使用 20 提示框架按物品与配方编号查询。选择器、实际设置、蓝图预览与粘贴、生产计算使用同一判断。粘贴到已建实体或预建体前即检查，配方编号 0 表示清空。

## 查询与跨模组协作

同一模组重复登记同一短键会得到相同类别。不同模组可用相同短键。依赖模组已登记类别后，调用 `mod.GetRecipeType("other.mod:casting")` 取得类别，未知键会抛出异常。读取加载后的结果请在 `OnProtosLoaded` 或更晚执行。

| 任务 | 调用 |
| --- | --- |
| 读取实际类别 | `GameEnums.TryGetRecipeType(recipeId, out var type)` |
| 读取制造台声明的类别 | `GameEnums.TryGetAssemblerRecipeTypes(itemId, out var types)` |
| 判断一台机器能否加工 | `GameEnums.CanMachineUseRecipe(itemId, recipeId)` |
| 检查本地星球实体 | `GameEnums.CanAssemblerUseRecipe(entityId, recipeId)` |

自定义类别的 `type.Id` 为限定键，原版类别看 `type.Native`。跨档或联机保存限定键，按本次加载的映射取得原型编号。`GetOrAssignRecipeTypeRuntimeId` 和 `GetOrAssignItemTypeRuntimeId` 只提供本次运行的编号。两端需要安装并登记相同内容。

`mod.RegisterRecipeTypeMatcher(machineType, accepts)` 用于兼容已有独立枚举槽。回调按登记顺序执行，有一个接受就停止，异常会记录并继续。释放句柄只移除本次登记。`GameEnums.CanMachineTypeUseRecipeType` 仅适用于可独立判定的枚举值，两个 20 无法确定类别。新内容无需选择槽位。框架不会在运行时增加 CLR 枚举名称。

## 物品类别

`mod.RegisterItemType("alloys", "Alloys", o => o.ItemIds = [9501, 9502])` 将已有物品关联到本模组的类别。相同键再次登记会替换声明，框架复制编号集合。默认投影值为 100，多模组可共享。兼容旧独立值时可设置 `CustomEnumValue` 为 12–255，除 100 外同一数值仅允许一个类别使用。

`GameEnums.TryGetItemTypeId(itemId, out var id)` 按物品取得限定键。`item.SetCustomItemType()` 只写入标记，`item.IsCustomItemType()` 可识别标记或登记的独立值。物品类别与加工能力独立。物品类别不会自动创建 UI 分页。

见[可编译示例](Examples/RecipeTypeRegistrationExample.cs)与[使用说明](Examples/RecipeTypeRegistration.md)。
