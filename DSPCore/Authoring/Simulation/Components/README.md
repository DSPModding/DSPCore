# 实体组件

启用多线程时，工作线程调用 `PowerUpdate`，多个工厂可能并发执行。访问共享状态要同步，Unity UI 操作留给主线程。多线程下 `Update` 和 `PostUpdate` 在两次同步屏障之间由主线程调用。

登记时只写本地键，例如 `storage`。框架保存时自动带上模组 GUID，两个模组可用同名键。旧数据只有短键时，仅在归属唯一时读取。用 `mod.TryGetComponent<T>(factory, entityId, key, out var component)` 查询本模组实例。

Components 模块让模组把自定义逻辑挂到星球工厂里的具体实体上。作者可用 `mod.RegisterComponent<TComponent>(...)` 注册带无参构造函数的组件；构造时需要上下文可传入自定义工厂。DSPCore 会在实体创建时按 item id、model index 或 `PrefabDesc` 条件创建组件，并在实体移除、工厂 tick 和存档导入导出时转发生命周期。

## 这个模块带来什么便利

- 模组无需分别 patch `PlanetFactory.CreateEntityLogicComponents`、`UpgradeEntityWithComponents` 和 `RemoveEntityWithComponents`。
- 同一实体可以承载多个稳定 ID 的 DSPCore 组件，组件状态写入 `.dspcore` sidecar。
- 存档导入时如果星球工厂尚未加载，DSPCore 会先保留 pending 数据，并在 `GameData.GetOrCreateFactory` 后恢复。
- DSPCore 按星球按需分配稀疏表，保持原版 `EntityData` 布局。恢复时会重新检查组件匹配条件，实体移除时会清除对应的待恢复数据，避免复用 ID 后继承旧状态。
- 实体移除、读档重建或退出游戏时，DSPCore 先移除旧组件索引，再逐个调用 `OnRemoved()`。用它释放资源和注销订阅；某个组件抛错不会阻止其他组件清理。

## 功能：短入口注册组件

```csharp
mod.RegisterComponent<ExampleCounterComponent>(
    componentId: "sample-counter",
    match: m => m.ItemId = 9554);
```

`mod.RegisterComponent<TComponent>(...)` 会用无参构造函数创建组件，并把 `componentId`、`PlanetFactory` 和实体 ID 写入组件上下文。需要根据 `PlanetFactory`、entity id、`PrefabDesc` 或 prebuild id 自定义构造对象时，使用 `mod.RegisterComponent(componentId, m => m.ItemId = 9554, factory)`。使用稳定键时可调用 `mod.RegisterComponentForItem<TComponent>(componentId, itemKeyOrQualifiedKey)`，待原型解析后注册，未找到时记录警告。用 `factory.TryGetComponent<TComponent>(entityId, out var component)` 查询已挂载的组件。

## 原地升级与降级

`PlanetFactory.UpgradeEntityWithComponents` 完成后，DSPCore 检查同一实体的物品 ID 或模型索引是否确实发生变化，并核对目标原型。未变化、目标不符或原版方法抛错时，不触发组件回调。升级和降级都按稳定的 `componentId` 处理，多个 ID 可以使用同一个组件类。

1. 先从查询和更新列表中移除所有不再匹配的实例，再逐个调用 `OnRemoved()`。这些实例的运行状态随之释放，降级时不会自动找回。
2. 仍匹配的实例保留当前状态，收到一次 `OnUpgraded(int oldProtoId, int oldModelIndex, PrefabDesc newDesc)`。可从 `Factory!.entityPool[EntityId].protoId` 读取新物品 ID，用 `newDesc` 刷新模型相关的缓存。要让计数器跨等级保留，请用同一个组件 ID 和能匹配多个等级的 `Predicate`。
3. 新匹配的组件通过工厂创建，先调用 `Import` 恢复同一组件的待加载记录，缺少记录时调用 `IntoOtherSave()`，然后调用 `OnAdded(0)`。工厂收到的预建筑 ID 也是 `0`。其他模组尚未加载或暂不匹配的记录仍随存档保存，拆除实体时才会清除该实体的待加载记录。

匹配条件抛错时保留该 ID 的已有实例，跳过本次通知或新建。工厂抛错或返回 null 时保留待加载记录。回调异常会单独报告。回调中再次升级、删除实体或切换存档时，外层操作会停止后续通知和挂载，避免影响复用同一 ID 的实体。

## 边界

- 组件不会自动创建游戏原生 `AssemblerComponent`、`StationComponent` 等原版组件。
- 组件 ID 必须长期稳定；改 ID 等于创建全新存档块。
- 当前生命周期覆盖电力阶段、工厂逻辑阶段和后置阶段，不承诺替代所有原版组件内部 tick。
- 组件 ID 不能为空，传入的工厂不能为 null。`ItemId`、`ModelIndex`、`Predicate` 至少提供一项，多个条件须同时满足。缺少全部条件会抛出 `ArgumentException`。
- 同一模组重复注册相同组件 ID 会替换旧描述并重建匹配索引。工厂返回 null 表示本次跳过且不记录错误，后续匹配实体会再次尝试工厂。

## 示例

- `Examples/EntityComponent.md`
- `Examples/EntityComponentExample.cs`

组件块第 2 版在全部记录后追加所属物品编号。读档时先转换编号，实体槽位复用且物品不同时初始化为默认状态。第 1 版记录没有物品编号，仍按组件声明匹配。尚未加载的星球保留挂起数据。
