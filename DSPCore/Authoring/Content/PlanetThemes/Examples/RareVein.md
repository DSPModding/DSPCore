# 珍奇矿生成概率 / Rare vein probabilities

在启动期调用 [RareVeinExample.Register(mod)](RareVeinExample.cs)，调整主题 1 的分形硅矿。原版按恒星类型调整出生星系或其他星系的基础概率和丰度系数。首次成功后逐组尝试追加，首次失败即停止，本条规则最多增加 12 组。`minSpots` 和 `maxSpots` 都是概率，建议四项均填 0 到 1。已生成的矿脉保持原样。

Call [RareVeinExample.Register(mod)](RareVeinExample.cs) at startup to adjust fractal silicon on theme 1. The game adjusts the starting or other system base probability and richness factor by star type. After the first successful group, it rolls for each extra group until a roll fails or the rule has added 12 groups. Both `minSpots` and `maxSpots` are probabilities. Use values from 0 to 1 for all four settings. Existing deposits stay unchanged.
