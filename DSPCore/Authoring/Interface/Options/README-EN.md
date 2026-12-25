# Options

`page.ShowInSettings()` and `section.ShowInSettings()` change the same context and return it for chaining. You can ignore the return value. The page default applies to subsequent bindings through both existing and new sections. A section default applies only through that section instance. Earlier bindings keep their visibility. Use `entry.ShowInSettings()` or `entry.HideFromSettings()` to change one bound option.

The Options module lets mods declare strongly-typed options on `ModContext`; DSPCore binds them to BepInEx `ConfigFile` and renders a DSPCore tab inside the vanilla option window. Author entry points live on `mod.OptionsPage(...)`, `mod.OptionsSection(...)`, and the `Bind*` methods on sections; every binding returns a fluent `OptionEntry<T>`. The public static `Options` class keeps only `OpenWindow()` plus global snapshot import/export tools.

## Live integers and enums

Get a settings section from the bound mod context. Call `BindExisting` for an existing integer or enum entry to retain its type, current value, section, key and file description; for new keys, `BindInt`, `BindEnum`, and the other `Bind*` methods return live handles.

```csharp
var section = mod.OptionsSection("Display").ShowInSettings();
var rows = section.BindInt("Rows", 3, "Number of rows in the panel.")
    .Tooltip("Display.Rows.Help")
    .Order(10)
    .CanReset();
var mode = section.BindEnum("Mode", DisplayMode.Normal, "Layout mode.").DisplayName("Layout");
```

`description` supplies the `.cfg` comment, while `.Tooltip(...)` supplies UI help separately. Clearing the tooltip hides UI help and preserves the file comment. See [the example](Examples/OptionRegistrationExample.cs).

## Adding an immediate action

```csharp
var section = mod.OptionsSection("Display");
var rows = section.BindInt("Rows", 3, "Number of rows.").ShowInSettings();
section.AddButton("copy-rows", "Example.CopyRows",
    () => UnityEngine.GUIUtility.systemCopyBuffer = rows.Value.ToString());
```

`section.AddButton(key, labelKey, onClick)` displays a button in Mod Settings even when it is the section’s only item. It needs no `ShowInSettings()` call. Use a vanilla translation key, a mod translation key or plain text for `labelKey`. The button inherits its page and owner. Reusing the button key within the same mod and section replaces its label and callback. A config value may independently use the same key.

Each click runs `onClick` immediately. This example copies the applied row count and leaves pending edits alone. Closing the window or destroying the UI discards pending edits and keeps completed actions in effect. Buttons have no value or reset control and stay out of `.cfg` files, imports and exports. DSPCore reports callback exceptions under the owning mod.

## What This Module Provides

- Mods can declare options without holding the DSPCore plugin instance; `mod.OptionsPage(...)` and `mod.OptionsSection(...)` automatically carry the current mod owner, so authors never pass their own GUID again.
- Options are isolated by owning mod GUID: different mods can reuse the same config section, key, and page ID without overwriting values, page descriptors, change listeners, or metadata.
- `mod.OptionsSection(...)` binds the section to the plugin's own `.cfg` file when a BepInEx `ConfigFile` is available.
- `OptionSection` exposes `Bind*` methods; all return `OptionEntry<T>` for fluent display-name, tooltip, condition, order, reset, and settings-page visibility configuration, and convert implicitly for direct conditions and expressions.
- Options start hidden, including those registered with `BindExisting`. Use `page.ShowInSettings()` or `section.ShowInSettings()` for a group, or `entry.ShowInSettings()` for a single option. Hidden entries still support persistence, snapshots, `OnChanged` and custom controls.
- Backing BepInEx entries use native typed `ConfigEntryBase` (`bool`/`int`/`float`/`double`/`string`), and `BindExisting(ConfigEntry<T>, ...)` hosts existing strongly-typed public config entries directly.
- When settings need to be copied, stored, or passed across systems, export a structured snapshot or text snapshot and import it back into currently registered and bound options.

## Capability: Pages, Sections, And Reactive Handles

`OptionSection` provides these binding methods: `BindString`, `BindBool`, `BindInt`, `BindFloat`, `BindDouble`, `BindEnum<TEnum>`, `BindChoice`, `BindPercent`, `BindIntRange`, `BindFloatRange`, `BindDoubleRange`, and `BindExisting`. Each registers the descriptor first and returns a live value handle.

```csharp
var settings = mod.OptionsSection("Example").ShowInSettings();

var enabled = settings.BindBool("Enabled", true, "Enable example feature.");
var maxRows = settings.BindIntRange("MaxRows", 3, (1, 6), "Maximum rows.");
var opacity = settings.BindFloatRange("Opacity", 0.8f, (0.2f, 1.0f), step: 0.05f);

bool enabledValue = enabled;       // read the live value through implicit operator T
int maxima = maxRows + 1;          // handles can be used directly in expressions
var subscription = maxRows.OnChanged(value => UnityEngine.Debug.Log(value));
```

Bind through `page.Section(name)`. Range methods take `(key, defaultValue, (minimum, maximum), description, step)` with the last two arguments optional. `OnChanged` returns a separate `IDisposable`. Call `subscription.Dispose()` on unload.

## Capability: Fluent `OptionEntry<T>`

`OptionEntry<T>` exposes fluent configuration methods that return the same handle for chaining:

| Method | Purpose |
| --- | --- |
| `.DisplayName(name)` | Display name or localization key |
| `.Tooltip(text)` | Hover tooltip text or localization key |
| `.Format(fmt)` | Numeric display format such as `"P0"` |
| `.Choices(params OptionChoice[])` | Discrete choices with optional display names |
| `.EnabledWhen(fn)` | Disables the control when it returns `false` |
| `.VisibleWhen(fn)` | Hides the option when it returns `false` |
| `.ReadOnlyWhen(fn)` | Keeps the option visible but blocks editing when it returns `true` |
| `.Order(int)` | In-page sort order, lower values earlier |
| `.CanReset(bool = true)` | Whether to show a Reset button |
| `.ShowInSettings()` | Explicitly shows the option in the vanilla Mod Settings tab |
| `.HideFromSettings()` | Hides it from the Mod Settings tab while keeping persistence and custom binding |

```csharp
var mode = section.BindChoice("Mode", "auto", new[]
{
    new OptionChoice("auto", "Automatic"),
    new OptionChoice("manual", "Manual")
}, "Operating mode")
    .DisplayName("Operating mode")
    .Tooltip("Pick automatic or manual operation.")
    .EnabledWhen(() => !Multiplayer.IsMultiplayerActive)
    .VisibleWhen(() => true)
    .ReadOnlyWhen(() => false)
    .Order(5)
    .CanReset()
    .ShowInSettings();

var rate = section.BindPercent("Rate", 0.25f, "Processing ratio", step: 0.05f)
    .DisplayName("Processing ratio")
    .Format("P0");
```

`BindChoice` registers a discrete choice whose options may carry display names, showing names while writing back raw values; `BindPercent` registers a 0..1 ratio displayed as a percent with the `P0` format and snapped to a `0.05` (5%) step by default. `EnabledWhen` returning `false` disables the control in both surfaces, `VisibleWhen` returning `false` hides the row, and `ReadOnlyWhen` returning `true` keeps the row visible but blocks editing. A throwing predicate falls back to enabled, visible, and editable with a logged warning.

## Capability: Mod-Scoped Options

```csharp
var alpha = alphaMod.OptionsSection("config", "Alpha Settings", pageId: "settings");
var beta = betaMod.OptionsSection("config", "Beta Settings", pageId: "settings");

var alphaMessage = alpha.BindBool("ShowMessageBox", true, "Alpha message toggle.");
var betaMessage = beta.BindBool("ShowMessageBox", false, "Beta message toggle.");
```

Pages, sections, and handles write the owning mod GUID onto option descriptors automatically. Different mods can reuse the same `Section`, `Key`, and `PageId` with no interference; queries should always go through the matching `mod` context or handle, and authors neither need nor can pass their own GUID again.

`mod.OptionsSection(...)` binds the plugin config file while preserving the section name. Options without a dedicated file use the DSPCore default config file.

## Capability: Import And Export Options

```csharp
string text = Options.ExportText();
var report = Options.ImportText(text);
```

`Options.ExportText()` includes the owning mod. `Options.ImportText(text)` also accepts legacy three-column data, updates only registered and bound entries, and returns `(AppliedCount, SkippedCount, SkippedKeys)`. Unknown keys, malformed rows and unwritable entries leave existing values intact.

## Capability: Hosting Existing Strongly-Typed ConfigEntry & Double Options

When a mod already exposes public typed `ConfigEntry<T>` fields (for example `ConfigEntry<double>` read by other mods), host them directly without converting to strings or maintaining copies:

```csharp
var section = mod.OptionsSection("config", "MyMod");
var speed = section.BindExisting(MySpeedEntry).DisplayName("Speed").CanReset().ShowInSettings();
var level = section.BindExisting(MyLevelEntry, 1, 5).DisplayName("Level").ShowInSettings();
var ratio = section.BindDouble("Ratio", 0.25d, "Double precision ratio").DisplayName("Ratio");
```

`BindExisting` keeps the supplied `ConfigEntry<T>` and its original file, section, key and type, even if the section uses a different default file. Binding the same entry again or chaining presentation methods creates no extra file entry and writes no value. An edit through either side updates all handles. Each active subscription receives the change once.

## Capability: Open The Vanilla Option Page

```csharp
Options.OpenWindow();
```

The "Mod Settings" tab inside the vanilla option window uses a two-pane left-mod / right-options layout: `BindBool` uses a checkbox, `BindEnum` and `BindChoice` use a dropdown, `BindIntRange` / `BindFloatRange` / `BindDoubleRange` use sliders, and `BindString` / `BindInt` / `BindFloat` / `BindDouble` use input fields. The page must be opened after `UIRoot` is initialized; author code can call `Options.OpenWindow()` from a custom button, key bind, or UI callback. GlobalData has no player-facing window and there is no GlobalData settings-window entry.

## Option Metadata And Condition Behavior

`UiOptionPanelWindow` and the vanilla settings tab read the same descriptor. A custom dropdown can bind the handle returned by `BindChoice` and releases its subscription when the control is destroyed.

Both settings surfaces keep the scroll view and unaffected controls when a slider moves, an option resets or a value changes. Changing a condition only adds, removes or replaces the affected rows. In Mod Settings, `VisibleWhen`, `EnabledWhen` and `ReadOnlyWhen` can read pending edits through `entry.Value`. Preview is scoped by owner, section and key. It leaves configuration files and `OnChanged` subscribers untouched. Apply skips hidden, disabled and read-only rows. Closing discards remaining edits. The standalone panel writes immediately and reads committed values.

Fluent `OptionEntry<T>` metadata updates the same descriptor read by the vanilla Mod Settings tab and author custom `UiWindow` controls. `Format` drives slider labels, and `Choices` drives dropdowns and discrete sliders. Conditions are evaluated on open, tab switch, and rebuild. Changing an option value or `OptionEntry` metadata at runtime refreshes visibility, availability, and tooltips in the vanilla Mod Settings tab, `UiOptionPanelWindow`, and bound controls; controls that depend on external non-option state still need an author-triggered rebuild.

A translated option description key is resolved in the current language when bound to `.cfg`, falling back to the raw key when no translation exists. Settings pages measure wrapped tooltip lines so long hints do not overlap the following row. `Float` / `Double` writes reject `NaN`, `Infinity`, and `-Infinity`; invalid input fields revert to the current value, and slider step correction does not commit twice on synchronous reentry. `OptionEntry<T>.OnChanged(...)` isolates each subscriber exception so one failing handler does not block other subscribers or cache updates.

`entry.Choices(...)` takes an `OptionChoice[]` of raw values and optional display names. `BindEnum` generates choices from enum names. Use `BindChoice` or `.Choices(...)` to replace display names. `entry.ShowInSettings()` controls visibility in Mod Settings. Invalid `Format` strings use the default numeric format.

Nonfinite defaults, limits or steps and reversed bounds raise `ArgumentOutOfRangeException` before registration. `BindDoubleRange` and the double overload of `BindExisting` retain both limits and the step as `double`. Unity supplies a normalized thumb position. DSPCore snaps in the actual range and writes a round-trip number. Track pixels and thumb precision still limit what a drag can select. Use `BindDouble` for precise text entry. Disposing the handle from `OnChanged` removes only that subscription. An existing option handle continues to read new values.

## Boundaries

- Backing BepInEx entries bind with native CLR types (`bool`, `int`, `float`, `double`, `string`) and reuse existing entries on the same file; enums and text still serialize as strings.
- Every `OptionSection` `Bind*` method returns `OptionEntry<T>`; one-shot bare-value `String`/`Bool`/`Int` methods and duplicate static ownerless registration entries are gone.
- `.Order(...)` controls the order of rows within the page. Reset writes the declared default.
- The static `Options` class keeps only `OpenWindow()` and global snapshot tools (`ExportText` / `ImportText`); option registration, lookup, and scope views live on `mod` contexts or internal runtime facilities.
- The text export format is for DSPCore's own `ImportText(...)` round trip, not a hand-editing format; importing only overwrites registered and bound options.
- Config keys should stay stable so player configuration remains valid. Identical section, key, and page ID values across mods remain isolated; registrations with blank or null page title, page ID, or config key are rejected.
- `OptionRuntime` and `OptionRegistry` are internal runtime facilities, not author-facing APIs; tests inspect snapshots and isolation through internal assembly access.

## Examples

- `Examples/OptionRegistration.md`
- `Examples/OptionRegistrationExample.cs`

`OptionEntry<T>.Value` reads the cached typed value and refreshes on config changes, imports, and file rebinding. Reuse bound handles for per-frame reads.
