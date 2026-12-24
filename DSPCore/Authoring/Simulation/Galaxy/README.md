# 恒星和银河系统

登记时只写本地键，例如 `storage`。框架保存时自动带上模组 GUID，两个模组可用同名键。旧数据只有短键时，仅在归属唯一时读取。用 `mod.TryGetStarSystem<T>(star, key, out var system)` 查询本模组实例。

Galaxy 模块提供恒星级和银河级生命周期。作者可用 `mod.RegisterStarSystem<TSystem>(...)` 或 `mod.RegisterGalaxySystem<TSystem>(...)` 注册带无参构造函数的系统；也可提供接收 `StarData` 或 `GalaxyData` 的工厂回调。DSPCore 会在银河数据存在后创建系统，并在 `SpaceSector.GameTick` 转发更新和 sidecar 存档。

## 这个模块带来什么便利

- 不需要每个模组维护 `starId -> system` 和银河级单例状态。
- 恒星系统和银河系统使用稳定 system ID 存档。
- 适合星系范围缓存、星际事件、恒星级扫描和跨星球调度。

## 功能：短入口注册恒星/银河系统

```csharp
mod.RegisterGalaxySystem<ExampleGalaxySystem>(
    systemId: "sample-galaxy");
```

`mod.RegisterStarSystem<TSystem>(...)` 和 `mod.RegisterGalaxySystem<TSystem>(...)` 会用无参构造函数创建系统，并把 `systemId` 与 `StarData` / `GalaxyData` 写入系统上下文。需要在构造阶段立即读取 `StarData` 或 `GalaxyData` 时，使用 `mod.RegisterStarSystem(systemId, factory)` 或 `mod.RegisterGalaxySystem(systemId, factory)`。

用 `star.TryGetStarSystem<T>(systemId, out var system)` 或 `galaxy.TryGetGalaxySystem<T>(systemId, out var system)` 查询已有实例。查询不会触发创建。对象为空、ID 为空、类型不匹配、尚未创建或已清理时返回 `false`。切换存档后请传入新对象，即使恒星编号相同也不能复用旧引用。

## 边界

- 当前更新挂点是太空扇区 tick，不是 UIStarmap 绘制阶段。
- 星球工厂级逻辑应使用 Planets 模块。
- system ID 必须长期稳定。
- 系统 ID 不能为空，工厂不能为 null，否则注册时会抛出 `ArgumentException`。
- 同一模组重复注册相同系统 ID 会替换旧描述。
- 银河或恒星工厂返回 null 时本次跳过且不记录错误，后续 tick/检查会继续重试；工厂抛出的异常会记录一次并在同一描述快照内跳过，避免每帧错误风暴。
- `stars` 数组中的 null 槽位不会阻止其他恒星初始化，也不会写入已完成的缓存；槽位稍后填入恒星数据时，下一次 tick 或 `EnsureGalaxy` 会补建对应系统。
- 系统 `Init()` 中重入 `GalaxyLifecycleRuntime.ClearAllState()` 会立即中止当前外层确保流程且不写回缓存；在回调中注册的新系统描述会在同一次确保流程内继续初始化，并限制重试轮数避免无限注册。
- 存档导入拒绝负的银河或恒星记录数并抛出 `InvalidDataException`，且不会留下部分导入记录或破坏已有状态。

新游戏中，每个银河和恒星系统实例只初始化一次。退出当前游戏时，DSPCore 会清除该局的系统引用和待恢复数据。

## 示例

- `Examples/GalaxyLifecycle.md`
- `Examples/GalaxyLifecycleExample.cs`
