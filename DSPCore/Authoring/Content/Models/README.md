# 模型和预制体

`data.AddBuildingModel(item, "tower", prefabPath, descFields)` 根据稳定键分配编号。预制体须能通过游戏的资源路径加载。`data.RegisterModel` 和 `data.RegisterSignal` 接受原型与 `ProtoStableId`。可用 `FindModel`、`FindSignal` 或 `TryResolveModelId`、`TryResolveSignalId` 按键查找。模型完成加载后同时刷新星球、太空和射线碰撞缓存。

需要固定编号时，调用 `data.AddBuildingModel(item, id, prefabPath, descFields)` 绑定物品与独立模型。编号范围为 1 到 2047。DSPCore 重建模型索引，预加载后再生成星球工厂的预制体缓存。

`AddBuildingModel` 保留物品已有的分类，包括物流和防御。只有 `EItemType.Unknown` 会补成 `EItemType.Production`。

Models 模块让模组声明从已有 `ModelProto` 克隆出新模型，并在最终 Proto 缓存重建前修改 `ModelProto` 和 `PrefabDesc`。

## 这个模块带来什么便利

- 不需要每个模组都手动扩容 `LDB.models.dataArray`。
- DSPCore 会在 `DataFinalFixes` 后应用模型克隆，并重建 `ModelProto` 派生缓存和 `PlanetFactory.PrefabDescByModelIndex`。
- `PrefabDesc` 会与来源模型分离，避免配置回调直接修改来源模型。
- 调用方已经持有 `ModelProto` 时，可以直接使用 `sourceModel.CloneAsModel(...)`；只有手上只有 model index 时再使用 `Models.CloneModel(...)`。

## 从资源包注册模型

挂载资源包后，选一个空闲的模型编号。DSPCore 先执行 `configureModel`，再由原版预加载预制体并查找同名的 `-cl` 碰撞体。如果提供了材质数组，框架会先替换基础材质和第一级 LOD 材质，再调用 `configurePrefab`。找不到预制体或编号已占用时，框架会报告错误并跳过该模型。

```csharp
pack.MountAssetBundle("models.bundle", "Assets/example/models/", "assets/models/");
Models.FromAssetBundle(1455, pack.OwnerModGuid, "Assets/example/models/machine", materials);
```

## 功能：声明模型克隆

```csharp
sourceModel.CloneAsModel(
    modelIndex: 1454,
    ownerModGuid: "com.example.my-mod",
    configureModel: static model => model.Name = "Example Cloned Model",
    configurePrefab: static prefab => prefab.modelIndex = 1454);
```

`CloneAsModel(...)` 使用当前 `ModelProto.ID` 作为来源模型索引。运行时会从 LDB 重新读取来源模型并创建 clone，因此这个调用只登记声明，不会立刻返回新模型实例。

如果只有来源模型索引，可以使用：

```csharp
Models.CloneModel(
    sourceModelIndex: 230,
    modelIndex: 1454,
    ownerModGuid: "com.example.my-mod");
```

`Models.Register(new ModelDescriptor(...))` 保留为配置驱动或批量构造的高级路径。

## 功能：替换预制体材质

`PrefabMaterialOverride` 指定材质槽位及替换材质，可传现成 `Material` 或由已挂载资产包/Unity 资源路径解析。`lod: -1` 替换基础 `materials` 槽位；`lod: 0..` 替换对应 `lodMaterials`，配合 `blueprint: true` 替换 `lodBlueprintMaterials`。

```csharp
sourceModel.CloneAsModel(1454, ownerModGuid, null, null, materialOverrides: new[]
{
    new PrefabMaterialOverride(0, "Assets/example/models/glow"),
    new PrefabMaterialOverride(1, replacementMaterial, lod: 0)
});

newModel.OverridePrefabMaterials(new PrefabMaterialOverride(0, "Assets/example/models/glow"));
itemBuilder.OverridePrefabMaterials(new PrefabMaterialOverride(0, "Assets/example/models/glow"));
```

克隆模型的材质替换在 `ConfigurePrefab` 之后执行，并且只修改克隆出的材质数组，不修改来源模型；新的 `ModelProto` 需配合 `MountAssetBundle(...)` 提供预制体和材质资源。材质路径找不到、目标槽位或 LOD 层不存在时会报出带模型编号的异常。

## 边界

- 同一批次中，后注册的模型可以克隆先前已生成的模型。DSPCore 会复制公开数组字段，网格、材质和预制体资源仍与来源模型共享。
- 新 `modelIndex` 必须由作者保证不和其他模组冲突。
- 该模块不负责创建物品或配方；通常配合 Items/Recipes 使用。

## 示例

- `Examples/CloneModel.md`
- `Examples/CloneModelExample.cs`
