# Stellar megastructures

Each star has one structure type. DSPCore supplies selection, validation, receiver routing, persistence and multiplayer synchronization. See the [research hub example](Examples/ResearchHubExample.cs).

## Registration and migration

In `Awake`, call `MegaStructures.Register(new MegaStructureDescriptor("example.mod:hub", "example.mod", "hub.name"))`. `DspCore.Bind(this).RegisterMegaStructure` qualifies local keys with the mod GUID. The editor translates the name and `DescriptionKey`, prefers `IconPath` over the item `IconId`, and sorts by `Order` and stable key.

The vanilla key is `dsp:dyson_sphere` with legacy ID 0. Duplicate keys and duplicate non-null `LegacyTypeId` values throw. Once the galaxy exists, pass an array decoded by your legacy save reader to `ImportLegacyTypes`. It uses zero-based `star.index`, skips unknown numbers and ignores entries outside the galaxy. The owning mod decodes its old file format.

## Assignment and lifecycle

Use `RequestAssign` for player actions. It runs immediately offline. On a client, `Allowed` reports dispatch and the host broadcast confirms the change. `Assign` runs on the host or offline. Repeating an assignment leaves callbacks untouched. By default the sphere must have no nodes, except in sandbox. `AllowedStarTypes`, `MaxPerGalaxy` (zero for unlimited) and `CanAssign` restrict placement. Use `force` to restore validated data.

`GetAssigned` falls back to vanilla. `TryGetAssigned` detects invalid indices and missing types. `GetAssignedKey` preserves unavailable keys. Use `GetStarsWith` and `GetAll` for occasional enumeration. The first assignment sizes a flat table to the current galaxy. Removal precedes assignment. Release per-star state in `OnReset`. Descriptor hooks and global events expose sphere updates. `OnGalaxyTick` runs once per registered type per tick. Keep simulation callbacks allocation-free and away from Unity UI.

## Generation, launch items and receivers

Custom structures count shell power by default. `CountSwarmEnergy` affects generation, hive losses and editor readings. `RegisterSiloAmmoOverride` and `RegisterEjectorAmmoOverride` run in descending priority and ordinal ID order. Reusing an ID replaces the rule. Callbacks receive the sphere and entity ID. The three-argument overload also supplies the planet ID to distinguish identical entity indices on different planets. Return zero to pass. DSPCore then consults `ResolveRocketItemId` or `ResolveSailItemId` and falls back to the building prefab. Existing stacks drain before switching.

`AllowPowerMode` defaults to true. Each `ReceiverProducts` entry needs a positive `ProductHeat`. Dynamic `ResolveItemId` takes precedence. Incompatible modes request no power. `AllowAutoPile` limits belt output to available units, station piling level and four layers. The panel uses `RequestReceiverProduct(planetId, generatorId, itemId)`. Generator zero selects the entire planet and item zero selects direct power. Empty existing whole products before switching. Copy, paste and blueprints carry tagged settings and use the currently registered heat on restore.

## Editor, map and saves

`FormatOverview`, `FormatSphereInfo` and `FormatPowerDesc` supply selector text. Call `RefreshEditor` after telemetry changes. `OnEditorStarChanged` reports the star and panel visibility. Supply unique IDs to `RegisterStarmapToggle` and `RegisterStarmapCursorInfo` for independent controls and hover text.

The first registration enables DSPCore save and network bridges. Only non-vanilla assignments occupy a sidecar block. Joining transfers the full table and planet loading synchronizes receiver modes. Multiplayer needs matching gameplay mods, Nebula and DSPCore.NebulaAdapter on both ends. Offline play needs no adapter.
