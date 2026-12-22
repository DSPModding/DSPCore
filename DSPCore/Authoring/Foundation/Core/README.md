# 核心入口


每个插件只绑定一次。需要自定义目录或启动策略时，把上面的调用换成下面这段。配置回调成功返回后，DSPCore 才登记模组。

```csharp
var mod = DspCore.Bind(this, configure: b => b
    .Assets("assets")
    .Exclusive(ExclusiveDomain.TechTreeOverhaul)
    .BlockCompetitiveUpload());
```

## 绑定一次，后续使用 `mod`

在 `Awake` 调用 `var mod = DspCore.Bind(this);`。原版整体重制用 `DspCore.Bind(this, ModKind.VanillaOverhaul)`，同一局只允许一个。额外独占范围可在同一次调用中传 `b => b.Exclusive(ExclusiveDomain.GalaxyGeneration)`。插件实例提供 GUID、配置和程序集。把返回的 `ModContext` 传给各功能模块，直接调用 `mod.RegisterTab(...)`、`mod.Data(...)`、`mod.SetVeinColor(...)`。

省略类型默认为 `ModKind.Standard`，仍参与资源冲突检查。已有显式传参的代码可以继续使用。直接依赖或引用 DSPCore 的插件缺少绑定、同一 GUID 绑定到不同类型或程序集、出现未解决的独占冲突时，主菜单提示原因，开局和读档都会被拦截。见[冲突检查](../Diagnostics/README.md#模组冲突)。

DSPCore 在启动时初始化注册表并安装运行时补丁。引入 `using DSPCore;` 即可通过绑定后的上下文调用扩展方法。`DspCore.Version` 提供框架版本号。

## 选择初始化时机

在 `Awake` 里按顺序调用自己的配置和注册方法。旧版 `mod.RegisterModule` 调用需要改成直接调用并重新编译。若某一步失败后必须停止，先检查它的结果再调用下一步。

```csharp
var mod = DspCore.Bind(this);
RegisterOptions(mod);
mod.Data(AddMachines);
mod.DataUpdates(AdjustRecipes, o => o.After("other.mod"));
mod.DataPostLoad(data => BuildRecipeIndex(data.Recipes));
```

示例中的四个处理方法由模组提供。只登记需要的步骤。同一阶段的 `After` 和 `Before` 接收其他模组的 GUID，只约束已登记回调的顺序。可选依赖缺失时，先检查目标原型是否存在。见[数据阶段](../../Content/DataPhases/README.md)。

## 条件补丁

```csharp
mod.Patch("core", ApplyCorePatch);
mod.Patch("integration", ApplyTargetPluginIntegration, p => p
    .RequirePlugin("com.example.target-plugin", "1.2.0")
    .When(IsFeatureEnabled, GetDisabledReason));
```

`mod.Patch(...)` 是普通作者入口；`p.RequirePlugin(...)` 适合依赖目标插件的集成补丁。DSPCore 会在 `DSPCorePlugin.Awake()` 装配内置运行时补丁后应用已注册声明；如果其他模组在 DSPCore 启动后才注册补丁，DSPCore 会立即用已经创建的 Harmony 实例尝试应用。补丁身份由所属模组 GUID 和 patch ID 共同确定，不同模组可以使用相同 ID 而互不吞并。目标插件缺失、版本不足、`When` 返回 false，或 `When` / `disabledReason` 抛错（会记录到 Errors）时会记录原因并跳过 `apply`，且不占用补丁身份，后续同 ID 注册仍可再次尝试。同一个模组同一 ID 成功应用或 `apply` 回调失败后不会再次执行，避免重复 patch 和重复副作用。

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
- `Examples/PatchPlatform.md`
- `Examples/PatchPlatformExample.cs`
