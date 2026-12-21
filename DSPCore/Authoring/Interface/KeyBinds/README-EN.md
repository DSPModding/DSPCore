# KeyBinds

`mod.BindKey(...)` returns a `KeyBindHandle`. Supply a callback for an action, keep the handle to poll in your own `Update`, or do both. `KeyBinds.GetAll()` returns a read-only snapshot of the declarations.

`displayName` accepts a vanilla translation key, a mod translation key or plain text. The controls page uses each language table’s translation and falls back to the supplied text. Late registration, edits and player overrides refresh loaded tables. A direct player override for the binding label wins in that language.

## What This Block Gives You

- You do not need every mod to write its own `Input.GetKeyDown` / `GetKey` / `GetKeyUp` polling.
- Default key parsing and simple `Ctrl` / `Alt` / `Shift` modifiers are centralized in DSPCore.
- Gameplay callbacks stay silent on the main menu, demos and cutscenes; modifiers are matched exactly.
- Key bindings with `CanOverride=true` are injected into the vanilla `BuiltinKey` / `overrideKeys` data model and appear directly on the vanilla key-binding page.
- Player rebind, restore-default, and conflict hints reuse the vanilla `UIKeyEntry` behavior.
- Callback exceptions are reported through the ErrorWindow system instead of being silently swallowed or breaking the whole update flow.
- One descriptor model covers press, hold, and release triggers.
- Key identity is the pair of `OwnerModGuid` and `Id`, so different mods may reuse the same `Id` without overwriting each other.

## Capability: Register Key Bindings

```csharp
mod.BindKey(
    id: "example-toggle",
    displayName: "ExampleToggle",
    defaultKey: "Ctrl+K",
    callback: TogglePanel,
    configure: options => options.ConflictGroup = 100);
```

`DefaultKey` uses Unity `KeyCode` names and may include simple `Ctrl`, `Alt`, or `Shift` modifiers. `Action` can be `Press`, `Hold`, or `Release`. `ConflictGroup` is written to the vanilla `BuiltinKey.conflictGroup`, so conflict checking belongs to the vanilla key-binding page.

## Polling in your own Update

```csharp
// Keep the handle at startup.
var preview = mod.BindKey("preview", "Example.Preview", "Shift+P");

// Read that same handle each frame.
bool showPreview = preview.IsPressed;
bool started = preview.WasPressed;
bool finished = preview.WasReleased;
string shortcut = preview.CurrentKey.ToTokenString(0);
```

`IsPressed` stays true while held. `WasPressed` and `WasReleased` are true only on the corresponding frame. Reading them never consumes an event. While typing, outside gameplay, in demos or during cutscenes, all three return false and callbacks pause. `CurrentKey` remains available and returns a `CombineKey` copy including modifiers. Read it again after a rebind or a reset.

Omit `callback` for polling alone. Existing handles follow a replacement registered by the same mod under the same ID. Set `options.Action` to `CoreKeyAction.Hold` or `CoreKeyAction.Release` in `configure` to change the default press trigger.

## What DSPCore Does After The Call

- Registration stores descriptors by `OwnerModGuid` + `Id`; for the same mod and `Id`, a later registration replaces the earlier one, while different mods with the same `Id` are kept separate. A blank `id` or null `callback` throws an argument exception and leaves existing registrations intact.
- When `CanOverride=true`, DSPCore appends a `BuiltinKey` to the vanilla key list and expands `GameOption.overrideKeys` / `VFInput.override_keys`.
- The vanilla key-binding page creates the matching `UIKeyEntry`. Player overrides are saved to `BepInEx/config/DSPCore/keybinds.dat`, outside the vanilla options.xml 256-key export area.
- Each update, DSPCore prefers the player override from the vanilla override array; missing overrides fall back to `DefaultKey`.
- Callbacks only trigger while the game is running, `GameMain.data` is loaded, and the game is not in a main-menu demo, combat cutscene, or demo with `LoadDemoIndex != 0`. Key registration and array growth still run on the main menu so the key-binding page can show the entries.
- Modifier matching is exact: when a binding declares `Ctrl` / `Alt` / `Shift`, extra undeclared modifiers suppress press and hold triggers; release bindings also stay silent while extra modifiers are held.
- When the primary key is itself a modifier such as `LeftControl`, `LeftAlt`, or `LeftShift`, its own modifier bit is accepted as part of the binding.
- Player overrides are saved and restored by key name, so late or reordered mod registration still maps saved values onto the current key IDs.
- Depending on `Action`, DSPCore calls `Input.GetKeyDown`, `Input.GetKey`, or `Input.GetKeyUp`.
- If the callback throws, DSPCore reports the error under `OwnerModGuid`.

## What This Block Does Not Own

- `ConflictGroup` is handled by the vanilla UI; DSPCore does not automatically rebind keys, disable callbacks, or choose mod priority.
- Keep callbacks small. Expensive scans or complex state machines should be handled by your mod's later update flow.
- Invalid player config logs one warning and falls back to the default key; if the default key is invalid too, the binding is skipped.

## Examples

- `Examples/KeyBindRegistration.md`
- `Examples/KeyBindRegistrationExample.cs`
