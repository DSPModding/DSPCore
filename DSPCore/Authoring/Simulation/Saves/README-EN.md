# Saves

The Saves block lets a mod store its own state in DSPCore `.dspcore` sidecar save files and follow vanilla new-game, load, save, delete-save, and autosave rotation flows. It also provides `mod.GlobalSave.Register(...)` and `mod.GlobalSave.RegisterAuto(...)` for cross-save state.

## What This Block Gives You

- You do not need to patch `GameSave`, manage sidecar file names, handle autosave rotation, or delete matching sidecar files yourself.
- Each mod owns a save segment by GUID. Import/export exceptions are reported to Errors, so mods do not have to share one fragile binary layout.
- Registering a per-save handler throws `ArgumentException` if the mod GUID exceeds 1024 UTF-8 bytes.
- `IntoOtherSave()` is called for new games or saves that do not contain your mod data, reducing the risk of state leaking from one save into another.
- Covered legacy DSPModSave handlers bridge into the same SaveRegistry for migration.
- Mods that need existing DSPModSave `.moddsv` data after an upgrade can opt in to a missing-block fallback per handler; data already present in `.dspcore` always wins.
- `mod.Save.RegisterAuto<TState>(...)` can create and save simple state objects marked with `[CoreSaveField]`; pass an existing instance when defaults or dependencies must be prepared first.
- `mod.GlobalSave.RegisterAuto<TState>(...)` / `mod.GlobalSave.Register(...)` store cross-save data, suitable for achievement statistics, global unlock records, or player-profile-level state. It is not Config, and DSPCore does not provide a player-facing window or editor for it.
- Tagged block helpers let evolving fields be read and written by tag; unknown fields are skipped, lowering version-upgrade cost.

## Capability: Save Simple State With An Automatic Schema

```csharp
private sealed class ExampleState
{
    [CoreSaveField("selected_item"), CoreSaveProtoId(ProtoKind.Item)]
    public int SelectedItemId { get; set; }

    [CoreSaveField("recipes"), CoreSaveProtoKey(ProtoKind.Item), CoreSaveProtoValue(ProtoKind.Recipe)]
    public Dictionary<int, int> RecipesByItem { get; set; } = new();

    [CoreSaveField("counter")]
    public int Counter { get; set; }

    [CoreSaveField("enabled")]
    public bool Enabled = true;
}

private static ExampleState Register(ModContext mod) => mod.Save.RegisterAuto<ExampleState>();
```

`mod.Save.RegisterAuto<TState>(...)` creates the state object with a parameterless constructor and registers it as a save handler. Export writes the schema version and each `[CoreSaveField]` member. Import restores the defaults captured during registration first, then reads existing fields by tag; missing fields keep their defaults. Pass `options => { options.Version = 2; options.Migrate = Migrate; }` when older versions need migration. A failed known field skips migration but other readable fields still recover. Missing fields do not block migration.

Strings preserve null separately from empty. Legacy empty strings remain empty. `HashSet` and `Dictionary` fields reuse comparers from the registered defaults; the comparer itself is not serialized.

If the state object needs constructor arguments, dependency injection, or prepared defaults before registration, use the instance overload: `mod.Save.RegisterAuto(state)`.

Automatic saves support `bool`, `byte`, `short`, `int`, `long`, `float`, `double`, `string`, enums, and one-dimensional arrays, `List`, `HashSet`, `Dictionary` and annotated nested objects built from supported types. Registration rejects recursive type definitions.

### Remapping saved proto IDs automatically

`mod.Save.RegisterAuto` uses `ProtoIds.CurrentRemap` once per marked ID as it reads the save. `Migrate` receives local IDs. Without a mapping, IDs stay unchanged. Defaults for missing fields also stay unchanged. Markers leave the binary format intact, so you can read old saves with the same tags and types. `mod.GlobalSave.RegisterAuto` always keeps the original IDs.

- Add `[CoreSaveProtoId(ProtoKind.Item)]` to a `[CoreSaveField]` member of type `int`, `int?`, or a one-dimensional array, `List` or `HashSet` of those IDs. You can nest these containers. Mark the individual members of nested objects.
- Mark either or both sides of a dictionary with `[CoreSaveProtoKey(...)]` and `[CoreSaveProtoValue(...)]`. Each side supports the same ID types and collections. For item counts, mark only the item key. Ordinary integers such as quantities stay unchanged. Registration rejects incompatible types, missing `[CoreSaveField]` tags and invalid proto kinds.
- A null dictionary key, duplicate key or duplicate `HashSet` element fails that field and skips `Migrate`. Other readable fields still recover. Empty string keys are valid. If remapping causes a key or set element collision, or the table cannot resolve a marked managed ID, DSPCore throws `SaveImportRejectedException` to reject the load.

## Capability: Save Cross-Save Global Data

Global data also supports `[CoreSaveField]` or binary callbacks. DSPCore writes it to `DSPCore/GlobalSaves.dspcore` under the BepInEx config directory. Rotating or deleting a game save leaves this file intact.

```csharp
private sealed class GlobalState
{
    [CoreSaveField("total_runs")]
    public int TotalRuns { get; set; }
}

private static GlobalState RegisterGlobal(ModContext mod) => mod.GlobalSave.RegisterAuto<GlobalState>(
    options => options.Initialize = state => state.TotalRuns = 0);
```

Delegate style:

```csharp
mod.GlobalSave.Register(
    export: writer => writer.Write(totalRuns),
    import: reader => totalRuns = reader.ReadInt32(),
    initialize: () => totalRuns = 0);
```

DSPCore imports global data at startup. If a mod registers later, DSPCore immediately imports its existing data or calls its initializer. To reuse instance methods, call `mod.GlobalSave.Register(state.Export, state.Import, state.Initialize)`. Save requests during import or initialization are coalesced until all handlers finish. Recursive requests during export are ignored. DSPCore saves global data once during plugin shutdown. Call `DspCore.SaveGlobal()` to request an immediate write of global data for all mods. GlobalSaves has no player-facing window. Use mod or DSPCore logs for troubleshooting.

## Register save callbacks

Pass existing methods to `mod.Save.Register(export, import)` without implementing an interface or creating a separate state class. The optional third argument accepts a parameterless reset method to clear state from the previous save. To select a load phase or import legacy data, pass a `configure` callback as the third argument and set `SaveOptions.IntoOtherSave` there.

```csharp
mod.Save.Register(
    export: writer => writer.Write(counter),
    import: reader => counter = reader.ReadInt32(),
    reset: () => counter = 0);
```

You can pass existing instance methods at startup or during feature registration. For automatic saves, `options.IntoOtherSave = state => ...` receives the state after its defaults have been restored.

```csharp
mod.Save.Register(state.Export, state.Import, state.IntoOtherSave);
```

`CoreLoadOrder.Preload` imports before the main game load flow, and `CoreLoadOrder.Postload` imports after it. Most ordinary mod state should use `Postload`.

Each mod has one handler under `mod.Save` and one under `mod.GlobalSave`. Calling `Register` or `RegisterAuto` again in the same scope replaces the previous handler and records a `Save.HandlerReplaced` warning identifying the mod and scope. `mod.Save.Remove()` removes only the bound mod’s per-save handler. It returns `true` on removal and `false` on repeated calls. The global handler and `mod.Save.OnProtoIdsRemapped(...)` callback remain active. One mod may subscribe several times. Each handle cancels only its own subscription, even when multiple subscriptions use the same method.

## What DSPCore Does After The Call

- After a successful vanilla save, DSPCore rebuilds the matching `.dspcore` from currently registered `modGuid` entries. It does not copy unregistered mods' standalone blocks from the overwritten file. A successful zero-byte export is a valid block and calls `Import` rather than `IntoOtherSave` on load.
- Built-in handlers omit empty blocks. Pending components and planet systems for unloaded factories and unmatched galaxy and star records are still saved. If no blocks remain, DSPCore creates no sidecar and removes any old one for that slot, including the temporary autosave slot.
- Global saves use `DSPCore/GlobalSaves.dspcore` and store one data block per registered global handler `modGuid`; DSPCore does not show those blocks in a player-facing window.
- Before loading a save, DSPCore opens the `.dspcore` file and reads its header, then calls `Import` by `CoreLoadOrder`.
- If the current save has no data for a registered mod, DSPCore calls that handler's `IntoOtherSave()`.
- After `GameData.NewGame` succeeds, DSPCore runs `IntoOtherSave()` before `mod.OnNewGame` and `Lifecycle.OnNewGame`. A failed start leaves the old save state intact. Clients skip the reset once for protected handshake imports and apply deferred host data after local initialization.
- Preload handlers run before vanilla import. A false result or exception skips Postload and `Lifecycle.OnAfterLoad`. Use `Lifecycle.OnLoadFinished` to release temporary state acquired in `OnBeforeLoad`. A recoverable error in one block still uses the per-handler fallback.
- Autosaves rotate matching `.dspcore` files for `_autosave_0`, `_autosave_1`, `_autosave_2`, and `_autosave_3`.
- Deleting a vanilla save deletes the matching `.dspcore` file.

- DSPCore writes each `.dspcore` file to a temporary file in the same directory before replacing the target. Global saves retain previous blocks for absent mods and handlers whose export failed.
- The game and sidecar are staged before replacing the slot. A handler export failure cancels the save. A file replacement or rotation failure triggers rollback and returns failure. This cannot guarantee recovery from a crash between file operations. A locked sidecar, malformed header, overlapping blocks or invalid ranges block loading before callbacks, even with a valid game footer. A missing sidecar remains valid.

## Strict validation: rejecting an incompatible save

By default, a damaged field is skipped and an ordinary exception such as `InvalidDataException` during a whole-block import resets only the affected mod. Throw `SaveImportRejectedException` only when continuing would be unsafe. For example, check a required format version in a Preload `Import`:

```csharp
int version;
try { version = reader.ReadInt32(); }
catch (EndOfStreamException ex) { throw new SaveImportRejectedException("Missing format version.", ex); }
if (version != 1)
    throw new SaveImportRejectedException("Only format 1 is supported. Restore the mod version that wrote this save.");
```

- Both tuple and `SaveField` overloads of `ReadBlocks`, `ReadList` and `mod.Save.RegisterAuto` propagate explicit rejection. You can throw from a field, list item, property setter, migration or `onBlockError`. Use `(message, innerException)` to preserve the cause. Missing fields do not run callbacks, so check for required fields after reading.
- All `Lifecycle.OnBeforeLoad` subscribers still run. Rejection there, in legacy `BeforeGameImport` inspection or in Preload prevents vanilla import. Rejection during regular native or legacy import calls the failing handler's `IntoOtherSave()` to clear partial state and stops remaining imports. Preflight rejection does not reset the handler.
- A Postload rejection also makes `GameSave.LoadCurrentGame` return `false`. Rejection skips `OnProtoIdsRemapped` and `OnAfterLoad`, releases the load context and calls `OnLoadFinished(false)` once. Validate early: DSPCore cannot roll back side effects already performed by vanilla or other mods.
- `OnProtoIdsRemapped` is a notification, not a veto. Subscriber exceptions remain isolated. Global saves do not participate in game-load rejection.

## Capability: Use Tagged Blocks For Evolving Fields

Use the same stable field tags in the export and import callbacks. The reader skips unknown tags as fields change.

```csharp
mod.Save.Register(
    writer => writer.WriteBlocks(("Counter", w => w.Write(counter))),
    reader =>
    {
        counter = 0;
        reader.ReadBlocks(("Counter", r => counter = r.ReadInt32()));
    },
    () => counter = 0);
```

To observe individual field errors, pass a sequence of `SaveField` declarations to `reader.ReadBlocks(fields, onBlockError)`.

### Named Fields, Historical Aliases And Recovery Status

When a field is renamed while keeping the same payload, declare the current name and historical aliases with `SaveField.Read(name, import, params string[] aliases)`:

```csharp
SaveRecoveryStatus status = reader.ReadBlocks(
    SaveField.Read("Counter", r => counter = r.ReadInt32(), "LegacyCounter"),
    SaveField.Read("Settings", r => settings = r.ReadInt32()));
```

- The current name outranks aliases, and aliases follow declaration order regardless of block order in the file.
- A field applies at most once even when several matching blocks exist; duplicate tags keep only the highest-priority block.
- Field callbacks run in declaration order rather than file block order.
- Unknown blocks are skipped by their own length as a normal version difference; missing declared fields leave the caller's current value unchanged.
- A corrupt payload or ordinary field callback exception affects only that field while other fields still import; observe failures through `onBlockError`.
- The returned `SaveRecoveryStatus` is `Complete` (structurally intact list with no field failure), `Partial` (truncated list or some field failures with recovered data) or `Failed` (invalid count, corrupt header or no field recovered).

### Lists And Byte Compatibility

`writer.WriteList(items, (w, item) => ...)` and `reader.ReadList(...)` / `reader.ReadList<T>(...)` write one length-delimited `Item` block per element with the exact FE3.x layout:

```csharp
writer.WriteList(entries, (w, entry) => w.WriteBlocks(
    ("Id", bw => bw.Write(entry.Id)),
    ("Name", bw => bw.Write(entry.Name))));
List<Entry> restored = reader.ReadList(r =>
{
    int id = 0;
    string name = string.Empty;
    r.ReadBlocks(
        SaveField.Read("Id", f => id = f.ReadInt32()),
        SaveField.Read("Name", f => name = f.ReadString()));
    return new Entry(id, name);
});
```

- Every element has its own length boundary; an ordinary callback exception skips only that element and later elements still import, while non-`Item` tags are skipped by length.
- `maximumCount` defaults to 1000000; a negative count or a count above the limit throws `InvalidDataException` without preallocating by the declared count.
- Writes backfill each block length in place on seekable streams and fall back to a temporary buffer with identical bytes on non-seekable streams.
- All blocks share the `Int32 count + String tag + Int32 payload length + payload bytes` layout and interoperate with existing FE3.x saves.

## Capability: Legacy DSPModSave Compatibility

Legacy mods may use DSPModSave's `crecheng.DSPModSave.IModCanSave`, `ModSaveSettingsAttribute` and `DSPModSavePlugin.AddModSaveManually(...)`. DSPCore routes supported handlers through the same save process. New code should use `mod.Save.RegisterAuto` or `mod.Save.Register(export, import, configure)`.

## Capability: Import Missing Blocks From A Legacy DSPModSave File

This is a strict opt-in: it only applies to handlers that pass `DspModSaveImport` explicitly.

```csharp
mod.Save.Register(
    export: writer => writer.Write(counter),
    import: reader => counter = reader.ReadInt32(),
    configure: options =>
    {
        options.IntoOtherSave = () => counter = 0;
        options.LegacyDspModSaveImport = new DspModSaveImport(reader => counter = reader.ReadInt32())
        {
            FileKey = "com.example.old-mod-guid"
        };
    });
```

The `DspModSaveImport` callback receives the raw bytes that belonged to this mod in the legacy `.moddsv` file, matching what the old `IModCanSave.Import` was given: the legacy format stays the mod's own responsibility, and DSPCore only locates and reads the bytes. `mod.Save.RegisterAuto(state, options => options.LegacyDspModSaveImport = legacy)` accepts a legacy reader too.

For entity migrations, set `BeforeGameImport` to inspect the selected legacy block before vanilla imports entities. The regular callback reads the same bytes from the start. A failed inspection usually skips only that block. If the mod that registered the save handler declared legacy ID rules, an inspection exception blocks the load even before activation. DSPCore checks the registered `modGuid` regardless of the legacy `FileKey` or inspection order.

- The `.moddsv` file with the same save name is read only when the current `.dspcore` file has no block for that `modGuid`; native data always wins when it exists.
- A native block that exists but fails to read or import is never replaced by the legacy file; it still reports the error and calls `IntoOtherSave()` as before.
- When the legacy file has no entry for the mod, behavior matches a handler without the fallback and calls `IntoOtherSave()`.
- New games never read the legacy file; after a successful fallback import, the next save writes the data into `.dspcore` and the legacy file stops participating.
- Multiplayer clients decide from local files only: without a local `.moddsv` nothing changes, and DSPCore never asks the host for that file.

Isolation and limits:

- Invalid headers, unsupported versions, duplicate keys or more than 4096 entries invalidate the directory. Invalid ranges skip only the affected block. A damaged native directory disables legacy import.
- One block is limited to 8 MB by default, adjustable through `MaxBlockBytes`, capped at 64 MB; larger blocks only skip that mod with a warning.
- An ordinary legacy import exception affects only that mod: DSPCore reports it to Errors and calls `IntoOtherSave()`. Explicit rejection blocks the entire load.
- The legacy key defaults to the registered mod GUID; mods that changed their GUID set the old key through `FileKey`.

## What This Block Does Not Own

- It does not design your binary format version for you; complex data should still write a version or use tagged blocks.
- It does not guarantee every legacy DSPModSave edge behavior is reproduced; the compatibility target is to bridge covered handlers into the DSPCore lifecycle.
- It only reads the legacy `.moddsv` file; it never writes back to it, cleans it up after migration, or deletes it.
- If `Import` throws, DSPCore logs the error and calls `IntoOtherSave()`. Use this callback to clear partially imported state.
- Private mod data stays in `.dspcore`. When managed protos are active, DSPCore appends their snapshot and SHA-256 checksum to `.dsv` before vanilla writes the total length.
- Global data has no configuration editor. Players should avoid editing the binary file by hand.

## Identity checks before loading

DSPCore reads the `.dsv` footer first and falls back to `.dspcore` (including v1) when absent. A recognized but corrupt footer, missing identities or incompatible model spans or bindings stop loading before `GameData.Import`. This check covers every entry, including unused historical keys in v1. Use the kind, owner, key and saved ID in the log to restore the required mods. If game import methods no longer match the supported layout, DSPCore blocks loads that require conversion.

When all identities resolve, DSPCore translates references before database lookups and inventory checks, then rebuilds statistical indices. A crafting counter that could also encode a collection counter keeps its original key and generates a diagnostic. Saving again records the local IDs.

### Translating IDs in private data

Avoid remapping marked `mod.Save.RegisterAuto` fields again in `Migrate` or `mod.Save.OnProtoIdsRemapped`. Applying a swap twice reverses it. For custom formats, read `ProtoIds.CurrentRemap` during `Import` or register `mod.Save.OnProtoIdsRemapped(callback)` at startup. Choose one path per field. `ProtoKind.Signal` covers standalone signal protos. Use `MapEncodedSignal` manually for encoded signals. Leave instance IDs, quantities and spray points unchanged.

1. DSPCore prepares the table before game import. Unchanged IDs leave the table null and skip `OnProtoIdsRemapped`. `mod.Save.RegisterAuto` version migration still runs after a successful import. Save list previews also see a null table.
2. After vanilla import, DSPCore runs Postload handlers. If IDs changed, it calls each subscription once in registration order. It then runs `AfterLoad` and clears the table. DSPCore takes a snapshot before dispatch, so changes made by callbacks take effect on the next notification. Reset old state in `IntoOtherSave` because the callback can run even when your private block is absent.
3. For legacy formats without snapshots, declare rules in the data phase. Verify the format in `DspModSaveImport.BeforeGameImport` or `Lifecycle.OnBeforeLoad` before calling `mod.Save.ActivateLegacyProtoIds(migration)`. The rules expire after this load. Without a snapshot or activated rules, the game uses the original IDs.
4. If a callback activates rules and then throws, DSPCore blocks the load before vanilla import. This includes repeated activation of the same rules. `OnBeforeLoad` has no registered owner GUID, so apart from explicit rejection, only that callback's own activation makes its exception block the load.

## Examples

- `Examples/SaveHandler.md`
- `Examples/SaveHandlerExample.cs`
- `Examples/SaveBlocks.md`
- `Examples/SaveBlocksExample.cs`

Register, query and save global data on the game thread. After initialization, background calls throw `InvalidOperationException` before touching shared state.
