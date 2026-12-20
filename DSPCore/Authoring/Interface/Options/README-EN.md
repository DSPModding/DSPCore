# Options

The Options module lets mods declare simple options that DSPCore binds to the BepInEx `ConfigFile`, and provides a DSPCore tab inside the vanilla option window. The public surface includes the `mod.OptionsPage(...).Section(...)` page context entry, mod-scoped registries through `mod.OptionsScope()`, `String`, `Bool`, `Int`, `Float`, `Enum`, `IntRange`, and `FloatRange` short entries, lower-level string registration, option page descriptors, settings version descriptors, option import/export, and `Options.OpenWindow()`.

## Live integers and enums

Use the bound mod context to share a page and config file. Call `BindExisting` for an existing BepInEx integer or enum entry to retain its type, current value, section, key and file description. For new keys, `BindInt` and `BindEnum` return live handles. New enum entries store names as strings for compatibility.

```csharp
var section = mod.OptionsSection("Display").ForSettingsPage();
var rows = section.BindInt("Rows", 3, "Number of rows in the panel.",
    new OptionUi { Tooltip = "Display.Rows.Help" });
var mode = section.BindEnum("Mode", DisplayMode.Normal, "Layout mode.");
```

`description` supplies the `.cfg` comment at binding. `OptionUi.Tooltip` or `rows.Tooltip` supplies UI help. Clearing the tooltip hides the help and preserves the file comment. See [the example](Examples/OptionRegistrationExample.cs).

## What This Module Provides

- Mods can declare options from authoring code without holding the DSPCore plugin instance.
- Options are isolated by owning mod GUID: different mods can reuse the same config section, config key, and page ID without overwriting values, page descriptors, versions, or change listeners.
- Registering through `mod.OptionsPage(...)`, `OptionSection`, or `ModContext` automatically carries the page owner mod GUID. Direct registry code can use `mod.OptionsScope()` for a stable mod-scoped view.
- `mod.OptionsSection(...)` uses the bound plugin’s BepInEx `ConfigFile` when available.
- Simple options can use short entries such as `Options.Bool(...)`, `Options.IntRange(...)`, and `Options.Enum(...)` to register and read in one call. When several rows belong to one settings page, use `mod.OptionsPage(...).Section(...)` first to fix the page and section, then call the same short entries on `OptionSection`.
- When display names, order, or reset buttons are needed, pass `OptionUi` to the same method name. Page contexts carry `PageId` automatically.
- DSPCore binds options registered before startup, and also binds options registered after startup.
- If the DSPCore runtime has not bound the config file yet, short entries return the descriptor default instead of an empty string.
- The "Mod Settings" tab appended to the vanilla option window uses a Tutorial-style two-pane layout: a scrollable mod selector on the left and the selected mod's scrollable options on the right. The vanilla tab slider animates the transition, and Mod Settings fades in with the timing of the vanilla pages.
- **Opt-in settings visibility by default**: `OptionUi.ShowInSettingsPage` defaults to `false`. An option only appears in the vanilla Mod Settings tab when explicitly opted in via `new OptionUi(...) { ShowInSettingsPage = true }`, `entry.ShowInSettings(...)`, or `section.ForSettingsPage()`. Opted-out options still enjoy typed `.cfg` persistence, import/export, `Changed` notifications, and direct binding to custom windows or `UiOptionPanelWindow`.
- Backing BepInEx entries use native typed `ConfigEntryBase` (`bool`/`int`/`float`/`double`/`string`) and support `BindExisting(ConfigEntry<T>, ...)` to host existing strongly-typed public config entries without string-type conflicts.
- Rebindable keys are injected into the vanilla key-binding page instead of being rendered as option rows.
- Multiplayer or save compatibility checks can read `OptionVersionDescriptor` values.
- When settings need to be copied, stored, or passed across systems, export a structured snapshot or text snapshot and import it back into currently registered options.

## Capability: Short Register-And-Read Entries

```csharp
bool enabled = Options.Bool("Example", "Enabled", true, "Enable example feature.");
int rowCount = Options.Int("Example", "Rows", 2, "Build bar row count.");
float scale = Options.Float("Example", "Scale", 1.0f, "UI scale.");
string mode = Options.String("Example", "Mode", "Normal", "Example mode.");
ExampleMode displayMode = Options.Enum("Example", "DisplayMode", ExampleMode.Normal, "Example display mode.");
int maxRows = Options.IntRange("Example", "MaxRows", 3, "Maximum rows.", minimum: 1, maximum: 6);
float opacity = Options.FloatRange("Example", "Opacity", 0.8f, "Panel opacity.", minimum: 0.2f, maximum: 1.0f, step: 0.05f);
```

These methods register the option first, then return the current value. Use them for ordinary toggles, numbers, text settings, enum dropdowns, and range sliders.

When several rows belong to the same settings page, prefer a page context so each row does not repeat `pageId` and `section`:

```csharp
OptionSection settings = mod
    .OptionsPage("Example Settings", pageId: "settings")
    .Section("Example");

bool enabled = settings.Bool("Enabled", true, "Enable example feature.");
int maxRows = settings.IntRange("MaxRows", 3, "Maximum rows.", minimum: 1, maximum: 6);
```

If one page occasionally needs rows from different config sections, call the same methods directly on `OptionPage` and pass `section` explicitly.

When the row needs presentation metadata, keep the same short entry and pass `OptionUi`:

```csharp
bool enabled = settings.Bool(
    "Enabled",
    true,
    "Enable example feature.",
    new OptionUi(DisplayName: "Enable Example")
    {
        Order = 10,
        CanReset = true
    });
```

`OptionUi.PageId` controls grouping in the DSPCore tab inside the vanilla option window. When `OptionPage` or `OptionSection` is used, the context overrides the page id. `OptionUi.DisplayName` controls the row title shown to players. `OptionUi.Order` controls order within the page. `OptionUi.CanReset` controls whether a Reset button is shown. Use the shortest overload when those are not needed.

## Capability: Mod-Scoped Options

```csharp
// Each plugin supplies its own bound ModContext.
OptionSection alpha = alphaMod
    .OptionsPage("Alpha Settings", pageId: "settings")
    .Section("config");
OptionSection beta = betaMod
    .OptionsPage("Beta Settings", pageId: "settings")
    .Section("config");

var alphaMessage = alpha.BindBool("ShowMessageBox", true, "Alpha message toggle.");
var betaMessage = beta.BindBool("ShowMessageBox", false, "Beta message toggle.");

OptionRegistry alphaScope = alphaMod.OptionsScope();
bool alphaValue = alphaScope.GetBool("config", "ShowMessageBox", true);
```

`mod.OptionsPage(...)`, `OptionPage`, and `OptionSection` write the page owner `OwnerModGuid` onto registered option descriptors. `OptionRegistry` indexes options by `(OwnerModGuid, Section, Key)`, pages by `(OwnerModGuid, PageId)`, and versions by `OwnerModGuid`. `mod.OptionsScope()` returns a filtered snapshot and lookup view; export and import through that view only affect that mod's registered options.

`mod.OptionsSection(...)` preserves the section name in the plugin’s own config file. Sections in a shared DSPCore file use `guid.section`. The legacy section-only lookup prefers an unowned entry, then the first registered owner. Use a scope for colliding keys.

## Capability: Import And Export Options

```csharp
string text = Options.ExportText();
OptionImportReport report = Options.ImportText(text);
```

`ExportValues()` returns `OptionValueSnapshot` entries carrying `OwnerModGuid` for direct system consumption. On a mod scope it exports only that mod's options; on the global registry it exports every option and preserves each owner. `ExportText()` creates copyable and storable text and appends a Base64-encoded owner mod GUID column for owned entries; old three-column text still imports. `ImportText(...)` / `ImportValues(...)` only write to options that are currently registered and bound to the BepInEx config, and scope imports locate entries by the snapshot owner. Unknown keys, invalid-format lines, and values that cannot be written are reported through `OptionImportReport.SkippedKeys`.

## Capability: Hosting Existing Strongly-Typed ConfigEntry & Double Options

When a mod already exposes public typed `ConfigEntry<T>` fields (for example `ConfigEntry<double>` read by other mods), host them directly without rebinding as strings:

```csharp
var section = mod.OptionsSection("config", "MyMod");
var speed = section.BindExisting(MySpeedEntry, new OptionUi(DisplayName: "Speed") { CanReset = true });
var level = section.BindExisting(MyLevelEntry, minimum: 1, maximum: 5, new OptionUi(DisplayName: "Level"));
var ratio = section.BindDouble("Ratio", 0.25d, "Double precision ratio", new OptionUi(DisplayName: "Ratio"));
```

`OptionRuntime` adopts the original `ConfigEntry<T>` instance directly with two-way change notifications while keeping the original `.cfg` section, key, and type intact.

## Capability: Open The Vanilla Option Page

```csharp
Options.OpenWindow();
```

The "Mod Settings" tab inside the vanilla option window uses a two-pane left-mod / right-options layout. `Bool` uses a checkbox, `Enum` uses a dropdown, `IntRange` / `FloatRange` / `DoubleRange` use sliders, and `String`, `Int`, `Float`, and `Double` use input fields. Edits and Reset clicks write back to each mod's BepInEx config when the vanilla Apply button is used. The page must be opened after `UIRoot` is initialized; author code can call `Options.OpenWindow()` from a custom button, key bind, or UI callback. `OpenGlobalSavesWindow()` remains only as a source-compatibility no-op and does not open a player window.

## Option metadata and conditions

`UiOptionPanelWindow` and vanilla settings read the same descriptor. Bind a custom dropdown to the result of `BindChoice` with `combo.WithOptionEntry(mode)`. Destroying the control releases its subscription.

```csharp
var mode = section.BindChoice("Mode", "auto", new[]
{
    new OptionChoice("auto", "Automatic"),
    new OptionChoice("manual", "Manual")
}, "Operating mode");
mode.Tooltip = "Pick automatic or manual operation.";
mode.EnabledWhen = () => !Multiplayer.IsMultiplayerActive;
mode.VisibleWhen = () => true;
mode.ReadOnlyWhen = () => false;

var rate = section.BindPercent("Rate", 0.25f, "Processing ratio", step: 0.05f);
rate.DisplayName = "Processing ratio";
```

`OptionEntry<T>` exposes seven metadata members: `Choices`, `DisplayName`, `Tooltip`, `Format`, `EnabledWhen`, `VisibleWhen`, and `ReadOnlyWhen`. Writes land on the same option descriptor, so the vanilla Mod Settings tab and author custom `UiWindow` controls read one shared metadata source. `BindChoice` registers a discrete choice with optional display names, showing names while storing raw values; `BindPercent` registers a 0..1 ratio displayed as a percent with the `P0` format and snapped to a `0.05` (5%) step by default. `EnabledWhen` returning false disables the control in both surfaces (for example `() => !Multiplayer.IsMultiplayerActive` during multiplayer), `VisibleWhen` returning false hides the row, and `ReadOnlyWhen` returning true keeps the row visible but blocks editing. A throwing predicate falls back to enabled, visible, and editable with a logged warning.

`OptionUi` carries the same fields so direct short entries such as `Options.Bool(...)` can declare them in one object initializer. `Format` drives slider labels, and `Choices` display names drive both the dropdown and discrete sliders. Conditions are evaluated on open, tab switch, and rebuild, then refreshed for the vanilla Mod Settings tab, `UiOptionPanelWindow`, and `UiWindow` bound controls whenever an option value or `OptionEntry` metadata changes; custom dropdowns bound through `WithOptionEntry` / `SetOptionEntry` refresh in step. Controls that depend on external non-option state still need an author-triggered rebuild.

A translated option description key is resolved in the current language when bound to `.cfg`, falling back to the raw key when no translation exists. The vanilla settings page and `UiOptionPanelWindow` measure wrapped tooltip lines so long hints do not overlap the following row. `Float` / `Double` writes reject `NaN`, `Infinity`, and `-Infinity`; invalid input fields revert to the current value, and slider step correction does not commit twice on synchronous reentry. `OptionEntry<T>.Changed` isolates each subscriber exception so one failing handler does not block other subscribers or cache updates.

The `Enum` dropdown recognizes both `Choices` and `ChoiceOptions`: a descriptor with only `ChoiceOptions` still renders a dropdown, and when both arrays exist the same index selects both the displayed label and the raw value written back. An invalid numeric `Format` falls back to the default format instead of interrupting tab switches for every mod's settings page; range sliders normalize non-finite bounds to a finite range, and invalid input or steps never write `NaN` or `Infinity`.


## Boundaries

- Backing BepInEx entries bind with native CLR types (`bool`, `int`, `float`, `double`, `string`) via `ConfigEntryBase` and adopt existing entries on the same `ConfigFile` without type conflicts.
- Options are displayed as a page inside the vanilla option window; DSPCore does not create a separate settings window.
- Key bindings are not option rows. `CanOverride=true` key bindings are injected into the vanilla `BuiltinKey` / `overrideKeys` data model and handled by the vanilla key-binding page.
- Invalid `Int` / `Float` input is reverted to the current config value; range sliders write back according to their minimum, maximum, and step values.
- `mod.OptionsPage(...)` registers the page and returns a context. `Options.RegisterPage(...)` remains available for old calls that only want to register the page descriptor.
- `OptionUi.Order` only changes in-window ordering inside the same page; it does not change config load order.
- The Reset button only writes the descriptor default value; it does not run migrations, restart logic, or custom side effects.
- The text export format is for DSPCore's own `ImportText(...)` round trip, not a promised hand-editing format.
- Imports only overwrite registered options; they do not create new option descriptors.
- Config keys should stay stable so player configuration remains valid.
- Options with the same `Section` and `Key` in different mods stay isolated. Legacy unowned entries such as `Options.GetString(...)` remain compatible and resolve a unique matching scoped option; when multiple mods reuse the same `Section` and `Key`, query through `mod.OptionsScope()` or the owning page/section context.
- `OptionRegistry.GetAll()`, `GetPages()`, and `GetVersions()` return snapshots; the global registry returns all entries while a scoped registry returns only that mod's entries.
- `OptionRegistry.Register` and the `Options` registration shortcuts reject null or whitespace `Section` / `Key` before replacing an existing descriptor. Owner mod GUIDs are trimmed on registration and lookup; querying an empty section, empty key, or missing entry returns an empty string or default value, and `SetString` returns `false` instead of throwing.

## Examples

- `Examples/OptionRegistration.md`
- `Examples/OptionRegistrationExample.cs`

`OptionEntry<T>.Value` reads the cached typed value. DSPCore refreshes it on config changes, imports and file rebinding. Keep the handle when reading it every tick.
