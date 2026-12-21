# Logistics Ship Speed and Energy Example

Shows how to register a prioritized speed modifier and an energy multiplier modifier in `Awake` and dispose the handles on unload.

## Key points

- Keep the handle returned by `mod.RegisterLogisticsShipModifier` and dispose it on unload.
- Scale `SailSpeed` and `WarpSpeed` to preserve changes from earlier callbacks. Each ship starts with the current tick’s vanilla speeds.
- `options => options.ClampBoundaryOvershoot = true` limits per-tick displacement at high speed so ships do not cross the destination boundary.
- Call `mod.RefreshLogistics()` after changing state used by `IsEnabled`.

See `LogisticsTuning.md` for the paired explanation and `LogisticsTuningExample.cs` for the compiled-excluded demo code.
