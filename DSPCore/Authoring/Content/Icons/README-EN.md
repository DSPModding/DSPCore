# Icons

The Icons block lets a mod register icon resources by stable id and apply them to target item, recipe, tech, or signal protos after proto cache rebuilds. Building models and recipes without their own icons inherit item icons. A failing target resolver skips only its binding. Asset load failures still allow fallback icons.

## Capability: Configure Cargo Materials

Use `item.SetCargoIconDesc(material)` or the fluent builder's `.CargoIconDesc(material)` with an `IconToolNew.IconDesc` to set the full conveyor cargo material. The existing `SetCargoColors(face, side)` / `.CargoColors(face, side)` still sets only face and side colors while preserving the original default material parameters.

```csharp
var cargo = new IconToolNew.IconDesc
{
    faceColor = face,
    sideColor = side,
    faceEmission = new Color(0f, 0f, 0f, 1f),
    sideEmission = new Color(0f, 0f, 0f, 1f),
    iconEmission = new Color(0.2f, 0.2f, 0.2f, 1f),
    reserved0 = default,
    reserved1 = default,
    metallic = 0.8f,
    smoothness = 0.5f,
    solidAlpha = 1f,
    iconAlpha = 1f,
    iconVari = 0f,
    liquidity = 0f
};

itemProto.SetCargoIconDesc(cargo);
Icons.RegisterCargoIconDesc(9554, cargo);
data.CreateItem("chip").CargoIconDesc(cargo).StackSize(100);
```

Vanilla `IconSet` reserves 40 floats per icon in `itemDescArr`, ordered as seven RGBA groups: `faceColor`, `sideColor`, `faceEmission`, `sideEmission`, `iconEmission`, `reserved0`, `reserved1`; then `metallic`, `smoothness`, `solidAlpha`, `iconAlpha`, `iconVari`, `liquidity`, and `prop0` through `prop5`. `IconToolNew.IconDesc` fields `name`, `id`, `texture`, and `commit` are not written to the atlas.

Fields are copied when called, so mutating the passed object later does not change the registered result. The last setting for an item wins, and calls work before final item IDs are assigned. Atlas creation writes the material into `IconSet` using the final item ID; it does not modify icon pixels or create item protos. `SetCargoColors` defaults are black `faceEmission`/`sideEmission` with alpha 1, `iconEmission` `(0.2, 0.2, 0.2, 1)`, `metallic` 0.8, `smoothness` 0.5, `solidAlpha` and `iconAlpha` 1, and the existing atlas values for other fields.

## What This Block Gives You

- You do not need to repeat PNG loading, Unity Resources / AssetBundle loading, sprite caching, and fallback logic in every capability.
- If one mod has a shared resource root, `ModResources.Pack(...)` can register icons without repeating `ownerModGuid` and path prefixes.
- When the target kind is clear, use `pack.ItemIcon(...)`, `RecipeIcon(...)`, `TechIcon(...)`, or `SignalIcon(...)` without repeating `ProtoKind`. The current game has no icon field on `TutorialProto`, so `TutorialIcon(...)` registers a resource without changing the tutorial display.
- Other modules can reference a stable `IconId` instead of depending directly on file paths.
- Icons can declare a target Proto, and DSPCore resolves the target and writes `_iconSprite` at runtime.
- Load failures and missing targets are logged centrally.

## Capability: Register Shared Icons Through A Resource Pack

```csharp
var pack = ModResources.Pack(
    ownerModGuid: "com.example.my-mod",
    rootPath: "assets/icons",
    assembly: typeof(MyPlugin).Assembly);

pack.IconFromFile("example-file-icon", "example-icon.png", fallbackIconId: "default-machine");
pack.IconFromEmbedded("example-embedded-icon", "ExampleMod.Assets.example-icon.png");
pack.IconFromAssetBundle("example-bundle-icon", "example-icons", "example-machine");
pack.ItemIcon("example-machine", "example-machine.png", itemId: 9554);
```

The pack resolves relative paths under `RootPath` through the shared Resources path rules, so `"example-machine.png"` becomes `"assets/icons/example-machine.png"`. `ItemIcon` / `RecipeIcon` typed helpers automatically select the target `ProtoKind`. Embedded resource names are not combined with the root because they must be assembly manifest resource names.

## Capability: Register Independent Shared Icons

```csharp
Icons.FromResources(
    id: "example-icon",
    ownerModGuid: "com.example.my-mod",
    resourcesPath: "icons/example-icon");

Icons.FromFile(
    id: "example-file-icon",
    ownerModGuid: "com.example.my-mod",
    filePath: "assets/example-icon.png",
    fallbackIconId: "example-icon");

Icons.FromEmbedded(
    id: "example-embedded-icon",
    ownerModGuid: "com.example.my-mod",
    assembly: typeof(MyPlugin).Assembly,
    resourceName: "ExampleMod.Assets.example-icon.png");

Icons.FromAssetBundle(
    id: "example-bundle-icon",
    ownerModGuid: "com.example.my-mod",
    bundlePath: "assets/example-icons",
    assetName: "example-machine");
```

The pack typed helpers are short forms of this advanced entry. `pack.ItemIcon(...)` reuses the pack owner/root and fixes `targetKind` to `ProtoKind.Item`.

`AssetPath` can be a Unity `Resources` sprite path, a local PNG file path, an embedded PNG in a loaded assembly through `FromEmbedded`, or a `Sprite` / `Texture2D` inside an AssetBundle through `FromAssetBundle`. Keep `Id` stable so Tabs, ProtoRegistration, or your own module code can reference it.

## Virtual Paths and Standalone Resource DLLs

Mount a resource DLL, an AssetBundle, or a local PNG directory under a virtual `Resources` path such as `Assets/example/icons/machine`. Set a proto's `IconPath` to that path or pass it to `.Icon(...)` on an item, recipe, or tech builder. If `.Icon(...)` is called before the matching virtual icon is mounted, the mount writes the path back to the proto's `IconPath`. Virtual paths and mount prefixes match case-insensitively; a texture-only icon is wrapped in a cached `Sprite` when resolved. [Mounting and path rules](../../Foundation/Resources/README-EN.md#virtual-icon-paths)

Use `Icons.FromAssemblyFile(...)` to share a single icon from a standalone DLL, or `Icons.BindAssemblyFileToProto(...)` to bind it to a proto. Each of the three builders also has `.IconFromAssetBundle(bundlePath, assetName)` and `.IconFromEmbedded(assembly, resourceName)` for individual assets.

PNG images become mipmapped `ARGB32` textures with bilinear filtering and Clamp wrapping. AssetBundle textures use their imported dimensions and formats.

## Automatic IconSet Atlas Expansion & Normalization (Beyond 625 Icons)

Vanilla `IconSet` packs all item, vein, recipe, tech, and signal sprites into a fixed `25x25` (625-slot, `2000x2000`) atlas, causing `图标图集空间不足！` warnings in multi-mod setups and forcing mods to mask out tech icons or replace `IconSet.Create()`. Vanilla `Graphics.CopyTexture` also emits Unity errors for BC7-compressed or non-`80x80` sprites.

DSPCore takes over `IconSet.Create()` automatically:

- **Lossless dynamic expansion**: Keeps the zero-overhead vanilla `25x25` layout when unique icons <= 624, and automatically expands to `32x32` (1,024), `40x40` (1,600), `50x50` (2,500), or `64x64` (4,096) when needed—growing `itemDescArr` / `itemIconDescBuffer`, updating `TextIconMapping` UVs and all 7 UI grid `_Grid` vectors, and patching the 8 world-space IconSet shaders in memory so **no tech or recipe icons need to be masked**.
- **Format & size normalization**: Automatically blits non-`ARGB32` (such as BC7/DXT5) or non-`80x80` sprites via a temporary `RenderTexture`, eliminating `Graphics.CopyTexture` errors.
- **Read-only diagnostics**: Query the active atlas metrics at runtime through `Icons.AtlasGridCount`, `Icons.AtlasCapacity`, and `Icons.AtlasUsedCount`.

## Capability: Apply Icons To Target Proto Objects

If a descriptor specifies `TargetKind` and `TargetProtoId`, DSPCore tries to write the resolved sprite to that target Proto:

```csharp
Icons.BindToProto(
    id: "example-item-icon",
    ownerModGuid: "com.example.my-mod",
    assetPath: "assets/example-item.png",
    targetKind: ProtoKind.Item,
    targetProtoId: 9554,
    fallbackIconId: "example-icon");
```

## What DSPCore Does After The Call

- Registration only stores the icon descriptor; within the same mod, registering the same `Id` again replaces the earlier one, another mod claiming that `Id` throws `InvalidOperationException`, and empty `Id` or `OwnerModGuid` values are rejected.
- Single-icon entries on `ModResourcePack` supply the owner and relative paths and register a regular `IconDescriptor`.
- Icon resolution recognizes internal `embedded://` and `assetbundle://` paths. Normal paths first try `Resources.Load<Sprite>`, then `Resources.Load<Texture2D>` wrapped in a `Sprite`, and finally read a PNG file path.
- Local PNG and AssetBundle paths resolve through `DspCore.Resources`: runtime tries the original path first, then checks resource roots registered by the icon owner.
- `FromEmbedded` uses an internal `embedded://` path convention. Runtime reads the manifest resource stream from an assembly already loaded into the current AppDomain.
- `FromAssetBundle` uses an internal `assetbundle://` path convention. Runtime caches the AssetBundle, loads a `Sprite` by asset name, and falls back to a `Texture2D` wrapped in a `Sprite`.
- If the primary icon fails to load, DSPCore follows `FallbackIconId` until it finds an icon or detects a cycle. A cycle stops the search and logs a warning.
- Replacing a descriptor or remounting a virtual path takes effect on the next lookup. Bind the icon again to update an existing `Sprite` reference.
- During proto derived-cache rebuild, DSPCore applies icons that declare target protos and writes the target `_iconSprite`.

## What This Block Does Not Own

- It does not create protos; target items, recipes, techs, and other protos must already exist.
- It does not own localization text; use Resources for text.
- It does not make external PNG paths stable across machines unless a resource root is registered. Published mods should use deterministic paths or register a root through `ModResources.Root(...)` / `ModResources.Pack(...)`.
- Typed bindings for embedded resources and AssetBundles are not expanded separately yet. Use `BindEmbeddedIconToProto(...)` or `BindAssetBundleIconToProto(...)` for complex sources.
- AssetBundle unloading is not owned here; mods that need finer lifecycle control should manage separate bundles themselves.
- It does not handle icon art quality, dimensions, or transparent edges for you.

## Examples

- `Examples/IconSetRegistration.md`
- `Examples/IconSetRegistrationExample.cs`
- [Mount a DLL, bundle, or directory](Examples/VirtualIconMounts.md)
