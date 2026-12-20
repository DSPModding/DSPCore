# Building Parameters Example

Use this when a building has settings that should survive copy-paste and blueprint placement. Keep the block ID stable and small.

Use the `mod.Blueprint(...)` integer-payload overload for ordinary settings. Use `mod.BlueprintBlock(...)` for `BuildingParameterBlock` callbacks. Both methods take an optional `remapIds` callback for prototype references.

普通设置用 `mod.Blueprint(...)` 传输整数数组。需要完整参数块时使用 `mod.BlueprintBlock(...)`。两种入口都支持 `remapIds`，只转换负载中明确保存原型编号的字段。
