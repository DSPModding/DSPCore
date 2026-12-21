# Planet System Example

Use this when a mod needs one state object per loaded planet factory. The system ID is stable save identity and should not be renamed after release.

Use `mod.RegisterPlanetSystem<TSystem>(...)` when the system has a parameterless constructor. Pass a factory to `mod.RegisterPlanetSystem(systemId, factory => new MySystem(factory))` when the constructor needs the planet factory.

每座已加载工厂可拥有一个同 ID 的系统。使用 `mod.RegisterPlanetSystem<TSystem>(...)` 注册无参构造的系统，也可以传入接收 `PlanetFactory` 的工厂回调。
