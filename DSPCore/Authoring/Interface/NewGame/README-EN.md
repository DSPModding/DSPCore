# New Game Options (NewGame)

The NewGame module lets mods add their own toggle options to the galaxy select screen and receive a callback when the player starts a new game, covering adjustments that only apply when a new game is created, such as fast start or skipping early progression.

## What This Module Provides

- **Automatic galaxy select wiring**: After `UIGalaxySelect._OnOpen`, DSPCore clones registered toggles below the vanilla sandbox-mode toggle and syncs their state after `UIGalaxySelect.UpdateUIDisplay`, so mods never locate UI hierarchy objects or manage toggle objects themselves.
- **Automatic new-game hook**: Callbacks registered through `mod.OnNewGame(...)` run after `GameData.SetForNewGame` completes, when `gameData.galaxy` already exists and planets, player, or history data can be adjusted directly.
- **Demo and save loading excluded**: Demo starts (`DSPGame.LoadDemoIndex > 0`, `DSPGame.IsMenuDemo`, `DSPGame.IsCombatCutscene`) and save loading (non-empty `DSPGame.LoadFile`) never invoke new-game callbacks.
- **Safe repeated registration**: Registering the same ID again from the same mod keeps one row in its original order, and a value the player already changed is not reset by re-registration.
- **Isolated callback failures**: When one mod callback throws, DSPCore reports it through error diagnostics and the remaining callbacks still run.

## Quick Start

```csharp
var mod = DspCore.Bind(this);

mod.NewGameOptions.Toggle("fastStart", "Fast Start", "Unlock early techs and supply building materials at start.", defaultValue: false);

mod.OnNewGame(game =>
{
    if (!mod.NewGameOptions.IsEnabled("fastStart")) return;
    // Adjust game.galaxy, game.history, or player state here.
});
```

## Behavior

- `mod.NewGameOptions.Toggle(id, title, tip, defaultValue)` registers a toggle and returns a `NewGameOptionDescriptor` whose `Id` is prefixed with `modGuid:`; an ID that already contains a colon is treated as a qualified ID and kept as-is.
- `title` and `tip` accept either literal display text or a registered localization key; DSPCore translates the key first and falls back to the raw text.
- `mod.NewGameOptions.IsEnabled(id)` returns the current value at any time; unregistered IDs return `false`.
- Opening the galaxy select screen resets every toggle to its default value; after a new game is created the values stay in the current process until the screen opens again.
- Toggle values live in memory only; they are not written to saves and are not synchronized in multiplayer.

## Boundaries

- Toggle rows are cloned from the vanilla `sandbox-mode` row; when that template is missing DSPCore logs a warning and new-game callbacks still run.
- New-game callbacks run synchronously after the vanilla body of `GameData.SetForNewGame`, so they suit data adjustments rather than long-running asynchronous work.
- Save loading, demos, and the combat cutscene never trigger new-game callbacks; a mod that needs to know whether the current save came from a new game should record that state in its own save data.
