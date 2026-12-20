# 模块注册与依赖 / Module registration and dependencies

在插件 `Awake` 中把绑定后的上下文和两个初始化回调传给 [ModuleDeclarationExample.Register](ModuleDeclarationExample.cs)。`mod.RegisterModule(id, displayNameKey, initialize, priority: 0, dependencies: null)` 自动为本地 ID 加上模组前缀。直接把返回值传给依赖方，也可以用 `Modules.TryGet` 查询它。传入 `null` 回调可仅登记元数据。

已登记的依赖先执行。批量初始化时，就绪模块按优先级从小到大排列，同优先级按 ID 排列。示例中 `machines` 的优先级为 100，但依赖它的兼容模块仍在它之后初始化。启动后注册会立即尝试初始化，缺失的依赖不会被等待，因此先登记提供方。初始化开始后重复登记同一 ID 会抛出异常。

In `Awake`, pass the bound context and both callbacks to [ModuleDeclarationExample.Register](ModuleDeclarationExample.cs). Use a local ID and reuse the full ID returned by `mod.RegisterModule` as a dependency or a lookup key for `Modules.TryGet`. Pass a null callback for metadata alone.

Registered dependencies run first. Among ready modules, lower priorities run first and IDs break ties. The compatibility module therefore runs after `machines` even though its default priority is lower. Late registration initializes immediately without waiting for missing dependencies, so declare providers first. Repeating an ID after initialization begins throws an exception.
