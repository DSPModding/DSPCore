# New Game Options (NewGame)

The NewGame module lets mods register independent new-game toggle options for galaxy creation and receive a callback when the player starts a new game, covering adjustments that only apply on new-game creation such as fast start or skipping early progression.

## What This Module Provides

- **Single entry button on galaxy select**: When no mod registers new-game options, `UIGalaxySelect` stays completely vanilla. When at least one mod registers options, DSPCore adds **only one** clean row below `sandbox-mode` (`Mod Start Options → Mod Options >>`, matching the vanilla `darkFogDetailBtn` style) so installing many mods never clutters the main creation panel.
- **Scrollable per-mod sub-page**: Clicking the entry button opens a dedicated full-screen sub-page inside `UIGalaxySelect` listing each mod in registration order with its own mod header card, toggles, wrapped tips, vertical scrollbar, `Reset Defaults`, and `Back` (pressing `Esc` returns to galaxy creation instead of exiting to the main menu).
- **Automatic new-game hook**: Callbacks registered through `mod.OnNewGame(...)` run after `GameData.NewGame` completes, when `gameData.galaxy` already exists and planets, player, or history data can be adjusted directly.
- **Demo and save loading excluded**: Demo starts (`DSPGame.LoadDemoIndex > 0`, `DSPGame.IsMenuDemo`, `DSPGame.IsCombatCutscene`) and save loading (non-empty `DSPGame.LoadFile`) never invoke new-game callbacks.
- **Safe repeated registration**: Registering the same ID again from the same mod keeps one item in its original order, and a value the player already changed is not reset by re-registration.
- **Isolated callback failures**: When one mod callback throws, DSPCore reports it through error diagnostics and the remaining callbacks still run.

## Quick Start

```csharp
var mod = DspCore.Bind(this, ModKind.Standard)
    .SetDisplayName("My Mod");

mod.NewGameOptions.Toggle("fastStart", "Fast Start", "Unlock early techs and supply building materials at start.", defaultValue: false);

var subscription = mod.OnNewGame(game =>
{
    if (!mod.NewGameOptions.IsEnabled("fastStart")) return;
    // Adjust game.galaxy, game.history, or player state here.
});
```

Store the returned `IDisposable` and call `subscription.Dispose()` on unload. Each registration runs independently in registration order. Disposal affects future dispatches and is safe to repeat.

If an option is backed by a `ConfigEntry<bool>` so the player's last choice persists across sessions, use the dynamic provider + change callback overload:

```csharp
mod.NewGameOptions.Toggle(
    "fastStart",
    "Fast Start",
    "Fast Start Tip",
    () => myFastStartConfig.Value,
    value => myFastStartConfig.Value = value);
```

## Behavior

- Prefer declaring the mod's bilingual display name once via `mod.SetDisplayName(keyOrName)` so both Mod Start Options and Mod Settings display localized friendly names instead of raw English DLL or BepInEx names. Use `mod.NewGameOptions.SetModTitle(title)` only when you need a sub-page-specific override. When omitted, DSPCore falls back to the mod settings page title, BepInEx plugin name, then mod GUID.
- `mod.NewGameOptions.Toggle(id, title, tip, defaultValue)` registers an independent toggle and returns a read-only `NewGameOptionDescriptor`. Its `Value` tracks the current choice and its `Id` is prefixed with `modGuid:`. Even when multiple mods use the same local ID (such as `fastStart`), each mod's option stays isolated. When an already-prefixed ID is passed, its prefix must exactly match the owning mod GUID; a foreign prefix throws `ArgumentException` and never registers or overwrites another mod's toggle, and `IsEnabled(id)` follows the same rule.
- `title` and `tip` accept either literal display text or a registered localization key; DSPCore translates the key first and falls back to the raw text.
- `mod.NewGameOptions.IsEnabled(id)` returns the current value at any time; unregistered IDs return `false`.
- Opening the galaxy select screen resets every toggle to its default value; the sub-page `Reset Defaults` button also re-evaluates `defaultValueProvider` instead of using the registration snapshot; after a new game is created the values stay in the current process until the screen opens again or defaults are restored.
- `defaultValueProvider` is evaluated once per registration or reset and never under a DSPCore internal lock, so it may safely read or update other new-game options; if the provider throws, DSPCore logs a warning and falls back to the default value (`false` on registration, the descriptor default on reset) without affecting other options.
- Toggle values live in memory by default; they are not written to saves and are not synchronized in multiplayer.
- Reopening or rebuilding the mod new-game sub-page preserves each vanilla galaxy-creation group's visibility recorded before its first hide instead of overwriting it with `false`. Closing the sub-page or exiting after a sub-page build failure restores those groups to their original states, so returning never leaves the new-game screen permanently blank.

## Boundaries

- The main entry row clones the vanilla `sandbox-mode` row and `darkFogDetailBtn`; when those templates are missing DSPCore logs a warning and new-game callbacks still run.
- New-game callbacks run synchronously after `GameData.NewGame` succeeds and save handlers reset, before `Lifecycle.OnNewGame`, so they suit data adjustments rather than long-running asynchronous work.
- Save loading, demos, and the combat cutscene never trigger new-game callbacks; a mod that needs to know whether the current save came from a new game should record that state in its own save data.

## Enums and numbers

The [example](Examples/NewGameOptionsExample.cs) shows `mod.NewGameOptions.Choice`, `IntRange` and `FloatRange`. Read `.Value` in `mod.OnNewGame`. Labels follow enum value order. Slider bounds and defaults must be finite, with minimum below maximum. Integer bounds are limited to ±16777216. Repeating the same declaration keeps the selection. Conflicting declarations throw. Reopening galaxy selection or resetting defaults clears local choices. Values stay in local memory.
