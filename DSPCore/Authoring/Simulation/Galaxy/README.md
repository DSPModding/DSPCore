# 按银河或恒星订阅逻辑帧

用 `mod.OnGalaxyTick` 在星区更新后接收银河和逻辑帧。只需逐星处理时可用 `mod.OnStarTick`，框架跳过空槽。

在启动时订阅，保存返回的 IDisposable，停止时释放。回调异常相互隔离。模组自行维护状态，通过 [Save](../Saves/README.md) 保存和恢复。旧版专用存档块由框架保留。见[采样示例](Examples/GalaxyLifecycleExample.cs)。
