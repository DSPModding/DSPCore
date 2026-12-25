# Blueprint Parameters

Register a local key such as `storage`. DSPCore adds the bound GUID when saving, so two mods may use the same key. Legacy records without an owner are applied only when the key has one owner.

The Blueprints module provides tagged parameter blocks for building copy-paste, blueprints, and prebuild restore. Mods do not compete for fixed slots inside vanilla `int[] parameters`; they register stable `BlockId` values, and DSPCore encodes blocks at the end of the parameter array. Use `mod.RegisterBlueprint(blockId, copy, paste)` to handle integer payloads.

## What This Module Provides

- Multiple mods can share one `BuildingParameters.parameters` array without overwriting each other.
- Block IDs and owner GUIDs must be nonempty after trimming. Owners may replace their own callbacks.
- Copy, blueprint export, blueprint import, paste, and prebuild apply use the same block ID.
- `CanPaste` can reject incompatible parameter blocks. Direct `PasteToFactoryObject` calls also run `CanPaste`; an invalid target entity, stale entity ID, or missing prefab during prebuild apply prevents paste or `ApplyPrebuild` callbacks.
- Copying a prebuild merges updated blocks by `BlockId` and keeps existing blocks from unregistered mods or descriptors whose `copy` returns `null`.

## Capability: Short Integer Parameter Blocks

Suppose your `TowerComponent.FullStack` controls whether a fractionator waits for a full stack before output. Skip buildings without this component and use the same setter for existing and newly constructed towers.

For `BuildingType.Other` buildings such as fractionators, DSPCore can paste settings when vanilla declines. The target must be a built entity with the same item ID as the source. At least one registered block must be present, and every registered block must explicitly pass `CanPaste` before any writes. Unknown blocks are ignored. Preview and direct paste each run validation. DSPCore fills in missing copy and paste tips using the game’s localized messages.

```csharp
mod.RegisterBlueprint("tower-full-stack",
    (factory, id) => factory.TryGetComponent<TowerComponent>(id, out var tower)
        ? new[] { tower.FullStack ? 1 : 0 } : null,
    Apply, o =>
    {
        o.CanPaste = (factory, id, data) => data.Length == 1 && data[0] is 0 or 1
            && factory.TryGetComponent<TowerComponent>(id, out _);
        o.ApplyPrebuild = Apply;
    });

static void Apply(PlanetFactory factory, int id, int[] data)
{
    if (data.Length == 1 && data[0] is 0 or 1 && factory.TryGetComponent<TowerComponent>(id, out var tower))
        tower.FullStack = data[0] == 1;
}
```

The short entry wraps the `int[]` returned by `copy` into a `BuildingParameterBlock` with `blockId`, and paste/prebuild callbacks receive only the payload array. `CanPaste` runs before vanilla moves items or writes settings. Positive IDs refer to entities and negative IDs to prebuilds. Keep this callback read-only. A veto or exception rejects the whole paste. If another patch cancels the operation, DSPCore skips dispatch and adds no success feedback. Only built entities receive `paste`. Prebuilds keep the blocks and copy and construction read only the first `paramCount` entries. Set `ApplyPrebuild` to receive the new entity ID after construction. Omitting it skips that callback without invoking `paste`. Set `CanPaste`, `ApplyPrebuild` or `RemapIds` in the optional configuration callback.

Before prebuild construction, DSPCore detaches extension blocks from `prebuildPool` parameters before vanilla `CreateEntityLogicComponents` runs, so large miners, inserters, and geothermal buildings do not read block integers as vanilla parameters. DSPCore restores the original parameters at the vanilla apply point and preserves converted inserter durations. When construction succeeds, it attaches mod components before dispatching `ApplyPrebuild` once. Use `factory.TryGetComponent<T>` and handle missing components if matching or creation failed. A construction exception discards pending callbacks. Direct calls outside construction still dispatch when the vanilla parameter method returns.

## Boundaries

- Block payloads are currently `int[]`; mods should encode complex binary state themselves.
- `BlockId` must stay stable.
- DSPCore moves and dispatches parameter blocks, but it does not understand mod-specific business semantics.

Vanilla blueprints store each building's parameter count as a signed 16-bit integer. If vanilla parameters and extension blocks together exceed `32767` integers, DSPCore keeps the vanilla parameters, skips all extension blocks for that building and logs a warning.

## Examples

- `Examples/BuildingParameters.md`
- `Examples/BuildingParametersExample.cs`

## Sharing blueprints with mods

Both share-string methods work on a temporary copy. Vanilla-only content keeps the original format. For managed references or tagged blocks, the vanilla body omits mod buildings, disconnects their edges and clears affected icons, recipes and filters. A record inside GZip carries the referenced identities, omitted buildings, changed parameters and links. DSPCore restores the original share string using local IDs. Missing identities, invalid checksums or callback errors leave the vanilla body intact and produce a warning. Re-exporting in vanilla discards the extension.

For private payloads containing IDs, pass `options => options.RemapIds = (data, map) => data[0] = map(ProtoKind.Item, data[0])` if the first value is always an item ID. Only map known ID fields. The callback collects references on a copy during export and applies the mapping on import. Preserve the array length and layout and avoid external side effects. Blocks without a callback retain their values. A missing identity reported by the strict ID mapper aborts the import and leaves a shared blueprint's vanilla body intact. If the mod callback itself throws, DSPCore reports the error and keeps that block's original data while other mods' blocks and custom buildings still export or import.
