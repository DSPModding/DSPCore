# Galaxy Lifecycle Example

Use this when a feature needs state above a single planet factory.

Use `mod.RegisterStarSystem<TSystem>(...)` or `mod.RegisterGalaxySystem<TSystem>(...)` when the system has a parameterless constructor. Pass a factory instead when the constructor needs `StarData` or `GalaxyData`. Query the current instances with `star.TryGetStarSystem` and `galaxy.TryGetGalaxySystem` once the game has initialized them.

恒星与银河系统可以用无参构造或工厂回调注册。系统创建后用当前存档的恒星、银河对象和对应系统 ID 查询，切换存档时请重新获取对象。
