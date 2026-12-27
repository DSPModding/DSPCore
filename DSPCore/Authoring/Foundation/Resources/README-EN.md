# Resources and localization

Place A.dll and B.bundle next to the plugin. Open both in `Awake` and pass their paths to builders or `IconPath`.

```csharp
var mod = DspCore.Bind(this);
var a = mod.Resources.FromAssembly("A.dll");
var b = mod.Resources.FromAssetBundle("B.bundle");
var page = TabSlot.Vanilla(1);
mod.CreateProtos(data =>
{
    data.CreateItem("物品一", EItemType.Component, 100, a.Path("icons/chip"), "wp1", page.GridIndex(1, 1));
    data.CreateItem("物品二", EItemType.Component, 100, b.Path("icons/chip"), "wp2", page.GridIndex(1, 2));
});
```

The DLL can contain `A.icons.chip.png`, language files and audio together. The bundle uses `assets/icons/chip.png`. Use forward slashes and a unique manifest suffix, or specify the full name to resolve ambiguity. Use `FromAssembly(mod.Assembly)` for the plugin and `FromDirectory(".")` for loose files beside it. Opening a source leaves other sources and the plugin root unchanged. Recompile callers that used to switch the root or assembly.

DSPCore caches each source per mod. Paths are private to a source and valid until teardown. Recreate them on startup. Missing icons and ambiguous names throw. Use `a.Load<Sprite>("icons/chip")` for UI, `a.TryReadBytes("data.bin", out var bytes)` for optional files and `a.ReadBytes("data.bin")` for required files. Bundle byte reads require a TextAsset. For disk paths, `mod.Resources.ResolvePath`, `TryResolveExistingFile`, `TryReadBytes` and `TryOpenRead` use the plugin root. Close streams you open.

Use `mod.Localization.Load(a, "Locale").Load(b, "labels.json")` for a language folder and a two-level table. Import content with `mod.ImportContent(a, "content.json")`. If JSON needs fixed paths, mount `a.Mount("icons", "Assets/example/")` before importing. DSPCore reserves `Assets/DSPCore.Private/`.

Saves record the model prefab path. `Path` derives a stable prefix from the mod GUID, source kind and path relative to the resource root. Moving the plugin directory or changing the opening order preserves that path. Files outside the root use their file names. Each borrowed bundle needs a unique, nonempty name within the mod. For unnamed or duplicate bundles, or to preserve an existing save binding, specify a fixed prefix with `mod.Resources.MountAssetBundle(bundle, "Assets/example/models/", "assets/models/")`.

## Virtual icon paths

Mount icons before proto preload. Each source below uses a separate virtual prefix.

```csharp
a.Mount("icons", "Assets/example/icons/");
b.Mount("icons", "Assets/example/bundle/");
mod.Resources.FromDirectory(".").Mount("icons", "Assets/example/png/");
```

| Source | Virtual path |
| --- | --- |
| Manifest name `Example.Icons.machine.png` | `Assets/example/icons/machine`. Both `icons` matches the unique manifest prefix. |
| Bundle asset `assets/icons/machine.png` | `Assets/example/bundle/machine`. Paths start under `assets/`. |
| Local file `icons/sub/machine.png` | `Assets/example/png/sub/machine`. Subdirectories are preserved. |

Use forward slashes and end the virtual prefix with `/`. Set a proto's `IconPath` to the full virtual path or call `Resources.Load<Sprite>(path)` to get the same cached sprite. Paths match case-insensitively. The more specific prefix wins when two mounts supply the same path. Prefix misses allocate nothing and pass through to vanilla. DSPCore converts decoded PNGs to mipmapped `ARGB32`. See [changing existing icons](../../Content/Icons/README-EN.md).

A mod can replace its own mount. DSPCore releases sprites and textures created by the old mount. A conflicting owner, missing source, empty match or invalid PNG throws and leaves the previous mount usable. Finish replacements before atlas creation.

## AssetBundle resources

`mod.Resources.FromAssetBundle(bundle)` also accepts an existing bundle. Keep it loaded while in use. All three sources return a list of icon paths from `Mount`. For custom asset prefixes, material overrides or the bundle handle, use `MountAssetBundle`. Virtual paths omit the specified folder and extension. `Resources.Load` resolves sprites, textures, shaders, materials and prefabs by type. Passing `materialOverrides` with a loaded bundle creates a cached prefab copy with shared renderer materials. The returned `IconPaths.Count` counts only icons, so a prefab-only bundle may report zero.

The advanced call returns `(Bundle, IconPaths)`, including the loaded bundle even if it contains only models.

```csharp
var mount = mod.Resources.MountAssetBundle("models.bundle", "Assets/example/models/", "assets/models/");
var prefab = Resources.Load<GameObject>("Assets/example/models/machine");
```

Reuse `mount.Bundle` or call `mod.Resources.TryGetAssetBundle` with a file name, path, bundle name or virtual prefix to search this mod's mounts. Use `ModResources.TryGetAssetBundle` for global lookup. The earliest active mount wins a shared name. A path miss never selects a file of the same name from another directory.

A successful replacement removes the old aliases and prefab copies created for material overrides. When the final prefix is replaced, DSPCore unloads bundles it loaded from files while preserving the original assets already in use. Keep externally supplied bundles loaded while mounted and unload them yourself afterward.

## Translation sources

The write methods on `mod.Localization` support chaining. `Load` selects a format for the built-in JSON parser based on the source.

| Call | Data |
| --- | --- |
| `Load("Example.Locale")` | Manifest resources such as `Example.Locale.zh-CN.json` and `Example.Locale.en-US.json`. The trailing dot is optional. |
| `Load("Languages")` | `zh-CN.json`, `en-US.json` and similar files directly inside an existing directory under the resource root. A directory separator also selects directory loading. |
| `Load("labels.json")` | One two-level JSON table. DSPCore checks the local file first, then the exact manifest name. |
| `LoadTable(table)` | A dictionary of text keys, each mapped to translations by language code. |
| `Add("电磁奖券", en: "Electromagnetic Ticket", ja: "電磁チケット")` | One key in any subset of `en`, `zh`, `ja`, `fr`, `de`, `ko`, `es`, `ru`. Omitted and blank translations leave existing text intact. |
| `SetTexts(language, translations)` | A dictionary of text keys and values for one language. |

Per-language files are flat, for example `{"example.count":"{0} machines"}`. A single table groups languages by key, for example `{"example.count":{"zh-CN":"{0} 台机器","en-US":"{0} machines"}}`. An existing directory takes priority over an identical embedded prefix. Relative paths resolve from the resource root.

Language codes include `zh-CN`, `en-US`, `fr-FR`, `de-DE`, `es-ES`, `ja-JP`, `ko-KR` and `ru-RU`. The parser also accepts `ja-JA`, `ko-KO`, short codes, underscores, compact spellings and numeric LCIDs. Keys are global, so use a distinctive prefix. The latest nonblank translation for a key and language wins. `Add` rejects blank keys. `SetTexts` skips blank keys and unknown languages.

DSPCore skips sources already loaded successfully by the same mod and compares in-memory tables by content. Mod diagnostics include missing files, duplicate JSON keys, language alias conflicts, malformed braces and placeholder mismatches. Valid entries survive a partial failure. Fix the source and retry. See [embedded resources](Examples/EmbeddedTranslation.md) and [local JSON](Examples/JsonLocalization.md).

## Lookup and missing translations

```csharp
mod.Localization.Add("电磁奖券", en: "Electromagnetic Ticket", ja: "電磁チケット");
var ticket = "电磁奖券".Translate();
mod.Localization.Add("example.count", en: "{0} machines", zh: "{0} 台机器");
var label = "example.count".Translate(3);
var english = ModResources.Translate("example.count", language: "en-US");
var hasFrench = ModResources.TryTranslate("example.count", out var french, "fr-FR");
```

Lookups use only the current game language or the language you specify. On a miss `TryTranslate` returns `false` and `Translate` returns the original key unless you supply an explicit `fallback` string. Formatting extensions also check vanilla text in the current language and preserve the template on formatting errors.

Late translations affect lookups immediately. DSPCore refreshes the game's key index and all loaded language tables together on the next main thread update, preserving other vanilla translations when only one language changes.

Players can put files such as `DSPCore/Locales/locale-zh-CN.tsv` under the BepInEx config directory. Each line contains a key, a tab and the text. Use `\n` for line breaks. Restart to apply changes. Blank text is skipped. Player overrides take priority in both immediate lookups and the game tables.

## Embedded audio and background music

`a.AudioBank("audio/battlebgm", "intro", "loop")` reads the embedded audio bundle from A.dll. `mod.Resources.AudioBank` accepts a full manifest name in the plugin. Track names determine the index order. Call `Load()` after the game creates `Audios/BGM/universe-1`. It reuses loaded sources and logs and returns `false` when the template or bundle is missing. Missing tracks keep their index and return `false` on playback.

Start an override with `Play("loop", fade: 0.5f, loop: true)` and call `Update()` each frame to advance fades. `VolumeScale` accepts a finite nonnegative multiplier for game music volume. `PlayEffect` plays a one-shot effect through a supplied source. DSPCore installs BGM patches on the first override. The most recent bank takes over. Use `RestoreVanilla` to restore vanilla playback, `Reset` to stop during save loading and `Unload` to release sources, the bundle and its stream at shutdown. See the [audio example](Examples/EmbeddedAudio.md) and [registration example](Examples/ResourceRegistration.md).

DSPCore restores vanilla music when the track stops or the mod misses a full frame of `Update()` calls. If a fade-out was already requested, DSPCore finishes it first. A new bank taking over cancels the previous bank's pending restore.
