# Galaxy and star callbacks

Use `mod.OnGalaxyTick` after sector updates or `mod.OnStarTick` to sample each populated star slot. Both receive the target and tick.

Subscribe during startup and dispose the returned handle to stop. Failures are isolated per callback. Store your own state using [Save](../Saves/README-EN.md). Legacy system records are preserved. See the [sampler](Examples/GalaxyLifecycleExample.cs).
