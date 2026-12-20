# 核心入口

## 绑定一次，后续使用 `mod`

在 `Awake` 调用 `var mod = DspCore.Bind(this, ModKind.Standard);`。原版整体重制选 `ModKind.VanillaOverhaul`，同一局只允许一个。额外独占范围可在同一次调用中传 `exclusiveDomains: new[] { ExclusiveDomains.GalaxyGeneration }`。插件实例提供 GUID、配置和程序集。把返回的 `ModContext` 传给各功能模块，直接调用 `mod.AddTab(...)`、`mod.Data(...)`、`mod.SetVeinColor(...)`。

旧版调用需补上类型并重新编译。直接依赖或引用 DSPCore 的插件缺少绑定、同一 GUID 绑定到不同类型或程序集、出现未解决的独占冲突时，主菜单提示原因，开局和读档都会被拦截。见[冲突检查](../Diagnostics/README.md#模组冲突)。

DSPCore 在启动时初始化注册表并安装运行时补丁。引入 `using DSPCore;` 即可通过绑定后的上下文调用扩展方法。`DspCore.Version` 提供框架版本号。

## 模块注册与查询

```csharp
var machines = mod.RegisterModule(
    id: "machines",
    displayNameKey: "example.module.machines",
    initialize: InitializeMachines,
    priority: 100);

mod.RegisterModule(
    id: "compat.target-plugin",
    displayNameKey: "example.module.compat",
    initialize: InitializeCompatibility,
    dependencies: new[] { machines });
```

`mod.RegisterModule` 接收本地 ID 并返回完整 ID。依赖同模组的模块时直接用返回值，跨模组依赖使用对方模块的完整 ID。`Modules.TryGet(id, out var module)` 查询声明，`Modules.GetAll()` 返回包含内置模块的排序快照。初始化回调传 `null` 时只登记元数据。

批量初始化先执行已注册的依赖。就绪模块中 `priority` 越小越早执行，默认 `0`，同优先级按 ID 的序号顺序排列。依赖列表会忽略 `null`、空白和自身 ID。出现环时记录 `core.module.cycle`，环内条目按优先级和 ID 排序，环外模块仍等待各自的依赖。

启动后注册的模块会立即初始化。若依赖正在执行，依赖它的模块会等回调返回后再执行。未注册的依赖不会延迟初始化。回调在注册表锁外执行。同一 ID 在初始化前重复注册会替换原声明，开始初始化后再注册会抛出 `InvalidOperationException`。回调异常会记录一次，后续依赖方仍会执行，失败的回调不会重试。

## 条件补丁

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

`Patches.GetAll()` 可查看补丁声明。把具体的 Harmony 补丁安装逻辑放在模组自己的 `apply` 回调中。

## 生命周期回调

```csharp
Lifecycle.OnStarted(InitializeAfterDspCore);
var updates = Lifecycle.OnUpdate(PollSmallRuntimeState);
Lifecycle.OnDestroyed(DisposeState);
Lifecycle.OnBeforeSave(saveName => FlushRuntimeCache(saveName));
Lifecycle.OnBeforeLoad(_ => loading = true);
Lifecycle.OnAfterLoad(RebuildRuntimeCache);
Lifecycle.OnLoadFinished(_ => loading = false);
```

九个 `Lifecycle.On*` 方法都返回 `IDisposable`。关闭窗口时调用 `updates.Dispose()` 只移除这一次登记。重复释放安全。派发按开始时的快照执行，回调内的登记或退订从下一次通知生效。销毁时先清除旧订阅，再调用销毁回调。

`OnStarted` 会在 DSPCore 插件入口完成运行时桥接装配后触发；如果注册时 DSPCore 已经启动，会立即执行一次。`OnUpdate` 跟随 DSPCore 插件每帧更新；`OnDestroyed` 在 DSPCore 插件销毁时触发。

存档链路事件包括 `OnNewGame`、`OnBeforeSave(saveName)`、`OnBeforeLoad(saveName)`、`OnAfterLoad` 和 `OnSaveDeleted(saveName)`。这些事件来自 DSPCore 已经接入的 `GameData` / `GameSave` / 存档删除桥，适合刷新缓存、释放临时索引或同步非持久状态；复杂持久化仍应使用 `Saves`。

每次 `OnBeforeLoad` 都对应一次 `OnLoadFinished(bool success)`，调用时已释放侧车文件和编号映射上下文。成功时先调用 `OnAfterLoad`。发出 `OnBeforeLoad` 后预检拒绝、原版返回 false 或抛错时，跳过 Postload 和 `OnAfterLoad`，以 `false` 收尾。在 `OnBeforeLoad` 前拒绝时两者都不触发。旧代码请把清除 loading 标记的逻辑从 `OnAfterLoad` 移到 `OnLoadFinished`，仅限成功的倍率刷新等逻辑仍放在 `OnAfterLoad`。

在 `OnBeforeLoad` 抛出 `SaveImportRejectedException` 可拒绝不兼容的存档。其他订阅者仍会收到本轮通知，随后中止读档并收尾。Postload 导入也可以拒绝，但无法回滚原版已导入的状态。详见[存档强校验](../../Simulation/Saves/README.md#强校验拒绝不兼容的读档)。

框架启动/销毁事件不表示某个具体游戏存档、星球、工厂或 UI surface 已经存在。

## 示例

- `Examples/Lifecycle.md`
- `Examples/LifecycleExample.cs`
- `Examples/ModuleDeclaration.md`
- `Examples/ModuleDeclarationExample.cs`
- `Examples/PatchPlatform.md`
- `Examples/PatchPlatformExample.cs`
