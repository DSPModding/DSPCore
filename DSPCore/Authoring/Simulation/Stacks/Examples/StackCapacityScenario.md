# 背包科技与配送栏容量

在插件 `Awake` 中将 `DspCore.Bind(this, ModKind.Standard)` 得到的 `ModContext` 传给 `Register`。该示例只调整铁块（ID `1101`）。玩家背包的加成由科技状态开启，配送栏分别按 `1.5` 倍的基础容量计算，普通储物箱继续用该物品原有容量。

把 `hasInventoryResearch` 接到模组自己的科技查询。科技或存档状态改变后，在游戏主线程调用 `RefreshAfterResearch`，DSPCore 就会更新已加载的格子。`AddBonus` 的 `1.0` 表示 +100%，所以在默认聚合策略下，铁块原有堆叠为 100 时，背包容量会增至 200。

## Inventory Research and Delivery Capacity

Pass the `ModContext` returned by `DspCore.Bind(this, ModKind.Standard)` to `Register` from the plugin's `Awake`. The example targets iron ingots (ID `1101`). Research unlocks the player inventory bonus. The delivery package uses a `1.5` base multiplier, and ordinary storage keeps the item's stock capacity.

Wire `hasInventoryResearch` to your mod's research state. Call `RefreshAfterResearch` on the game thread after that state changes. With the default policy, `AddBonus` of `1.0` raises an inventory stack of 100 to 200.

[StackCapacityScenarioExample.cs](StackCapacityScenarioExample.cs)
