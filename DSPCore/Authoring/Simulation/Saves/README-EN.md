# Save data

Use Config for player settings, Save for data that rolls back with the world, and GlobalData for private state shared across worlds.

## Game saves

```csharp
int counter = 0;
void Load(BinaryReader? reader) => counter = reader?.ReadInt32() ?? 0;
void Save(BinaryWriter writer) => writer.Write(counter);
mod.Save.Register(Load, Save);
```

Register once during startup. A second registration replaces the first with a warning. Remove() unregisters the handler without cancelling ID subscriptions. A new world or absent mod block calls Load(null). Even an empty saved block gets a reader. Initialize defaults at the start of Load. Use mod.OnNewGame for starting rewards. Protected client join data skips the local reset. The default is Postload after a successful vanilla load. Set options.LoadOrder to CoreLoadOrder.Preload to run before vanilla import. An exception escaping Load rejects the attempt. Validate required data before publishing it. Release per-attempt state in Lifecycle.OnLoadFinished.

## Cross-save data

```csharp
int lastPage = 0;
mod.GlobalData.Load(reader => lastPage = reader?.ReadInt32() ?? 0);
// Later, when the window closes
mod.GlobalData.Save(writer => writer.Write(lastPage));
```

Both calls run immediately on the game thread. Each mod owns BepInEx/config/DSPCore/GlobalData/{guid}.dspcore. Only a missing file enables lookup in the old GlobalSaves.dspcore. The next explicit save atomically writes the new file, leaving the original intact. Errors propagate. A failed read blocks writing until a successful read. Do not reenter the same file or retain readers and writers. There is no automatic shutdown write.

## Migration

Change export/import/reset to Load/Save and handle null in Load. To migrate older automatic blocks, read the Int32 schema version followed by tagged fields using the original tags and wire types. Preserve missing defaults and remap saved proto IDs once. For example, an integer tagged counter is read with reader.ReadBlocks(SaveField.Read("counter", r => counter = r.ReadInt32())).

- Autosaves rotate matching `.dspcore` files for `_autosave_0`, `_autosave_1`, `_autosave_2`, and `_autosave_3`.
- Deleting a vanilla save deletes the matching `.dspcore` file.
- The game and sidecar are staged before replacing the slot. A handler export failure cancels the save. A file replacement or rotation failure triggers rollback and returns failure. This cannot guarantee recovery from a crash between file operations. A locked sidecar, malformed header, overlapping blocks or invalid ranges block loading before callbacks, even with a valid game footer. A missing sidecar remains valid.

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

## Capability: Import Missing Blocks From A Legacy DSPModSave File

This is a strict opt-in: it only applies to handlers that pass `DspModSaveImport` explicitly.

```csharp
mod.Save.Register(
    load: reader => counter = reader?.ReadInt32() ?? 0,
    save: writer => writer.Write(counter),
    configure: options =>
    {
        options.LegacyDspModSaveImport = new DspModSaveImport(reader => counter = reader.ReadInt32())
        {
            FileKey = "com.example.old-mod-guid"
        };
    });
```

For entity migrations, set `BeforeGameImport` to inspect the selected legacy block before vanilla imports entities. The regular callback reads the same bytes from the start. A failed inspection usually skips only that block. If the mod that registered the save handler declared legacy ID rules, an inspection exception blocks the load even before activation. DSPCore checks the registered `modGuid` regardless of the legacy `FileKey` or inspection order.

- The `.moddsv` file with the same save name is read only when the current `.dspcore` file has no block for that `modGuid`; native data always wins when it exists.
- New games never read the legacy file; after a successful fallback import, the next save writes the data into `.dspcore` and the legacy file stops participating.
- Multiplayer clients decide from local files only: without a local `.moddsv` nothing changes, and DSPCore never asks the host for that file.

Isolation and limits:

- Invalid headers, unsupported versions, duplicate keys or more than 4096 entries invalidate the directory. Invalid ranges skip only the affected block. A damaged native directory disables legacy import.
- One block is limited to 8 MB by default, adjustable through `MaxBlockBytes`, capped at 64 MB; larger blocks only skip that mod with a warning.
- The legacy key defaults to the registered mod GUID; mods that changed their GUID set the old key through `FileKey`.

## Identity checks before loading

DSPCore reads the `.dsv` footer first and falls back to `.dspcore` (including v1) when absent. A recognized but corrupt footer, missing identities or incompatible model spans or bindings stop loading before `GameData.Import`. This check covers every entry, including unused historical keys in v1. Use the kind, owner, key and saved ID in the log to restore the required mods. If game import methods no longer match the supported layout, DSPCore blocks loads that require conversion.

When all identities resolve, DSPCore translates references before database lookups and inventory checks, then rebuilds statistical indices. A crafting counter that could also encode a collection counter keeps its original key and generates a diagnostic. Saving again records the local IDs.

### Translating IDs in private data

Use ProtoIds.CurrentRemap inside Load or subscribe to mod.Save.OnProtoIdsRemapped. Map each saved ID once. Use MapEncodedSignal for encoded signals.

1. For legacy formats without snapshots, declare rules in the data phase. Verify the format in `DspModSaveImport.BeforeGameImport` or `Lifecycle.OnBeforeLoad` before calling `mod.Save.ActivateLegacyProtoIds(migration)`. The rules expire after this load. Without a snapshot or activated rules, the game uses the original IDs.
2. If a callback activates rules and then throws, DSPCore blocks the load before vanilla import. This includes repeated activation of the same rules. `OnBeforeLoad` has no registered owner GUID, so apart from explicit rejection, only that callback's own activation makes its exception block the load.

## Examples

- `Examples/SaveHandler.md`
- `Examples/SaveHandlerExample.cs`
- `Examples/SaveBlocks.md`
- `Examples/SaveBlocksExample.cs`
