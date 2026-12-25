# Factory callbacks

Use `mod.OnBeforeFactoryTick` and `mod.OnFactoryTick` for the factory, tick and local factory flag around production. `mod.OnAfterLabOutput` receives the factory and tick after lab output. `mod.OnPowerTick` runs after power processing and `mod.OnFactoryDraw` during local rendering. Production and lab callbacks run on the main thread. Power updates can overlap on workers. Keep Unity UI on the main thread.

Subscribe during startup and dispose the returned handle to stop. Failures are isolated per callback. Store your own state using [Save](../Saves/README-EN.md). Legacy system records are preserved. See the [sampler](Examples/PlanetSystemExample.cs).
