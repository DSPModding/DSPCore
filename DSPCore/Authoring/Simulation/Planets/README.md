# 按工厂订阅模拟阶段

用 `mod.OnBeforeFactoryTick` 和 `mod.OnFactoryTick` 在生产前后接收工厂、逻辑帧和当前工厂标志。`mod.OnAfterLabOutput` 在研究站输出后传入工厂和逻辑帧。`mod.OnPowerTick` 在电力更新后执行，`mod.OnFactoryDraw` 在本地工厂绘制时执行。生产与研究站输出回调由主线程分派。电力回调可在不同工作线程并发执行。不要在工作线程操作 Unity UI。

在启动时订阅，保存返回的 IDisposable，停止时释放。回调异常相互隔离。模组自行维护状态，通过 [Save](../Saves/README.md) 保存和恢复。旧版专用存档块由框架保留。见[采样示例](Examples/PlanetSystemExample.cs)。
