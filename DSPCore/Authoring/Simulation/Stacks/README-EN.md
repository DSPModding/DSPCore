# Stack Modifiers

Mods can use `Stacks` to set different capacities for the player inventory, ordinary storage boxes, and the logistics delivery package. DSPCore combines declarations into three capacity tables used by vanilla insertion, delivery, dispenser capacity estimates, and sorting. Mecha fuel, ammunition, bomb, and fighter slots retain their vanilla equipment capacities.

## Registration and Refresh

Call `mod.StackModifier(...)` in the plugin's `Awake` or during a proto data phase. Use `Stacks.Register(...)` when you have a mod GUID directly. A declaration replaces the previous one with the same owner GUID and ID. Select one container with `StackScope.PlayerInventory`, `StorageBox`, or `DeliveryPackage`, or use `All` for all three. Items must match every supplied filter, including `itemId`, `itemType`, and `predicate`.

DSPCore refreshes after proto loading and after a save loads. Call `Stacks.Refresh()` on the main thread when a technology or setting changes an `isEnabled` condition. A refresh evaluates the conditions and updates the player inventory, delivery package, and storage on loaded planets. `Stacks.GetCapacity(itemProto, scope)` reports the nominal capacity for the selected item and container. Before a refresh, diagnostic entries are marked as pending; the diagnostic snapshot shows the policy, owning mods, and enabled states from the latest refresh.

When every declaration is disabled, or when no stack declarations remain after a restart, refresh and save loading restore manually managed player inventory, ordinary storage box, and delivery package slot capacities to the baseline capacity table while preserving existing counts and proliferation points. Restoration touches only valid item grids in managed containers; fuel, ammunition, and other third-party or non-standard storage grids, as well as invalid or unmanaged slots, stay unchanged. Registration, queries, evaluation, and refresh snapshots are lock-protected.

## Aggregation

`FlatAdd` adjusts the base amount. `AddBonus` is a ratio, where `1` adds 100%. `Multiply` supplies a final scale factor. Players can change the aggregation policy in the DSPCore tab of the vanilla settings window. The choice takes effect immediately.

| Policy | Calculation |
| --- | --- |
| `Additive` (default) | Add all flat amounts to the base, multiply by `1 + sum of ratio bonuses`, then apply every multiplier. |
| `MaxOnly` | Take the largest declared flat amount, ratio bonus, and multiplier individually, then use the default formula. |
| `Multiplicative` | Sum flat amounts, compound the ratio bonuses as individual `1 + ratio` factors, then apply every multiplier. |

Capacities are rounded and bounded to `1..100_000_000`. The delivery package keeps its vanilla technology multiplier and request calculation. DSPCore also limits the base capacity so the technology-adjusted capacity stays within 100 million and the request quantity stays in the integer range. When a lower capacity leaves an overfilled slot, the slot keeps its items and proliferation points and accepts more items once it has room. Sorting waits until overfilled slots are within capacity, and the remainder of a failed transfer goes back to its source slot.

[Inventory research and delivery example](Examples/StackCapacityScenario.md)
