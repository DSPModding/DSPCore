# 核心入口

Core 模块提供 DSPCore 的全局入口、内置功能块注册、模块/功能声明表、运行时启动装配，以及 CommonAPI 旧模块查询的兼容外壳。它是其他功能块的协调层，不承载具体建造栏、存档、图标、成就等业务行为。

## 绑定一次，后续使用 `mod`

在 `Awake` 调用 `var mod = DspCore.Bind(this, ModKind.Standard);`。原版整体重制选 `ModKind.VanillaOverhaul`，同一局只允许一个。额外独占范围可在同一次调用中传 `exclusiveDomains: new[] { ExclusiveDomains.GalaxyGeneration }`。插件实例提供 GUID、配置和程序集。没有插件实例时可用 `DspCore.Bind(PluginGuid, ModKind.Standard)`。把返回的 `ModContext` 传给各功能模块，直接调用 `mod.AddTab(...)`、`mod.Data(...)`、`mod.SetVeinColor(...)`。

旧版调用需补上类型并重新编译。直接依赖或引用 DSPCore 的插件缺少绑定、同一 GUID 绑定到不同类型或程序集、出现未解决的独占冲突时，主菜单提示原因，开局和读档都会被拦截。见[冲突检查](../Diagnostics/README.md#模组冲突)。

## 这个模块带来什么便利

- 你可以通过 `using DSPCore;` 使用短入口，也可以通过 `DspCore` 访问所有全局 registry。
- DSPCore 会在 BepInEx `Awake` 中统一初始化内置功能块和模块声明，再装配各功能块 Harmony patch。
- `Features` 和 `Modules` 能让模组声明自己的功能/模块元数据，便于其他模组查询是否存在；DSPCore 启动后再注册的新声明会立即执行一次初始化回调。
- `Patches` 能声明由 DSPCore 统一调度的条件补丁，并记录必需插件缺失、版本不足、条件禁用和应用失败；DSPCore 已持有 Harmony 后注册的新补丁会立即按同一套条件尝试应用。
- `Lifecycle` 能注册 DSPCore 运行时启动、每帧更新、销毁和常见存档链路回调，适合少量框架级初始化、清理或存档前后协调。
- 旧 CommonAPI 的 `CommonAPIPlugin.IsSubmoduleLoaded(...)` 会桥接到 `Modules.TryGet(...)`，方便迁移旧依赖查询。

## 功能：访问全局 registry

`DspCore` 是聚合入口，包含：

- `DspCore.ProtoRegistration`
- `DspCore.BuildBar`
- `DspCore.Saves`
- `DspCore.Resources`
- `DspCore.Icons`
- `DspCore.Tabs`
- `DspCore.GameEnums`
- `DspCore.RecipeTypes`（旧别名）
- `DspCore.KeyBinds`
- `DspCore.Achievements`
- `DspCore.Patches`

日常示例优先使用短入口，例如 `ProtoRegistration.RegisterItem(...)`、`Saves.Register(...)`、`BuildBar.BindQuickBar(...)`、`mod.Patch(...)`。需要访问 registry 快照或聚合服务时再使用 `DspCore`。

## 功能：声明功能块和模块

```csharp
Features.Register(
    id: "com.example.my-mod.machines",
    displayName: "Example Machines",
    initialize: InitializeMachines,
    priority: 100);

Modules.Register(
    id: "com.example.my-mod.compat.target-plugin",
    displayName: "Target Plugin Compatibility",
    initialize: InitializeCompatibility,
    dependencies: new[] { "com.example.my-mod.machines" });
```

`Features.Register(...)` 适合声明功能块级能力；`Modules.Register(...)` 适合声明模组内部或跨模组可查询模块。初始化开始前，同一个 ID 再次注册会替换前一次描述；初始化已开始或完成后再次注册同一个 ID 会抛出 `InvalidOperationException`，因为初始化回调不会执行第二次。

`FeatureDescriptor` 和 `ModuleDescriptor` 仍可直接传给对应 `Register(...)`，适合批量构造、配置驱动注册或需要先保存 descriptor 对象的高级路径。

初始化时，DSPCore 让 feature 和 module 都先按依赖拓扑排序，feature 再按 priority 和 ID、module 再按 ID 排序；依赖环会写入日志和诊断，环内条目按上述非环顺序回退。`Dependencies` 中的 null、空串、空白和自身 ID 会被忽略；`Initialize` 为 null 时只声明元数据，不报告错误。DSPCore 启动后再注册的 feature/module 会立即执行一次初始化回调，并先初始化已注册但尚未执行的依赖。当某个依赖正在执行初始化回调时，依赖它的声明会延后到该回调返回之后，因此不会把仍在初始化中的依赖误判为完成。尚未注册的依赖不会被等待：声明会立即初始化，之后才注册的依赖会在它之后初始化。注册表读写线程安全，初始化回调在注册表锁外执行，因此回调内或其他线程可以注册、查询声明。

## 功能：声明条件补丁

```csharp
mod.Patch(
    id: "example.core-patch",
    apply: ApplyCorePatch,
    description: "Apply example runtime patch.",
    isEnabled: IsFeatureEnabled,
    getDisabledReason: () => "example feature is disabled");

mod.PatchForPlugin(
    id: "example.target-plugin-integration",
    requiredPluginGuid: "com.example.target-plugin",
    apply: ApplyTargetPluginIntegration,
    description: "Enable integration when the target plugin is loaded.",
    minimumPluginVersion: "1.2.0");
```

`mod.Patch(...)` 是普通作者入口；`mod.PatchForPlugin(...)` 适合依赖目标插件的集成补丁。DSPCore 会在 `DSPCorePlugin.Awake()` 装配内置运行时补丁后应用已注册声明；如果其他模组在 DSPCore 启动后才注册补丁，DSPCore 会立即用已经创建的 Harmony 实例尝试应用。补丁身份由所属模组 GUID 和 patch ID 共同确定，不同模组可以使用相同 ID 而互不吞并。目标插件缺失、版本不足、`isEnabled` 返回 false，或 `isEnabled` / `getDisabledReason` 抛错（会记录到 Errors）时会记录原因并跳过 `apply`，且不占用补丁身份，后续同 ID 注册仍可再次尝试。同一个模组同一 ID 成功应用或 `apply` 回调失败后不会再次执行，避免重复 patch 和重复副作用。

`DspCore.Patches.Register(new PatchDescriptor(...))` 仍保留为低层 registry 路径，适合批量注册或已有 descriptor 流程；它要求补丁 ID、所属模组 GUID 和 `apply` 回调非空，并可在并发注册时安全读取快照。立即应用阶段抛出异常时，本次声明会从 registry 回滚，不会留下半注册项。具体 Harmony patch 代码仍应留在所属系统或模组自己的运行时代码中。

## 功能：注册 DSPCore 生命周期回调

```csharp
Lifecycle.OnStarted(InitializeAfterDspCore);
Lifecycle.OnUpdate(PollSmallRuntimeState);
Lifecycle.OnDestroyed(DisposeState);
Lifecycle.OnBeforeSave(saveName => FlushRuntimeCache(saveName));
Lifecycle.OnBeforeLoad(_ => loading = true);
Lifecycle.OnAfterLoad(RebuildRuntimeCache);
Lifecycle.OnLoadFinished(_ => loading = false);
```

每个 `Lifecycle.On*` 都有对应的 `Subscribe*` 入口。例如 `var subscription = Lifecycle.SubscribeUpdate(PollSmallRuntimeState);`，窗口关闭时调用 `subscription.Dispose()` 只移除这一次登记。重复释放安全。派发按开始时的快照执行，回调内的登记或退订从下一次通知生效。销毁时先清除旧订阅，再调用销毁回调。

`OnStarted` 会在 DSPCore 插件入口完成运行时桥接装配后触发；如果注册时 DSPCore 已经启动，会立即执行一次。`OnUpdate` 跟随 DSPCore 插件每帧更新；`OnDestroyed` 在 DSPCore 插件销毁时触发。

存档链路事件包括 `OnNewGame`、`OnBeforeSave(saveName)`、`OnBeforeLoad(saveName)`、`OnAfterLoad` 和 `OnSaveDeleted(saveName)`。这些事件来自 DSPCore 已经接入的 `GameData` / `GameSave` / 存档删除桥，适合刷新缓存、释放临时索引或同步非持久状态；复杂持久化仍应使用 `Saves`。

每次 `OnBeforeLoad` 都对应一次 `OnLoadFinished(bool success)`，调用时已释放侧车文件和编号映射上下文。成功时先调用 `OnAfterLoad`。发出 `OnBeforeLoad` 后预检拒绝、原版返回 false 或抛错时，跳过 Postload 和 `OnAfterLoad`，以 `false` 收尾。在 `OnBeforeLoad` 前拒绝时两者都不触发。旧代码请把清除 loading 标记的逻辑从 `OnAfterLoad` 移到 `OnLoadFinished`，仅限成功的倍率刷新等逻辑仍放在 `OnAfterLoad`。

在 `OnBeforeLoad` 抛出 `SaveImportRejectedException` 可拒绝不兼容的存档。其他订阅者仍会收到本轮通知，随后中止读档并收尾。Postload 导入也可以拒绝，但无法回滚原版已导入的状态。详见[存档强校验](../../Simulation/Saves/README.md#强校验拒绝不兼容的读档)。

框架启动/销毁事件不表示某个具体游戏存档、星球、工厂或 UI surface 已经存在。

## 功能：CommonAPI 兼容查询

旧代码调用：

```csharp
CommonAPI.CommonAPIPlugin.IsSubmoduleLoaded("example.module")
```

会转到 `DSPCore.Modules.TryGet(...)`。`CommonAPISubmoduleDependencyAttribute` 也保留为 obsolete 兼容类型，但不会复刻 CommonAPI 的完整子模块扫描、版本约束和加载器行为。

## 这个模块不负责什么

- 不放具体功能行为；存档、图标、建造栏、成就等逻辑必须留在所属作者能力和系统集成目录。
- 不等待尚未注册的依赖。`Dependencies` 只对初始化时已经注册的声明排序；晚注册的 feature/module 在依赖缺失时仍会立即执行，之后注册的依赖会在它之后执行。
- 不承载具体功能补丁实现；`PatchRegistry` 只保存声明，具体 Harmony patch 代码仍应由所属系统或模组自己的运行时代码提供。
- CommonAPI 等旧 API 的转发入口位于 [`Compatibility/Shims/`](../../../Compatibility/Shims/)。

## 运行时启动

`DSPCorePlugin.Awake()` 会初始化 DSPCore、注册旧 DSPModSave 处理器、创建 Harmony，并装配当前已实现的 Proto、BuildBar、Saves、Achievements、Errors、Localization、Tabs、GameEnums patch，然后触发 `Lifecycle.OnStarted`。DSPCore 启动后注册的 Features、Modules 和 Patches 会走晚注册路径，不会因为依赖方 BepInEx `Awake` 顺序晚于 DSPCore 而静默失效。`Update()` 会轮询 KeyBinds、picker surface 和 `Lifecycle.OnUpdate`。存档链路事件由 `SaveRuntime` 在对应 `GameSave` / `GameData` patch 中转发。

## 示例

- `Examples/Lifecycle.md`
- `Examples/LifecycleExample.cs`
- `Examples/ModuleDeclaration.md`
- `Examples/ModuleDeclarationExample.cs`
- `Examples/PatchPlatform.md`
- `Examples/PatchPlatformExample.cs`
