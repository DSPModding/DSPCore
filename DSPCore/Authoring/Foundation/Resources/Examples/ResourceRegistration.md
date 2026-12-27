# 同路径的两个图标 / Two icons with the same path

在 Awake 调用 `RegisterItems()`。插件旁放置 A.dll 和 B.bundle。前者嵌入 A.icons.chip.png，后者包含 assets/icons/chip.png。两个物品各用自己的图标。格位仅供演示，发布前请换成空位。

Call `RegisterItems()` in Awake. Place A.dll and B.bundle beside the plugin. Embed A.icons.chip.png in the DLL and put assets/icons/chip.png in the bundle. Each item uses its own icon. Choose free grid slots before shipping.

[ResourceRegistrationExample.cs](ResourceRegistrationExample.cs)
