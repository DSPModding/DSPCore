# Blueprint Parameters

The Blueprints module provides tagged parameter blocks for building copy-paste, blueprints, and prebuild restore. Mods do not compete for fixed slots inside vanilla `int[] parameters`; they register stable `BlockId` values, and DSPCore encodes blocks at the end of the parameter array. Simple cases use `Blueprints.Register(blockId, ownerModGuid, copy, paste, ...)` with direct `int[]` payloads; use `BuildingParameterDescriptor` when full block objects are needed.

## What This Module Provides

- Multiple mods can share one `BuildingParameters.parameters` array without overwriting each other.
- Block IDs and owner GUIDs must be nonempty after trimming. Owners may replace their own callbacks. Another mod claiming the same ID gets an `InvalidOperationException` and the original registration remains active.
- Copy, blueprint export, blueprint import, paste, and prebuild apply use the same block ID.
- `CanPaste` can reject incompatible parameter blocks. Direct `PasteToFactoryObject` calls also run `CanPaste`; an invalid target entity, stale entity ID, or missing prefab during prebuild apply prevents paste or `applyPrebuild` callbacks.
- Copying a prebuild merges updated blocks by `BlockId` and keeps existing blocks from unregistered mods or descriptors whose `copy` returns `null`.

## Capability: Short Integer Parameter Blocks

```csharp
Blueprints.Register(
    blockId: "com.example.mode",
    ownerModGuid: "com.example.my-mod",
    copy: static (factory, objectId) => new[] { 1 },
    paste: static (factory, entityId, data) =>
    {
        int mode = data.Length > 0 ? data[0] : 0;
    });
```

The short entry wraps the `int[]` returned by `copy` into a `BuildingParameterBlock` with `blockId`, and paste/prebuild callbacks receive only the payload array. `canPaste` and `paste` run only for positive entity IDs. Pasting onto a prebuild preserves the blocks for `applyPrebuild` with the new entity ID after construction. Use `Blueprints.Register(new BuildingParameterDescriptor(...))` when you need to construct blocks manually, reuse advanced checks, or extend non-standard transfer semantics.

Before prebuild construction, DSPCore detaches extension blocks from `prebuildPool` parameters before vanilla `CreateEntityLogicComponents` runs, so large miners, inserters, and geothermal buildings do not read block integers as vanilla parameters. `applyPrebuild` runs only after a valid entity with a prefab exists, at the vanilla `ApplyPrebuildParametersToEntity` point, and the original prebuild parameters are restored at that stage.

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

For private payloads containing IDs, set `RemapIds = (data, map) => data[0] = map(ProtoKind.Item, data[0])` on `BuildingParameterDescriptor`. Only map known ID fields. The callback collects references on a copy during export and applies the mapping on import. Preserve the array length and layout and avoid external side effects. Blocks without a callback retain their values. If one mod's `RemapIds` throws, DSPCore reports the error and keeps that block's original data while other mods' blocks and custom buildings still export or import.
