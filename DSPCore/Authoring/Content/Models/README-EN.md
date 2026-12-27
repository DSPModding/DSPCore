# Models and prefabs

Use a bound `mod` and local stable keys to reuse a vanilla appearance or import a prefab. DSPCore allocates model IDs from 1 through 2047, records save identities, inserts the models into LDB and rebuilds indices. Authors can leave renderer initialization to the game.

## Clone and recolor

```csharp
mod.CreateProtos(data =>
{
    data.CloneModel("tower-copy", sourceModelIndex: 230);
    data.RecolorModel("blue-tower", 230, new Color32(60, 130, 210, 255));
});
```

Register the callback before `CreateProtos` starts. Pass `source.ID` if you have the object. The source needs a usable prefab, a loadable path or a pending copy from another model. Recoloring targets `_Color` on the copy’s base and regular LOD materials at the specified slot, defaulting to `slot = 0`. Unsupported layers are skipped. If no layer matches, a ready model fails registration. A deferred copy reports the error during configuration and retains its ID. Other slots, blueprint materials and the original model keep their colors even when they share a material.

Cloning copies model paths, public prefab arrays and the materials in those arrays. Explicit replacements, scalar materials, textures and prefab objects retain their references. Clones borrow LOD meshes, vertex buffers and the starmap vertex buffer. DSPCore detaches these resources before freeing a clone. Keep the source alive while its clones are in use.

## Import from a bundle

```csharp
mod.Resources.FromAssetBundle("models.bundle").Mount("models", "Assets/example/models/");
mod.CreateProtos(data => data.ImportModel("machine", "Assets/example/models/machine", materials));
```

Mount the path before `CreateProtos` runs. It must resolve to a `GameObject` and fit within 1024 UTF-8 bytes. A missing path receives no ID. Vanilla preload looks for a matching `-cl` collider. A nonempty material array replaces base materials and the first LOD before the optional `.ConfigurePrefab(...)` callback. DSPCore copies the array and shares the material objects. Callback failures produce diagnostics and leave the registered model in place.

## Use the ID within a phase

```csharp
mod.CreateProtos(data => {
    var model = data.ImportModel("press", "Assets/example/models/press")
        .OverridePrefabMaterials(new PrefabMaterialOverride(0, material));
    item.ModelIndex = model.ID;
});
```

In a `CreateProtos` callback, `data.CloneModel`, `data.RecolorModel` and `data.ImportModel` return a `ModelProto` with its ID immediately. You can clone an import or call `CloneBuilding` on a new building in the same callback. When the source still needs loading or configuration, DSPCore runs its `ConfigurePrefab` once, copies the resulting prefab independently for each clone, then applies each clone’s tint and configuration. Read the finished prefabs in `ModifyProtos`.

Look up keys with `data.GetModel("press")` or `data.TryGetModelId`. Use `other.mod:press` across mods. Declare each model key once per mod. Duplicate declarations and registrations after `CreateProtos` fail.

`data.AddBuildingModel("tower", item, prefabPath)` binds a building to a game-loadable prefab. It preserves explicit item types and defaults only `Unknown` to `Production`. `data.RegisterModel` and `data.RegisterSignal` take the local identity first, followed by the proto.

## Replace individual materials

Use `model.OverridePrefabMaterials(new PrefabMaterialOverride(0, material))` on a new model or `OverridePrefabMaterials` on a building builder. Pass a material or resource path. The default `lod = -1` selects base materials. Nonnegative values select an LOD. Blueprint layers require both `blueprint: true` and a nonnegative LOD. Missing materials and slots produce errors.

Model preload precedes item preload. DSPCore then refreshes planet, space and raycast caches. `GameMain.Awake` creates GPU and blueprint GPU instances. Existing storage tables receive updates for inserted items, and production masks are recalculated after veins and themes.

See the [scenario](Examples/CloneModel.md) and [sample code](Examples/CloneModelExample.cs).
