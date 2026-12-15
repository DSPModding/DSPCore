# 为科技树重制模组声明兼容关系

在插件 `Awake` 中调用 [ConflictGovernanceExample.Register](ConflictGovernanceExample.cs)，传入 `DspCore.Bind(this)` 返回的上下文。把示例 GUID 换成经过验证的合作模组 GUID。独占原因会出现在主菜单，写清楚模组替换了哪些内容。

如果修改配方耗时的回调依赖另一个模组的结果，就把对方放进 `after`。优先级只能决定无依赖时的先后顺序。兼容列表会让双方所有受审计的字段免于警告，单条配方的适配宜用回调依赖。

启动完成后，在诊断工具中调用 `Describe` 查看冲突。Harmony 的所有者是打补丁时使用的 ID，可能与 BepInEx GUID 不同。
