# 已有物品换图 / Replace an existing item icon

将 `icons/iron.png` 嵌入 `Example.Icons.dll`，把 DLL 放在插件旁。在 `Awake` 调用 `IconSetRegistrationExample.Register(mod)` 打开资源 DLL。示例在 `ModifyProtos` 中取得原版铁矿并写入 `source.Path("icons/iron")` 返回的路径，配方若没有独立图标会继承首个产物的图标。传送带材质可通过示例中的 `SetCargoMaterial` 单独调整。

Embed `icons/iron.png` in `Example.Icons.dll` and ship it beside the plugin. Call `IconSetRegistrationExample.Register(mod)` in `Awake`. The example changes the icon for vanilla iron ore during `ModifyProtos`, before atlas creation. Recipes with no separate icon inherit the first product's sprite. Use the sample's `SetCargoMaterial` to adjust conveyor materials independently.

在图集生成前完成换图。`Path` 可省略 `.png`。 / You can omit `.png` when calling `Path`.

[IconSetRegistrationExample.cs](IconSetRegistrationExample.cs)
