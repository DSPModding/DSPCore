# 核心入口

## 在 Awake 绑定插件

普通模组只写 `var mod = DspCore.Bind(this);`。框架读取插件的 GUID、程序集和配置，资源根默认为插件目录。默认不声明独占域，保留原版成就和竞争性上传。资源冲突始终自动检查。

整体重制用 `DspCore.Bind(this).AsVanillaOverhaul()`。两个整体重制即使修改不同资源也互斥。下面展示如何组合可选设置，每行均可省略。

```csharp
var mod = DspCore.Bind(this)
    .Assets("assets")
    .Exclusive(ExclusiveDomain.TechTreeOverhaul)
    .SetCompetitiveUploadBlocked();
```

每一步立即生效并返回同一个 `ModContext`。后续调用失败时保留已生效的设置。对同一个插件实例重复绑定会返回原上下文。请在注册资源前设置 `Assets`，重复设置时相对路径始终从插件目录计算。旧版绑定参数和回调改为链式调用后需重新编译。

直接依赖或引用 DSPCore 的插件未绑定、同一 GUID 对应多个程序集或存在独占冲突时，主菜单会说明原因并阻止进入游戏。见[冲突检查](../Diagnostics/README.md#模组冲突)。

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

补丁说明用 `p.Description = "..."`。按需调用 `p.RequirePlugin(guid, minimumVersion)` 和 `p.When(condition, disabledReason)`，让插件与版本、条件与原因各自成对。
