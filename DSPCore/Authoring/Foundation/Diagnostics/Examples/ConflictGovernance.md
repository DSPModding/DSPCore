# 为科技树重制模组声明兼容关系

在插件 `Awake` 中调用 [ConflictGovernanceExample.Register](ConflictGovernanceExample.cs)，传入 `DspCore.Bind(this, ModKind.Standard)` 返回的上下文。把示例 GUID 换成经过验证的合作模组 GUID。独占原因会出现在主菜单，写清楚模组替换了哪些内容。

`after` 只调整回调顺序。两个模组修改同一原版配方的耗时仍会冲突。兼容声明只适用于明确指定的可协作域。

启动完成后，在诊断工具中调用 `Describe` 查看冲突。Harmony 的所有者是打补丁时使用的 ID，可能与 BepInEx GUID 不同。

Pass the bound context to `Register` in `Awake` and use the verified partner’s GUID for compatibility. Call `Describe` after startup to inspect conflicts. Ordering callbacks with `after` cannot resolve conflicting writes to the same vanilla field.
