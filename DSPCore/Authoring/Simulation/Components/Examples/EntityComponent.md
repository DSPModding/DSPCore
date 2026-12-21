# Entity Component Example

Use this when a building needs per-entity state and repeated tick callbacks. Register a stable component ID and match by item id, model index, or `PrefabDesc`.

Use `mod.RegisterComponent<TComponent>(...)` when the component has a parameterless constructor. Use `mod.RegisterComponent(componentId, m => m.ItemId = 9554, factory)` to construct a component from the factory, entity, prefab and prebuild context.

无参构造的组件可直接使用 `mod.RegisterComponent<TComponent>(...)`。若需在构造时获取实体或预建筑上下文，传入工厂回调。组件 ID 用于恢复存档，请保持稳定。

The component ID is written into `.dspcore` saves. Do not rename it after release unless you intentionally migrate old data.
