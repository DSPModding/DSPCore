# 五点喷涂与科技解锁

如果内容模组有效配置了五点喷涂效果，可以用 `SetLevelBase` 将第五层的额外产出设为 `0.30`。示例中的科技给 `1..10` 点的耗电增幅增加 `0.10`。把 `hasResearch` 接到模组自己的存档或科技状态，在解锁完成后于游戏主线程调用 `ApplyAfterResearch`。

如果两个内容模组都设置第五层的基础值，可以从 DSPCore 诊断文本查看获胜的模组和优先级。就算原版已经有第五层表项，改曲线之后也只有读到第五层的物品和机器会使用该数值。喷涂器提供多少点由模组自己的物品和喷涂逻辑配置。

## Five-Point Spray and Research

If your content mod supports five-point spray, use `SetLevelBase` to set the extra product bonus at level 5 to `0.30`. The example research adds `0.10` to the power bonus at levels `1..10`. Wire `hasResearch` to your own save or technology state and call `ApplyAfterResearch` on the game thread after unlocking it.

If two mods set the level 5 base, the DSPCore diagnostic snapshot shows the winner and the priorities. The level 5 table entry applies when an item or machine reads that level. The mod's item and spray logic controls how many points a spray coater applies.

[ProliferatorTuningExample.cs](ProliferatorTuningExample.cs)
