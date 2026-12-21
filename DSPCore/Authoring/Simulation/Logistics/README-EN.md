# Logistics Ship Modifiers

This capability lets mods adjust sail speed and warp speed per logistics ship during the station ship tick and compose a multiplier onto the trip energy cost.

See the [ship example](Examples/LogisticsTuningExample.cs) for registration and disposal. `mod.RegisterLogisticsShipModifier(...)` and `mod.RegisterLogisticsTripEnergyModifier(...)` register speed and energy callbacks for the bound mod. Callbacks can run on simulation workers. Avoid allocations, UI calls and registry mutations. `ShipIndex` indexes the station's current `workShipDatas` array and may change as ships return.

## When to use

Use it for ship speed bonuses, warp tuning, station or ship-ordinal specific effects, or modifying the power cost of one interstellar trip. Purely visual client mods do not need this capability.

Enable predicates run outside the registry lock. Registrations, replacements and removals during evaluation join the current refresh. Simulation workers keep the previous complete snapshot until publication. Predicates should stabilize rather than creating new registrations on every evaluation.

## Key parameters

- `id`: registering the same ID again replaces this mod’s entry. Disposing the previous handle leaves its replacement active.
- `Priority`: higher values run first; equal priorities order by `ownerModGuid` then `id`.
- `ClampBoundaryOvershoot`: when enabled, per-tick displacement is limited to the remaining boundary distance before integration so high speed cannot cross the destination boundary.
- `IsEnabled`: evaluated on register, removal, or `mod.RefreshLogistics()`; modifiers returning false are excluded from the effective order.

## Runtime behavior

The ship loop entry in `StationComponent.InternalTickRemote` calls ship modifiers only when speed modifiers exist. Each ship starts from the vanilla speeds of the tick, and adjusted sail and warp speeds apply only to that ship's iteration. With no speed modifiers the patch bypasses at the loop entry. The postfix on `StationComponent.CalcTripEnergyCost` multiplies the vanilla cost by the composed multiplier and truncates to an integer when energy modifiers exist; without modifiers the vanilla result is preserved.

## Common mistakes

- Assigning `EnergyMultiplier` directly overwrites the multiplier from earlier priorities; compose onto the current value instead.
- Changing state read by `IsEnabled` every frame without calling `mod.RefreshLogistics()` leaves the effective order stale.
- Vanilla only enables warp when warp speed exceeds sail speed by more than 1, so `WarpSpeed` changes should account for `SailSpeed`.

## Belt endpoints

Use `path.TryPutAtHead(itemId, stack, inc)` in simulation code to insert a stack. An occupied head returns `false`. `path.TakeAtRear(out var count, out var inc, filter)` returns the item ID. Filter 0 accepts any item. A failed pickup returns zero for ID, count and total spray points. Both use the vanilla buffer lock. Multiplayer synchronization stays with the caller.
