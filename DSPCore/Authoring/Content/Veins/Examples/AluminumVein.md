# 添加铝矿脉 / Add an aluminum vein

在铝矿物品取得编号后、数据阶段结束前调用 [AluminumVeinExample.Register](AluminumVeinExample.cs)。传入已绑定的上下文和物品编号，补齐示例所用名称、说明翻译与图标资源。示例用 `VeinCategory.Normal` 将铝矿列在普通矿区，再把矿脉分布加到主题 1，可替换成目标主题。新生成的星球才会使用新分布。用 `mod.TryGetVeinId("aluminum", out var id)` 查询编号，避免把一次运行的结果写成常量。

Call [AluminumVeinExample.Register](AluminumVeinExample.cs) with the bound context and resolved ore item ID before the data phases finish. Supply the two translations and the icon asset. The example uses `VeinCategory.Normal` to list aluminum with normal veins. Replace theme 1 with your target theme. Only newly generated planets use the new distribution. Look up the ID with `mod.TryGetVeinId("aluminum", out var id)` instead of hardcoding a number from one profile.
