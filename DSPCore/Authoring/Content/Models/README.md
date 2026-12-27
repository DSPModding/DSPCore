# 模型和预制体

为新建筑复用原版外观或导入自己的预制体时，使用绑定后的 `mod` 和模组内稳定键。DSPCore 分配 1 到 2047 内的模型编号、登记存档身份、写入 LDB 并重建索引，无需自行挑空号或重复初始化渲染器。

## 复制和改色

```csharp
mod.CreateProtos(data =>
{
    data.CloneModel("tower-copy", sourceModelIndex: 230);
    data.RecolorModel("blue-tower", 230, new Color32(60, 130, 210, 255));
});
```

在 `CreateProtos` 开始前登记回调，回调执行时读取来源模型。已有来源对象时传入 `source.ID`。来源须有可用预制体、可加载的路径或待复制的源模型。改色仅作用于副本基础材质和普通 LOD 中支持 `_Color` 的指定槽位，默认 `slot = 0`。跳过不匹配的层。全部不匹配时，已就绪的模型拒绝登记，延迟复制的模型在配置时报告错误并保留编号。即使多个槽位共用材质，也保留其他槽、蓝图材质和原模型的颜色。

普通克隆复制模型路径、预制体公开数组和其中的材质。显式替换的材质、标量材质、贴图和预制体仍共享引用。克隆借用来源的 LOD 网格、顶点缓冲和星图顶点缓冲。释放克隆时框架先分离借用项，来源模型须保持有效。

## 从资源包导入

```csharp
mod.Resources.FromAssetBundle("models.bundle").Mount("models", "Assets/example/models/");
mod.CreateProtos(data => data.ImportModel("machine", "Assets/example/models/machine", materials));
```

路径须在 `CreateProtos` 执行时已挂载且能解析为 `GameObject`，最长 1024 个 UTF-8 字节。路径缺失时不分配编号。原版预加载会查找同名的 `-cl` 碰撞体。非空材质数组会替换基础材质和第一级 LOD，然后调用可选的 `.ConfigurePrefab(...)`。数组会复制，材质对象仍共享。回调异常会记录诊断，已入库的模型仍保留。

## 在阶段内引用模型

```csharp
mod.CreateProtos(data => {
    var model = data.ImportModel("press", "Assets/example/models/press")
        .OverridePrefabMaterials(new PrefabMaterialOverride(0, material));
    item.ModelIndex = model.ID;
});
```

在 `CreateProtos` 回调中使用 `data.CloneModel`、`data.RecolorModel`、`data.ImportModel`，立即取得带编号的 `ModelProto`。可以在同一回调中复制刚导入的模型或用 `CloneBuilding` 复制刚声明的建筑。若来源仍待加载或配置，DSPCore 在 `ModifyProtos` 前先完成源模型的 `ConfigurePrefab`，再为每个副本独立复制预制体，最后执行副本的改色和配置。源回调只执行一次。读取副本预制体请等到 `ModifyProtos`。

使用 `data.GetModel("press")` 或 `data.TryGetModelId` 查询，跨模组用 `other.mod:press`。每个模组只声明一次同一模型键。重复声明或在 `CreateProtos` 结束后注册会失败。

`data.AddBuildingModel("tower", item, prefabPath)` 直接绑定建筑和游戏可加载的预制体。它保留显式物品分类，仅将 `Unknown` 补为 `Production`。`data.RegisterModel` 和 `data.RegisterSignal` 先传本地身份，再传原型。

## 单独替换材质

`model.OverridePrefabMaterials(new PrefabMaterialOverride(0, material))` 可用于新模型，建筑构建器也支持 `OverridePrefabMaterials`。传入材质或资源路径，默认 `lod = -1` 为基础材质，非负值选择 LOD，蓝图需同时指定 `blueprint: true` 和非负 LOD。缺失材质或槽位会报错。

物品预加载前完成模型预加载，随后刷新星球、太空和射线碰撞缓存。GPU 和蓝图 GPU 实例仍由 `GameMain.Awake` 创建。仓储表已存在时仅同步已入库物品，矿脉和主题应用后再重算生产掩码。

参见[场景说明](Examples/CloneModel.md)和[代码示例](Examples/CloneModelExample.cs)。
