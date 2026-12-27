# Icons

Mount embedded PNGs, a local PNG directory or an AssetBundle as Unity resource paths. DSPCore loads and caches sprites and applies the final paths to protos before atlas creation. Mods can use the paths directly without allocating individual icon IDs.

## Choosing a builder icon

Item, recipe and tech builders accept `.Icon("Assets/example/icons/iron", fallbackPath: "Icons/Tech/1134")`. Both arguments accept a mounted path, a vanilla Resources key or a PNG file relative to the mod's resource root. DSPCore tries the fallback only if the primary source fails. Calling `Icon` again replaces both choices, even if the old path mounts later.

A resolved vanilla or mounted key is available in `Proto.IconPath` for reuse. A loose PNG binds its sprite and leaves the path empty. Mount its directory first if you need a reusable key. Omit `Icon` to let a recipe inherit its first product's icon.

## Changing existing icons

```csharp
var mod = DspCore.Bind(this);
var source = mod.Resources.FromAssembly("Example.Resource.dll");
mod.ModifyProtos(data =>
{
    var item = data.GetItem(1001);
    if (item != null) item.IconPath = source.Path("icons/iron");
});
```

The example uses the manifest name `Example.Icons.iron.png`. For images embedded in the plugin, use `mod.Resources.FromAssembly(mod.Assembly)`. `FromAssetBundle` and `FromDirectory` offer other sources. See the [path rules](../../Foundation/Resources/README-EN.md#virtual-icon-paths). New protos can use the same full virtual paths at creation. UI code can reuse sprites with `ModResources.TryGetIcon(path, out var sprite)` or `Resources.Load<Sprite>(path)`.

Mount in Awake and edit existing protos in ModifyProtos or FinalizeProtos. Virtual paths ignore case, use forward slashes and omit the extension. Before building the atlas, DSPCore checks `IconPath` on items, recipes, techs and signals. A mounted path refreshes a cached sprite. Unmatched paths retain their existing handling. Vanilla tutorials have no icon field.

Explicit recipe icons take priority. Recipes with empty paths and no separate binding inherit the first product's sprite. An item supplies a building model icon only when that model lacks one. Remounting replaces the same mod's cache under that prefix. A different mod cannot claim it. Changing paths or remounting after atlas creation does not automatically rebuild the atlas.

## Conveyor cargo materials

Set an `IconToolNew.IconDesc` with `item.SetCargoIconDesc(desc)`. DSPCore copies the material fields, so the call works before final ID assignment. The last setting wins. `SetCargoColors(face, side)` specifies only face and side colors and uses defaults for the remaining fields. Atlas creation writes material parameters by final item ID and leaves icon pixels unchanged.

```csharp
desc.metallic = 0.8f;
desc.smoothness = 0.5f;
item.SetCargoIconDesc(desc);
```

## Atlas capacity and texture formats

When IconSet is created or rebuilt, DSPCore counts distinct sprites and texture rectangles for items, veins, recipes, techs and signals. It reserves slot 0 and requests the smallest square that fits, from 25×25 to 64×64. For example, 624 icons fit in 25×25, 625 need 26×26 and 700 need 27×27. Each cell is 80×80 pixels. A loaded atlas keeps its size until destroyed and recreated.

The active grid sets the material buffers, text UVs, UI sampling and world shaders. If the D3D11 patch is unavailable or fails, DSPCore keeps the active shader grid (initially 25). Up to 4,095 icons fit at 64×64. Excess icons map to empty slot 0 and produce a warning, with signals packed before techs on overflow.

Decoded PNGs become mipmapped `ARGB32` textures with bilinear filtering and Clamp wrapping. Bundle textures retain their imported formats. Atlas writes sample icons through a temporary `RenderTexture` if they differ from `ARGB32` or `80×80`. Keep AssetBundles loaded while the resources are in use.

[Replace an icon](Examples/IconSetRegistration.md) · [Mount three sources](Examples/VirtualIconMounts.md) · [Package a resource DLL](Examples/ResourceDllPackaging.md)
