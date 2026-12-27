# 复制、改色和导入模型 / Clone, recolor and import models

在 `Awake` 中将绑定的 `mod`、已加载的 AssetBundle 和来源模型编号传给 [Register](CloneModelExample.cs)。示例用 `FromAssetBundle(bundle)` 复用已有资源包，将包内 `assets/models/machine.prefab` 映射到 `Assets/example/models/machine`。存档会记录这个预制体路径，更新时请保持一致。

在 `CreateProtos` 阶段，示例导入机器模型，并将来源模型复制两份。蓝色副本要求来源模型第 0 槽支持 `_Color`。用 `mod.ModifyProtos` 中的 `data.GetModel("blue-tower")` 查询副本，给自己的建筑设置 `ModelIndex`。预制体尚未加载时不要读取导入模型的材质。

In `Awake`, pass the bound `mod`, loaded AssetBundle and source model index to [Register](CloneModelExample.cs). The example reuses the bundle and maps `assets/models/machine.prefab` to `Assets/example/models/machine`. Keep this path stable across updates because saves record it.

During `CreateProtos`, the example imports the machine and creates two copies of the source model. The blue copy requires `_Color` in slot zero. In `mod.ModifyProtos`, use `data.GetModel("blue-tower")` to obtain the copy and set your building’s `ModelIndex`. Wait for preload before reading imported materials.
