# 两节点预设 / Two-node preset

在插件初始化时调用 [FramePresetExample.Register](FramePresetExample.cs)。传入有效的节点、框架原型号和一个针对目标球体验证轨道半径、角速度、两处局部位置及建造限制的 `plan`。先检查空层名额和位置合法性，再写入节点。选择该类型后，发射井按正常流程施工。此示例只有一段框架，需闭合轮廓并调用 `NewDysonShell` 才有球壳吸帆。示例面向单机，联机需确认所用建造入口能由 Nebula 同步。失败后检查残留层和节点，再决定是否清理并重试。`draw` 和 `open` 由作者实现，不需要时删去对应属性。

Call [FramePresetExample.Register](FramePresetExample.cs) at plugin initialization. Supply valid node and frame prototypes and a `plan` that checks layer capacity, orbit radius, angular speed, local positions and construction restrictions for this sphere before mutation. Selecting the type submits a frame for normal silo construction. A shell needs a closed outline and `NewDysonShell` to absorb sails. This offline example requires verification of Nebula geometry replication before multiplayer use. Inspect any partial layer and nodes before cleaning up and retrying. Omit the `draw` and `open` properties if you do not need custom rendering or a UI entry.
