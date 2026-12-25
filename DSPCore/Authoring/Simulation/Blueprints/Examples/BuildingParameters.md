# 建筑模式复制 / Copying a building mode

用 `mod.RegisterBlueprint` 登记稳定的块 ID。将自己的模式查询和设置函数传给 [Register](BuildingParametersExample.cs)。查询函数收到负数时读取预建筑，遇到不支持的建筑返回 `null`。`CanPaste` 在写入前检查正编号实体和负编号预建筑，`ApplyPrebuild` 在建成后自行校验并应用模式。只有负载包含原型编号时才需设置 `RemapIds`。

Register a stable block ID with `mod.RegisterBlueprint`. Supply your mode reader and writer to [Register](BuildingParametersExample.cs). The reader handles negative IDs as prebuilds and returns `null` for unsupported buildings. `CanPaste` checks positive entity IDs and negative prebuild IDs before any write. `ApplyPrebuild` validates and applies the mode after construction. Set `RemapIds` only for payloads that contain prototype IDs.
