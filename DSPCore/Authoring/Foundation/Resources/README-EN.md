# Resources and localization

Bind the mod once in `Awake` to share a resource directory and assembly across icons, translations and audio. DSPCore resolves paths, caches assets and updates the game's text when the player changes languages.

```csharp
var mod = DspCore.Bind(this).UseResourceAssembly("Example.Resource.dll");
mod.Resources.MountResourceAssembly("Example.Icons", "Assets/example/icons/");
mod.Localization.SetDefaultLanguage("zh-CN").Load("Example.Locale");
```

## Files and assemblies

The disk resource root defaults to the plugin directory. When a mod keeps many loose files under one subfolder, optionally call `mod.Resources.SetRootDirectory("assets")` (repeated calls always resolve from the plugin directory). Use `mod.Resources.ResolvePath("tables/items.json")` to build a path. Check the result of `TryResolveExistingFile`, `TryReadBytes` or `TryOpenRead` when reading files. Close any stream you open.

Embedded resources default to the plugin assembly. `UseResourceAssembly` accepts a file name, path or loaded `Assembly`. Place the companion DLL under the resource root or next to the plugin. A failed load throws and preserves the previous selection. Each context keeps its own selection. `mod.Assembly` still identifies the plugin. Switching affects subsequent loads and leaves existing banks, mounts and registered text intact. Use `mod.UseResourceAssembly(mod.Assembly)` to switch back.

## Virtual icon paths

Mount icons before proto preload. Each source below uses a separate virtual prefix.

```csharp
mod.Resources.MountResourceAssembly("Example.Icons", "Assets/example/icons/");
mod.Resources.MountAssetBundle("example.bundle", "Assets/example/bundle/", "assets/icons/");
mod.Resources.MountIconDirectory("icons", "Assets/example/png/");
```

| Source | Virtual path |
| --- | --- |
| Manifest name `Example.Icons.machine.png` | `Assets/example/icons/machine`. Both `Example.Icons` and `Example.Icons.` work. |
| Bundle asset `assets/icons/machine.png` | `Assets/example/bundle/machine`. `assetNamePrefix` specifies the folder to strip. |
| Local file `icons/sub/machine.png` | `Assets/example/png/sub/machine`. Subdirectories are preserved. |

Use forward slashes and end the virtual prefix with `/`. Set a proto's `IconPath` to the full virtual path or call `Resources.Load<Sprite>(path)` to get the same cached sprite. Paths match case-insensitively. The more specific prefix wins when two mounts supply the same path. Prefix misses allocate nothing and pass through to vanilla. DSPCore converts decoded PNGs to mipmapped `ARGB32`. See [changing existing icons](../../Content/Icons/README-EN.md).

A mod can replace its own mount. DSPCore releases sprites and textures created by the old mount. A conflicting owner, missing source, empty match or invalid PNG throws and leaves the previous mount usable. Finish replacements before atlas creation.

## AssetBundle resources

`MountAssetBundle` accepts a file path or loaded bundle. Virtual paths omit the specified folder and extension. `Resources.Load` resolves sprites, textures, shaders, materials and prefabs by type. Passing `materialOverrides` with a loaded bundle creates a cached prefab copy with shared renderer materials. The returned `IconPaths.Count` counts only icons, so a prefab-only bundle may report zero.

Directory and assembly mounts return the virtual paths. A bundle mount returns `(Bundle, IconPaths)`, including the loaded bundle even if it contains only models.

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
| `SetText(key, language, value)` | One translation in one language. |
| `SetTexts(language, translations)` | A dictionary of text keys and values for one language. |

Per-language files are flat, for example `{"example.count":"{0} machines"}`. A single table groups languages by key, for example `{"example.count":{"zh-CN":"{0} 台机器","en-US":"{0} machines"}}`. An existing directory takes priority over an identical embedded prefix. Relative paths resolve from the resource root.

Language codes include `zh-CN`, `en-US`, `fr-FR`, `de-DE`, `es-ES`, `ja-JP`, `ko-KR` and `ru-RU`. The parser also accepts `ja-JA`, `ko-KO`, short codes, underscores, compact spellings and numeric LCIDs. Keys are global, so use a distinctive prefix. The latest nonblank translation for a key and language wins. `SetText` rejects blank keys. `SetTexts` skips blank keys and unknown languages.

DSPCore skips sources already loaded successfully by the same mod and compares in-memory tables by content. Mod diagnostics include missing files, duplicate JSON keys, language alias conflicts, malformed braces and placeholder mismatches. Valid entries survive a partial failure. Fix the source and retry. See [embedded resources](Examples/EmbeddedTranslation.md) and [local JSON](Examples/JsonLocalization.md).

## Lookup and fallback

```csharp
mod.Localization.SetText("example.count", "en-US", "{0} machines");
var label = "example.count".Translate(3);
var english = ModResources.Translate("example.count", language: "en-US");
var hasFrench = ModResources.TryTranslate("example.count", out var french, "fr-FR");
```

Lookups work immediately. The string `Translate` overloads with arguments check DSPCore, then vanilla, and return the template on formatting errors. With a language specified, `TryTranslate` checks only that language. On a miss, `Translate` prefers an explicit `fallback`, otherwise follows the player's fallback order and eventually returns the key. A blank key returns the provided fallback or an empty string.

Without a language, lookup starts with the game language and follows the player's fallback order. `SetDefaultLanguage` sets the mod's native language for that order. By default DSPCore infers it from the language with the most registered translations for the mod. Late translations and default language changes affect lookups immediately. DSPCore refreshes the game's key index and all loaded language tables together on the next main thread update, preserving other vanilla translations when only one language changes.

Players can put files such as `DSPCore/Locales/locale-zh-CN.tsv` under the BepInEx config directory. Each line contains a key, a tab and the text. Use `\n` for line breaks. Restart to apply changes. Blank text is skipped. Player overrides take priority in both immediate lookups and the game tables.

## Embedded audio and background music

`mod.Resources.AudioBank("ExampleMod.battlebgm", "intro", "loop")` captures the selected assembly at creation. The first argument is the full manifest name of an embedded AssetBundle. Track names determine the index order. Call `Load()` after the game creates `Audios/BGM/universe-1`. It reuses loaded sources and logs and returns `false` when the template or bundle is missing. Missing tracks keep their index and return `false` on playback.

Start an override with `Play("loop", fade: 0.5f, loop: true)` and call `Update()` each frame to advance fades. `VolumeScale` accepts a finite nonnegative multiplier for game music volume. `PlayEffect` plays a one-shot effect through a supplied source. DSPCore installs BGM patches on the first override. The most recent bank takes over. Use `RestoreVanilla` to restore vanilla playback, `Reset` to stop during save loading and `Unload` to release sources, the bundle and its stream at shutdown. See the [audio example](Examples/EmbeddedAudio.md) and [registration example](Examples/ResourceRegistration.md).

DSPCore restores vanilla music when the track stops or the mod misses a full frame of `Update()` calls. If a fade-out was already requested, DSPCore finishes it first. A new bank taking over cancels the previous bank's pending restore.
