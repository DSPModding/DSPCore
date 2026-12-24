# 星球系统

登记时只写本地键，例如 `storage`。框架保存时自动带上模组 GUID，两个模组可用同名键。旧数据只有短键时，仅在归属唯一时读取。用 `mod.TryGetPlanetSystem<T>(factory, key, out var system)` 查询本模组实例。

Planets 模块让模组为每个已加载的 `PlanetFactory` 创建星球级系统。作者可用 `mod.RegisterPlanetSystem<TSystem>(...)` 注册带无参构造函数的系统；也可以传入接收 `PlanetFactory` 的工厂回调。DSPCore 会在工厂创建、星球渲染、工厂 tick 和 sidecar 存档阶段转发生命周期。

## 这个模块带来什么便利

- 不需要每个模组都维护 `planetId -> system` 字典和加载后恢复逻辑。
- 未加载星球的数据会在导入时进入 pending，并在工厂加载后恢复。
- 读档时缺少星球系统数据，DSPCore 会为已加载的工厂重新创建系统。移除旧系统时，每个实例的 `Free()` 只调用一次。
- 新游戏若已提前创建出生星工厂，会保留该工厂的系统实例和初值。工厂稍后加载时才创建对应系统。同编号的其他工厂不会继承旧系统。
- 星球系统适合管理星球范围的缓存、投射状态、建筑扫描索引和跨实体调度。

## 功能：短入口注册星球系统

```csharp
mod.RegisterPlanetSystem<ExamplePlanetSystem>(
    systemId: "sample-planet-cache");
```

`mod.RegisterPlanetSystem<TSystem>(...)` 会用无参构造函数创建系统，并把 `systemId` 和 `PlanetFactory` 写入系统上下文。需要在构造阶段立即读取 `PlanetFactory` 时，使用 `mod.RegisterPlanetSystem(systemId, factory => new MySystem(factory))`。用 `factory.TryGetPlanetSystem<MySystem>(systemId, out var system)` 查询实例。

## 边界

- 星球系统只在 `PlanetFactory` 存在后初始化；未生成工厂的星球不会提前创建系统。
- `DrawUpdate` 只在本地星球的 `FactoryModel.OnCameraPostRender` 之后转发。
- 星球系统不替代恒星/银河级状态；跨星球状态使用 Galaxy 模块。
- 系统 ID 不能为空，工厂不能为 null，否则注册时会抛出 `ArgumentException`。
- 同一模组重复注册相同系统 ID 会替换旧描述。工厂返回 null 时本次跳过且不记录错误，下次工厂创建/加载检查会再次尝试。

## 示例

- `Examples/PlanetSystem.md`
- `Examples/PlanetSystemExample.cs`
