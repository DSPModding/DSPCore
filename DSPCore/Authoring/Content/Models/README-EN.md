# Models And Prefabs

Clones borrow LOD meshes, LOD vertex buffers and the starmap vertex buffer from the source. DSPCore detaches borrowed references before vanilla cleanup releases the clone’s own replacements. Keep the source alive while its clones are in use.

`data.AddBuildingModel(item, "tower", prefabPath, descFields)` allocates the ID by stable key. The game must be able to load the prefab at that resource path. `RegisterModel` and `RegisterSignal` accept a proto and a `ProtoStableId`. Use `FindModel`, `FindSignal`, `TryResolveModelId` or `TryResolveSignalId` for keyed lookups. Loading refreshes planetary, space and raycast caches.

For fixed IDs, use `data.AddBuildingModel(item, id, prefabPath, descFields)` to bind a distinct model to a building using a prefab path. Model IDs range from 1 to 2047. DSPCore rebuilds the model index and populates the factory prefab cache after preload.

`AddBuildingModel` preserves explicit item types, including logistics and defense. Only `EItemType.Unknown` defaults to `EItemType.Production`.

The Models module lets mods declare a new `ModelProto` cloned from an existing model and configure both `ModelProto` and `PrefabDesc` before final proto cache rebuilds.

## What This Module Provides

- Mods do not need to expand `LDB.models.dataArray` manually.
- DSPCore applies model clones after `DataFinalFixes`, then rebuilds `ModelProto` derived caches and `PlanetFactory.PrefabDescByModelIndex`.
- Clones copy private path fields from `ModelProto` and public arrays from `PrefabDesc`. Source prefab material instances are deep-copied to independent `Material` instances, so configuration callbacks cannot mutate source materials.
- When the caller already has a `ModelProto`, use `sourceModel.CloneAsModel(...)` directly. Use `Models.CloneModel(...)` only when the caller only has a model index.

## Models from mounted prefabs

Mount the bundle before registering a free model ID. DSPCore calls `configureModel` before vanilla preload, which also looks for a sibling `-cl` collider. It applies the optional material array to the base and first LOD before `configurePrefab`. A missing prefab or occupied ID is reported and the model is skipped.

```csharp
pack.MountAssetBundle("models.bundle", "Assets/example/models/", "assets/models/");
Models.FromAssetBundle(1455, pack.OwnerModGuid, "Assets/example/models/machine", materials);
```

## Capability: Declare Model Clones

```csharp
sourceModel.CloneAsModel(
    modelIndex: 1454,
    ownerModGuid: "com.example.my-mod",
    configureModel: static model => model.Name = "Example Cloned Model",
    configurePrefab: static prefab => prefab.modelIndex = 1454);
```

`CloneAsModel(...)` uses the current `ModelProto.ID` as the source model index. Runtime re-reads the source model from LDB and creates the clone later, so this call only records a declaration and does not immediately return a new model instance.

If you only have the source model index, use:

```csharp
Models.CloneModel(
    sourceModelIndex: 230,
    modelIndex: 1454,
    ownerModGuid: "com.example.my-mod");
```

`Models.Register(new ModelDescriptor(...))` remains the advanced path for configuration-driven or batch construction.

Model IDs range from 1 to 2047; a clone declaration's source model index must also be within 1..2047 and cannot equal its target index. The owner mod GUID must be nonempty and contain no control characters, and prefab paths are limited to 1024 UTF-8 bytes. Invalid declarations or target IDs already claimed by another mod are rejected without replacing the existing claim. Register every model declaration before the final proto cache rebuild applies model projection (and no later than the `DataFinalFixes` phase); registering after projection was applied throws `InvalidOperationException` without leaving an unapplied declaration. A model whose configuration callback fails is reported and skipped without blocking other mods' models.

## Capability: Replace Prefab Materials

`PrefabMaterialOverride` targets a material slot with either an existing `Material` or a material path resolved from a mounted bundle or Unity resources. `lod: -1` replaces base `materials`; `lod: 0..` replaces the matching `lodMaterials` layer, and `blueprint: true` targets `lodBlueprintMaterials`.

```csharp
sourceModel.CloneAsModel(1454, ownerModGuid, null, null, materialOverrides: new[]
{
    new PrefabMaterialOverride(0, "Assets/example/models/glow"),
    new PrefabMaterialOverride(1, replacementMaterial, lod: 0)
});

newModel.OverridePrefabMaterials(new PrefabMaterialOverride(0, "Assets/example/models/glow"));
itemBuilder.OverridePrefabMaterials(new PrefabMaterialOverride(0, "Assets/example/models/glow"));
```

Clone material overrides run after `ConfigurePrefab` and only change the cloned material arrays, leaving the source model untouched. New `ModelProto` instances pair with `MountAssetBundle(...)` for prefab and material resources. Missing material paths, slots, or LOD layers throw with the model index in the message.

## Boundaries

- A model can use a clone created earlier in the same batch as its source. DSPCore clones public array fields and deep-copies cloned prefab material instances; meshes, prefabs, textures and scalar material references keep their Unity object identity, as do explicitly supplied material override instances.
- Authors must choose a unique `modelIndex`; a conflicting claim is rejected without replacing another mod's descriptor.
- This module does not create items or recipes; it is usually used together with Items/Recipes.

## Examples

- `Examples/CloneModel.md`
- `Examples/CloneModelExample.cs`
