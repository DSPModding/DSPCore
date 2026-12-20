# Models and prefabs

Use a bound `mod` and local stable keys to reuse a vanilla appearance or import a prefab. DSPCore allocates model IDs from 1 through 2047, records save identities, inserts the models into LDB and rebuilds indices. Authors can leave renderer initialization to the game.

## Clone and recolor

```csharp
mod.CloneModel("tower-copy", 230);
mod.RecolorModel("blue-tower", 230, new Color32(60, 130, 210, 255));
```

Call these `mod` methods before `Data` starts. They read the source during `Data`. Pass `source.ID` if you have the object. The source must have a valid loaded `PrefabDesc`. Recoloring targets `_Color` on the copy’s base and regular LOD materials at the specified slot, defaulting to `slot = 0`. Unsupported layers are skipped. Registration fails if no layer matches. Other slots, blueprint materials and the original model keep their colors even when they share a material.

Cloning copies model paths, public prefab arrays and the materials in those arrays. Explicit replacements, scalar materials, textures and prefab objects retain their references. Clones borrow LOD meshes, vertex buffers and the starmap vertex buffer. DSPCore detaches these resources before freeing a clone. Keep the source alive while its clones are in use.

## Import from a bundle

```csharp
pack.MountAssetBundle("models.bundle", "Assets/example/models/", "assets/models/");
mod.ImportModel("machine", "Assets/example/models/machine", materials);
```

Mount the path before `Data` runs. It must resolve to a `GameObject` and fit within 1024 UTF-8 bytes. A missing path receives no ID. Vanilla preload looks for a matching `-cl` collider. A nonempty material array replaces base materials and the first LOD before the optional `configurePrefab` callback. DSPCore copies the array and shares the material objects. Callback failures produce diagnostics and leave the registered model in place.

## Use the ID within a phase

```csharp
mod.Data(data => {
    var model = data.ImportModel("press", "Assets/example/models/press");
    item.ModelIndex = model.ID;
});
```

In `Data`, `DataUpdates` or `DataFinalFixes`, use `data.CloneModel`, `data.RecolorModel` and `data.ImportModel` to get a `ModelProto` with its ID immediately. Prefab configuration runs once during the final cache rebuild. An imported model awaiting preload cannot serve as a clone source. Look up keys with `data.FindModel("press")` or `data.TryResolveModelId`. Use `other.mod:press` across mods. Declare each model key once per mod. Duplicate declarations, closed phases and `PostLoad` registrations fail. Legacy fixed-ID clones can still replace the specified target. Use stable keys for new models.

`data.AddBuildingModel(item, "tower", prefabPath, descFields)` binds a building to a game-loadable prefab and also accepts a fixed ID. It preserves explicit item types and defaults only `Unknown` to `Production`. `data.RegisterModel` and `data.RegisterSignal` accept a proto and `ProtoStableId`.

## Replace individual materials

Use `model.OverridePrefabMaterials(new PrefabMaterialOverride(0, material))` on a new model or `OverridePrefabMaterials` on a building builder. Pass a material or resource path. The default `lod = -1` selects base materials. Nonnegative values select an LOD. Blueprint layers require both `blueprint: true` and a nonnegative LOD. Missing materials and slots produce errors.

Model preload precedes item preload. DSPCore then refreshes planet, space and raycast caches. `GameMain.Awake` creates GPU and blueprint GPU instances. Existing storage tables receive updates for inserted items, and production masks are recalculated after veins and themes.

See the [scenario](Examples/CloneModel.md) and [sample code](Examples/CloneModelExample.cs).
