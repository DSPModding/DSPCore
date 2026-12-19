# Resources

For one file per language, pass a dictionary of keys and translated text to `LocalizationTable.RegisterLanguage(language, translations, ownerModGuid)`. Both `pack.Text(language, translations)` and `mod.Text(language, translations)` supply the owner GUID automatically. All three skip blank keys, blank translations and unknown language codes and return the number of registered entries.

For translations grouped by key, use `LocalizationTable.Register(key, translations, ownerModGuid)` for one key or `RegisterAll(table, ownerModGuid)` for the whole table. `RegisterAll` counts keys with at least one valid translation. The mod reads its own files as shown in the [JSON example](Examples/JsonLocalization.md).

The Resources block records shared resource declarations and applies localization entries to DSP `Localization` data. It is for resource metadata and multilingual text that other authoring capabilities or systems consume, not for feature-specific runtime behavior.

## What This Block Gives You

- You can centralize resource ownership, paths, and keywords and consume those resources through one resolve/read surface instead of scattering paths across capabilities.
- One mod can create `ModResources.Pack(...)` first, then register text, icons, and proto icon bindings without repeating `ownerModGuid` and root paths.
- When the target proto kind is already clear, use `pack.ItemIcon(...)`, `RecipeIcon(...)`, `TechIcon(...)`, or `SignalIcon(...)`. Mounted virtual paths are checked as supplied before trying the pack path. Vanilla `TutorialProto` has no icon field.
- Localization entries are applied to DSP key indices and language string arrays, so each mod does not need to reflect into `Localization` itself.
- After registration, localization entries can be queried immediately through `ModResources.Translate(...)` or `pack.Translate(...)` without waiting for DSP `Localization.LoadLanguage`.
- Players or translators can maintain `DSPCore/Locales/locale-<language>.tsv` under the BepInEx config directory to override translations from any mod. The override layer affects both live queries and vanilla language arrays.
- Multilingual text can be maintained separately from UI, Proto, and Tabs declarations, reducing hardcoded strings.
- Translation tables can ship as two-level JSON embedded in the plugin DLL; `LocalizationTable.LoadEmbedded(...)` and `mod.Localization.LoadEmbedded(...)` provide built-in parsing, language-alias resolution, missing-text fallback, placeholder validation, and statistics without an extra JSON library.

## Capability: Use A Resource-Pack Short Entry

```csharp
var pack = ModResources.Pack(
    ownerModGuid: "com.example.my-mod",
    rootPath: "assets",
    assembly: typeof(MyPlugin).Assembly);

pack.Root(id: "example-assets", keyword: "assets");
pack.Text("ExampleMachines", "zhCN", "示例机器");
pack.Text("ExampleMachines", "enUS", "Example Machines");
var title = pack.Translate("ExampleMachines", language: "zhCN");
pack.ItemIcon("example-machine-icon", "icons/example-machine.png", itemId: 9554);
```

`ModResourcePack` reuses the same owner, resource root, and default assembly. It fits a mod that registers multiple localization entries, icons, or proto icon bindings around the same resources. `ItemIcon` / `RecipeIcon` typed helpers resolve relative paths under `RootPath` and fix the target kind to the `ProtoKind` named by the method.

## Virtual Icon Paths

Mount icons through `ModResourcePack` or `ModContext` in your plugin's `Awake`. Each source has its own prefix and uses the same path format as Unity `Resources.Load`.

```csharp
var mod = DspCore.Bind(this, "assets");
mod.MountResourceAssembly("Example.Icons.dll", "Example.Icons.", "Assets/example/dll/");
mod.MountAssetBundle("example-icons", "Assets/example/bundle/", "assets/icons/");
mod.MountIconDirectory("icons", "Assets/example/png/");
```

| Source | Example virtual path |
| --- | --- |
| Resource DLL | `Example.Icons.machine.png` becomes `Assets/example/dll/machine`. You can also pass a loaded `Assembly`. |
| AssetBundle | `assets/icons/machine.png` becomes `Assets/example/bundle/machine`. Set `assetNamePrefix` to strip a shared folder from the asset names. The bundle must contain `Sprite` or `Texture2D` assets. |
| Local directory | `icons/sub/machine.png` becomes `Assets/example/png/sub/machine`, preserving subdirectories. |

Relative paths resolve from the pack root, registered resource roots, or the plugin assembly's directory. Ship a resource-only DLL next to the plugin or under its resource root and DSPCore loads it by path. Use `Icons.FromAssemblyFile(...)` for a single resource in a standalone DLL.

Virtual prefixes use forward slashes and end in `/`. Virtual paths match case-insensitively to mirror Unity `Resources.Load`; prefixes that differ only by case count as the same prefix, and if nested prefixes both supply the same path the more specific mount supplies the icon. A mod can replace its own mount, and replacing destroys the `Sprite` and `Texture2D` objects created by the old mount. Two owners claiming the same prefix get a conflict error. Missing sources, empty matches, and PNG decode failures raise an exception and leave earlier mounts usable.

Mount before proto preloading. Images are cached for the game process. `Resources.Load` returns the cached sprite or its texture according to the requested type. Missing paths continue through vanilla loading. [Icon registration and builders](../../Content/Icons/README-EN.md)

## Capability: Mount Prefabs, Materials, And Other Bundle Assets

`ModResources.MountAssetBundle` and `pack.MountAssetBundle` accept a file path or an already loaded bundle. Virtual paths omit the source folder and file extension. `Resources.Load` resolves sprites, textures, shaders, materials and prefabs by type. Prefix misses allocate nothing. The returned `VirtualIconMount` counts only icons, so a prefab-only mount can report zero.

```csharp
pack.MountAssetBundle("models.bundle", "Assets/example/models/", "assets/models/");
pack.MountAssetBundle(bundle, "Assets/example/variant/", "assets/models/", materialOverrides: materials);
var prefab = Resources.Load<GameObject>("Assets/example/models/machine");
var material = Resources.Load<Material>("Assets/example/models/glow");
```

Mount before preload and keep the bundle loaded. The same owner may replace a prefix. A different owner triggers a conflict. Passing `Material[]` with an in-memory bundle creates a cached prefab copy with those shared materials on all renderers, leaving the source intact. For a single model use [Models.FromAssetBundle](../../Content/Models/README-EN.md).

## Capability: Embedded Audio Banks And BGM Override

`AudioBank` loads an embedded AssetBundle from the plugin assembly into a set of `AudioSource` instances and owns playback, crossfades, game music volume scaling, and suppression/restoration of the vanilla `BGMController`. The mod keeps only gameplay selection decisions.

```csharp
var music = ModResources.AudioBank(
    ownerModGuid: "com.example.my-mod",
    embeddedResourceName: "ExampleMod.battlebgm",
    trackNames: new[] { "pre_1", "loop_1", "fin_1" });

music.Load();
music.VolumeScale = 0.4f;
music.Play("loop_1", fade: 0.5f, loop: true);
music.Update();
music.RestoreVanilla(fade: 0.5f);
```

| Member | Behavior |
| --- | --- |
| `Load()` | Reads the AssetBundle from the embedded resource, clones `Audios/BGM/universe-1` under `Audios/BGM` for every track name, and loads the matching AudioClip. Repeated calls reuse the loaded sources. |
| `Play(...)` | Starts a track by index or name with start time, loop flag, and fade-in; fades out the previous track and suppresses vanilla BGM. |
| `PlayEffect(name, source, volume)` | Plays a one-shot clip on the supplied source without taking over music. |
| `SetLoop(bool)` | Changes the loop flag of the current track, for example to let it finish after combat ends. |
| `Update()` | Call every frame; advances crossfades and target volume (`VFAudio.audioVolume * VFAudio.musicVolume * VolumeScale`) and completes a pending vanilla restore. |
| `RestoreVanilla(float fade = 0)` | Fades out the current track, clears override state, and calls `BGMController.Playback(0, 1, 1)` to restore vanilla BGM; does nothing when not overriding. |
| `Reset()` | Stops all tracks and clears state immediately without starting vanilla BGM, intended for save loads. |
| `Unload()` | Destroys the AudioSources created by this bank and unloads the AssetBundle. |
| `CurrentTime` / `CurrentLength` / `CurrentIndex` / `IsOverriding` / `IsLoaded` | Playback state for gameplay selection. |

The most recent bank to start playback replaces the previous one. Call `Unload()` at shutdown to release the sources, bundle and backing stream.

While overriding, DSPCore registers three Harmony patches through the patch platform on its own: muting the vanilla `BGMController` track every 5 frames, blocking `BGMController.Playback` during the override, and keeping the music pass filter open in starmap view. The first override registers these patches automatically. If registration throws, DSPCore reports the error and allows the next override or a repeated `Play` on the current override to retry. `VolumeScale` accepts only finite, nonnegative values. Track indices follow `trackNames` order, and clips match by exact name. `Load()` returns `false` and logs when template nodes are missing, the embedded resource is absent, or it is not a loadable AssetBundle; a missing clip keeps its index and is skipped by `Play`. `AudioBank` does not own selection timing, track groups, or loop rules. [Example](Examples/EmbeddedAudio.md)


## Capability: Register Resource Descriptors

If you only need one independent resource root, the lower-level short entry remains available:

```csharp
ModResources.Root(
    id: "example-icons",
    ownerModGuid: "com.example.my-mod",
    keyword: "icons",
    rootPath: "assets/icons");
```

Resource descriptors enter a shared resource index. Consumers can use `DspCore.Resources.ResolvePath(...)`, `TryResolvePath(...)`, `TryOpenRead(...)`, or `TryReadBytes(...)` to resolve and read files by root id, owner + keyword, or the owner's default resource root; Icons reuses this for local PNG and AssetBundle paths. A resource root id can only be replaced by its owning mod; registering the same id from another mod throws `InvalidOperationException` without changing the existing root. `TryGetResource(...)`, `TryResolvePath(...)`, and `TryResolveBundlePath(...)` return `false` for a null or blank id.

## Capability: Register Independent Localization Entries

```csharp
ModResources.Text(
    key: "ExampleMachines",
    language: "zhCN",
    value: "示例机器",
    ownerModGuid: "com.example.my-mod");
```

Language codes include `zh-CN`, `en-US`, `fr-FR`, `de-DE`, `es-ES`, `ja-JP`, `ko-KR` and `ru-RU`. Matching ignores case and surrounding whitespace. An underscore, no separator or just the language part also works, as in `ru_RU`, `ruRU` and `ru`. Japanese and Korean also accept `ja-JA`, `ko-KO` and their compact forms. Numeric LCID strings such as `1049` for Russian remain valid. Registering a null or blank key throws an argument exception without leaving partial state; entries with a null or blank translation are not registered.

## Capability: Query Registered Text Immediately

```csharp
ModResources.Text("ExampleMachines", "zhCN", "示例机器", "com.example.my-mod");

var zh = ModResources.Translate("ExampleMachines", language: "zhCN");
var current = ModResources.Translate("ExampleMachines", fallback: "Example Machines");
```

`Translate(...)` reads the DSPCore registry directly. When `language` is provided, it checks that language first. On a miss it uses an explicit `fallback` if supplied, otherwise the player's fallback order. Without `language` it uses the current game language LCID. When the current language lacks text or the language LCID is 0 during Awake, it tries the current language first and then walks the player's translation fallback order; the `mod` slot uses the default language declared through `RegisterModDefaultLanguage(...)`, or the language with the most registered translations for the owning mod with ties broken by the default fallback order. For a null or blank key, `Translate` returns `fallback` or an empty string. `TryTranslate` with an explicit language checks only that language, so authors can detect missing translations. Registration, override, default-language and fallback-order changes bump the localization revision so visible text in pagers, the profiler, research results, virtual statistics and window titles refreshes without waiting for a language switch. This query does not depend on whether DSP `Localization.currentStrings` has already been refreshed.

## Capability: Embedded JSON Translation Tables

When a translation table ships with the plugin DLL, load and register the two-level JSON in one call with `mod.Localization.LoadEmbedded(...)`, `LocalizationTable.LoadEmbedded(...)`, `LoadFile(...)`, or `LoadTable(...)`: outer keys are entry keys and inner keys are language codes mapped to text. The parser is built into DSPCore and needs no extra JSON library.

```json
{
  "ExampleMachines": { "enUS": "Example Machines", "zhCN": "示例机器" },
  "ExampleCount": { "enUS": "{0} machines", "zhCN": "{0} 台机器" }
}
```

```csharp
var report = mod.Localization.LoadEmbedded(
    "ExampleMod.Locale.translations.json",
    fallback: "enUS",
    requiredLanguages: new[] { "enUS", "zhCN", "frFR" });
```

- Language codes follow the same rules as registration: `zh-CN`, `zh_CN`, `zhCN`, `zh`, and numeric LCIDs all resolve; when several codes in one entry resolve to the same LCID, the later text wins and a `DuplicateLanguage` warning is recorded.
- Languages listed in `requiredLanguages` that are missing or blank are filled from the `fallback` text and recorded as `MissingTranslation` warnings; when no fallback text exists, a `MissingFallback` error is recorded, that language is skipped, and the remaining languages still register.
- An entry without usable text, an empty key, or unparsable JSON records errors; duplicate JSON keys and duplicate language keys fail during parsing with the offset in the message.
- Each entry is checked for format braces before registration: `{{` and `}}` are escaped text, while `{0}`, `{0,5}`, and `{0:N2}` are placeholders; malformed braces record a `MalformedFormat` warning, and a placeholder set that differs from the reference language (the fallback text, or the first text when no fallback exists) records a `PlaceholderMismatch` warning.
- `TranslationTableReport` exposes `EntryCount`, `RegisteredEntryCount`, `RegisteredTextCount`, `FallbackTextCount`, `SkippedEntryCount`, `WarningCount`, `ErrorCount`, `Succeeded`, and `Issues`; each `TranslationTableIssue` carries severity, kind, key, language, and message.
- After a successful load, repeated calls for the same source (the same embedded resource in the same assembly, the same file path, or identical content / the same `source` label for `LoadTable`) register only once; the second call returns `AlreadyLoaded = true` without registering again, and deduplication is scoped per owning mod GUID. A failed load preserves valid entries and allows a retry after correction.
- File and dictionary loads share the same validation and fallback rules as embedded resources; relative paths passed to `mod.Localization.LoadFile` resolve against the mod asset root. See the [embedded translation example](Examples/EmbeddedTranslation.md).

## Capability: Player Locale File Overrides

Players, translators, or modpack authors can create these files under the BepInEx config directory:

```text
DSPCore/Locales/locale-zh-CN.tsv
DSPCore/Locales/locale-ru-RU.tsv
```

Each non-comment line is one translation in `key<TAB>value` format:

```text
# Comment lines are ignored.
ExampleMachines	Example Machines
ExampleDescription	Line one\nline two
```

File names accept the same language codes as the registration methods. DSPCore reads these files on startup, so file edits require a game restart. Player overrides have higher priority than mod-author entries for the same key and language, which lets them override translations from any mod. Empty translation lines, including whitespace-only or newline-only values, are skipped with a warning and never overwrite existing translations.

## What DSPCore Does After The Call

- Resource descriptors enter the registry and can be consumed through shared path resolution and file-reading entries.
- `ModResourcePack` reuses the same resource path rules to resolve relative paths under its `RootPath`; embedded resource names are still passed to Icons as manifest resource names.
- When Icons reads local PNG files or AssetBundles, it first tries the original path, then resolves it through registered resource roots for the icon owner.
- At startup, DSPCore reads `DSPCore/Locales/locale-*.tsv` and registers player overrides into DSPCore's own localization index.
- Localization keys are added to DSP `Localization.namesIndexer`.
- When a language is applied, DSPCore selects entries matching the current language LCID and writes values into `Localization.strings`; if a player file and an author entry both define the same key, the player file wins. Overriding only one language of a vanilla key leaves that key's vanilla translations in other languages unchanged.
- When adding keys or updating existing translations for loaded languages, DSPCore refreshes every loaded language's `strings` / `floats` arrays and the current language array references. Missing translations show the key, and existing translations and player overrides are preserved.
- `Translate(...)` / `TryTranslate(...)` read DSPCore's own live localization index, so newly registered entries are visible immediately and player file overrides are returned first.
- If the language arrays are too short, DSPCore expands the corresponding strings / floats arrays.

## What This Block Does Not Own

- It does not load icon sprites; icon loading belongs to Icons.
- It does not create protos or UI; it only provides resource and text data.
- `ItemIcon` typed helpers only register icon descriptors and target bindings; they do not create target protos.
- It does not automatically resolve same-key conflicts between mods. Inside the author-entry layer, the last value written for the same key and language still wins, but player locale files always have priority.
- It does not validate resource paths at registration time; consuming capabilities or systems must handle load failures, and `TryOpenRead(...)` / `TryReadBytes(...)` report success through their return value.
- It does not actively load resource DLLs; `Pack(..., assembly: ...)` only records the default assembly, and resource DLLs must already be loaded into the current AppDomain.
- It does not hot-reload player locale files. Restart the game after editing translation files.
- `AssetBundle` instances mounted via `MountAssetBundle(...)` are exposed directly on the returned `VirtualIconMount.Bundle` and can be retrieved later with `ModResources.TryGetAssetBundle(nameOrPath, out bundle)` or `mod.TryGetAssetBundle(...)` by file name, full path, bundle name, or virtual prefix, avoiding duplicate `AssetBundle.LoadFromFile` calls or scanning `AssetBundle.GetAllLoadedAssetBundles()`. Bare file-name and bundle-name aliases stay with the first owner instead of being silently overwritten by another mod, and names containing invalid path characters return `false`.
- It does not decide gameplay selection timing, track groups, or bar alignment; `AudioBank` only provides embedded audio loading, AudioSource lifetime, crossfades, and vanilla BGM restoration.

## Examples

- `Examples/ResourceRegistration.md`
- `Examples/ResourceRegistrationExample.cs`
- `Examples/EmbeddedAudio.md`
- `Examples/EmbeddedAudioExample.cs`
- `Examples/EmbeddedTranslation.md`
- `Examples/EmbeddedTranslationExample.cs`
