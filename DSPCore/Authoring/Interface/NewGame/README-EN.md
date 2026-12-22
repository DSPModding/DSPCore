# New Game Options (NewGame)

The NewGame module lets mods register toggles, enum choices and sliders for galaxy creation and receive a callback when the player starts a new game, covering adjustments that only apply on new-game creation such as fast start or skipping early progression.

## What This Module Provides

- **Single entry button on galaxy select**: When no mod registers new-game options, `UIGalaxySelect` stays completely vanilla. When at least one mod registers options, DSPCore adds **only one** clean row below `sandbox-mode` (`Mod Start Options → Mod Options >>`, matching the vanilla `darkFogDetailBtn` style) so installing many mods never clutters the main creation panel.
- **Scrollable per-mod sub-page**: Clicking the entry button opens a dedicated full-screen sub-page inside `UIGalaxySelect` listing each mod in registration order with its own mod header card, toggles, wrapped tips, vertical scrollbar, `Reset Defaults`, and `Back` (pressing `Esc` returns to galaxy creation instead of exiting to the main menu).
- **Automatic new-game hook**: Callbacks registered through `mod.OnNewGame(...)` run after `GameData.NewGame` completes, when `gameData.galaxy` already exists and planets, player, or history data can be adjusted directly.
- **Demo and save loading excluded**: Demo starts (`DSPGame.LoadDemoIndex > 0`, `DSPGame.IsMenuDemo`, `DSPGame.IsCombatCutscene`) and save loading (non-empty `DSPGame.LoadFile`) never invoke new-game callbacks.
- **Safe repeated registration**: Registering the same ID again from the same mod keeps one item in its original order, and a value the player already changed is not reset by re-registration.
- **Isolated callback failures**: When one mod callback throws, DSPCore reports it through error diagnostics and the remaining callbacks still run.

## Quick Start

```csharp
var mod = DspCore.Bind(this)
    .SetDisplayName("My Mod");

var fastStart = mod.NewGameOptions.Toggle("fastStart", "Fast Start", tip: "Unlock early techs and supply building materials at start.");

var subscription = mod.OnNewGame(game =>
{
    if (!fastStart) return;
    // Adjust game.galaxy, game.history, or player state here.
});
```

Store the returned `IDisposable` and call `subscription.Dispose()` on unload. Each registration runs independently in registration order. Disposal affects future dispatches and is safe to repeat.

To remember the last choice, use a config entry for the toggle default. Keep `remember` and call `remember.Dispose()` on unload.

```csharp
var fastStart = mod.NewGameOptions.Toggle(
    "fastStart", "Fast Start", () => myFastStartConfig.Value, tip: "Fast Start Tip");
var remember = fastStart.OnChanged(value => myFastStartConfig.Value = value);
```

## Behavior

- `mod.SetDisplayName(keyOrName)` supplies the same display name for the start options group and Mod Settings. Otherwise both follow the framework's shared fallback rules.
- `Toggle`, `Choice`, `IntRange` and `FloatRange` all return `NewGameSelection<T>`. Keep the handle and read `.Value` or convert implicitly to `T` when needed. Assigning to a `bool` or `int` captures the value at that moment.
- Each mod can use the same local ID. The context qualifies it automatically and rejects another mod's prefix with `ArgumentException`. The same rule applies to `IsEnabled(id)`.
- `selection.OnChanged(handler)` dispatches in subscription order when a player edit or manual reset changes the value. Each call returns an independent `IDisposable`. Subscriptions survive repeated declarations. Exceptions log warnings and let remaining listeners run. A listener that changes a selection supersedes any pending notification for its previous value.
- `title` and `tip` accept either literal display text or a registered localization key; DSPCore translates the key first and falls back to the raw text.
- `mod.NewGameOptions.IsEnabled(id)` returns the current value at any time; unregistered IDs return `false`.
- Opening galaxy selection silently restores all defaults. Both opening the screen and manually resetting re-evaluate dynamic defaults. Starting a game keeps the selections until the next reset.
- `defaultValueProvider` is evaluated once per registration or reset and never under a DSPCore internal lock, so it may safely read or update other new-game options; if the provider throws, DSPCore logs a warning and falls back to the default value (`false` on registration, the value resolved at registration on reset) without affecting other options.
- Selections stay in local memory by default. Saves and multiplayer synchronization exclude them.
- Reopening or rebuilding the mod new-game sub-page preserves each vanilla galaxy-creation group's visibility recorded before its first hide instead of overwriting it with `false`. Closing the sub-page or exiting after a sub-page build failure restores those groups to their original states, so returning never leaves the new-game screen permanently blank.

## Boundaries

- The main entry row clones the vanilla `sandbox-mode` row and `darkFogDetailBtn`; when those templates are missing DSPCore logs a warning and new-game callbacks still run.
- New-game callbacks run synchronously after `GameData.NewGame` succeeds and save handlers reset, before `Lifecycle.OnNewGame`, so they suit data adjustments rather than long-running asynchronous work.
- Save loading, demos, and the combat cutscene never trigger new-game callbacks; a mod that needs to know whether the current save came from a new game should record that state in its own save data.

## Enums and numbers

The [example](Examples/NewGameOptionsExample.cs) shows `mod.NewGameOptions.Choice`, `IntRange` and `FloatRange`. Read `.Value` in `mod.OnNewGame`. Labels follow enum value order. Slider bounds and defaults must be finite, with minimum below maximum. Integer bounds are limited to ±16777216. Repeating the same declaration keeps the selection. Conflicting declarations throw. Reopening galaxy selection or resetting defaults clears local choices. Values stay in local memory.
