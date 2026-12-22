# 已有物品换图 / Replace an existing item icon

在 Awake 调用 `IconSetRegistrationExample.Register(mod)`，并将 `icons/iron.png` 放在资源根下。示例在 DataUpdates 中取得原版铁矿并写入虚拟路径，配方若没有独立图标会继承首个产物的图标。传送带材质可通过示例中的 `SetCargoMaterial` 单独调整。

Call `IconSetRegistrationExample.Register(mod)` in Awake and ship `icons/iron.png` under the resource root. The example edits vanilla iron ore during DataUpdates. Recipes with no separate icon inherit the first product's sprite. Use the sample's `SetCargoMaterial` to adjust conveyor materials independently.

路径省去 `.png`。请在图集生成前完成挂载和换图。 / Omit `.png` from the path. Mount the source and set the path before atlas creation.

[IconSetRegistrationExample.cs](IconSetRegistrationExample.cs)
