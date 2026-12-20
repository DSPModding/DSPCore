# 复制、改色和导入模型 / Clone, recolor and import models

在 `Awake` 中将绑定的 `mod`、资源包、已加载的 AssetBundle 和来源模型编号传给 [Register](CloneModelExample.cs)。示例要求包中有 `assets/models/machine.prefab`，来源模型第 0 槽支持 `_Color`。三个键各注册一个新模型。用 `mod.DataUpdates` 中的 `data.FindModel("blue-tower")` 查询副本，给自己的建筑设置 `ModelIndex`。预制体尚未加载时不要读取导入模型的材质。

In `Awake`, pass the bound `mod`, resource pack, loaded AssetBundle and source model index to [Register](CloneModelExample.cs). The bundle must contain `assets/models/machine.prefab` and the source must support `_Color` in slot zero. Each key registers a separate model. In `mod.DataUpdates`, use `data.FindModel("blue-tower")` to obtain the copy and set your building’s `ModelIndex`. Wait for preload before reading imported materials.
