# Stellar megastructures

Each star has one structure type. DSPCore supplies selection, validation, receiver routing, persistence and multiplayer synchronization. See the [research hub example](Examples/ResearchHubExample.cs).

## Registration and migration

Bind the mod in the plugin's `Awake`. When a data phase allocates your items, register the structure after resolving those IDs.

```csharp
var mod = DspCore.Bind(this);
var hub = mod.CreateMegaStructure("hub", "hub.name")
    .Description("hub.desc").Icon(6006).Order(10)
    .MaxPerGalaxy(1).RequireEmptySphere()
    .Rockets(1503).Sails(1501)
    .AllowPowerMode(false).AddReceiverProduct(6006, 1200000000L)
    .Register();
```

`mod.CreateMegaStructure` starts a draft with a nonempty local key and display name key. The context supplies the owner. `Register()` publishes and returns a read-only `MegaStructureDescriptor` snapshot. Later, use `mod.RequestMegaStructureAssignment(star.index, hub.Key)` to select it. Editing the draft leaves the registered snapshot intact. The last call for each setting or callback wins. `AddReceiverProduct` appends in declaration order. The editor translates the display name and `.Description(key)`, prefers `.Icon(path)` over the fallback `.Icon(itemId)`, and sorts by ascending `.Order(value)` and then stable key.

The vanilla key is `dsp:dyson_sphere` with legacy ID 0. Use `.LegacyTypeId(id)` only for migration, with a positive ID. Reusing a key or legacy ID throws an argument exception. Once the galaxy exists, pass an array decoded by your legacy save reader to `mod.ImportLegacyMegaStructureTypes`. It uses zero-based `star.index`, skips unknown numbers and ignores entries outside the galaxy. Offline and host imports use load semantics without individual broadcasts. Clients use the host snapshot.

## Assignment and lifecycle

Subscribe globally with `mod.OnMegaStructureAssigned(callback)`, `OnMegaStructureRemoved`, `OnMegaStructureBeforeGameTick`, `OnMegaStructureGameTick`, `OnMegaStructureGalaxyTick` or `OnMegaStructureReset`. Each method returns an independent `IDisposable` to dispose on unload. To observe one type, set the corresponding callback on its builder.

Use `mod.RequestMegaStructureAssignment` for player actions. It runs immediately offline. On a client, `Allowed` reports dispatch and the host broadcast confirms the change. `mod.AssignMegaStructure` runs on the host or offline. Repeating an assignment leaves callbacks untouched. By default the sphere must have no nodes, except in sandbox. `.AllowedStars(...)`, `.MaxPerGalaxy(limit)` (zero for unlimited) and `.CanAssign(star => ...)` restrict placement. Omitting the star filter allows all types. Passing an empty array allows none. Use `force` to restore validated data.

Use `MegaStructures.GetAssigned(star.index)` to read the assignment with vanilla fallback. `MegaStructures.TryGetAssigned` detects invalid indices and missing types. `MegaStructures.GetAssignedKey` preserves unavailable keys. `MegaStructures.GetAll` returns a read-only snapshot of every type. `MegaStructures.GetStarsWith` returns a read-only snapshot of the star indices using a key. Query again after assignments, imports, resets or network updates. Use `MegaStructures.HasStarsWith` in per-frame or periodic code to test whether a key is in use without allocating. It reads the cached snapshot when valid. Iterate snapshots with an index-based `for` loop because `foreach` over `IReadOnlyList<int>` boxes the enumerator. The first assignment sizes a flat table to the current galaxy. Removal precedes assignment. Release per-star state in `OnReset`. `.OnRemoved` runs before `.OnAssigned`, `.OnBeforeGameTick` runs before power calculation and `.OnGameTick` follows the sphere update. `OnGalaxyTick` runs once per registered type per tick. Keep simulation callbacks allocation-free and away from Unity UI. DSPCore reports a failed type or subscriber callback under its owner and continues with the others. Query a new read-only star snapshot after changes. Destroying the current game clears the editor, receiver and starmap panel references.

## Preset construction, rendering and optional editor entry

Call `.BuildPreset(sphere => ...)` before registration to let players select a type and submit a vanilla construction plan without drawing it. See the [two-node preset](Examples/FramePreset.md). Offline or on the host, DSPCore calls it once after validation and before removing the old assignment. It receives the target `DysonSphere`. Queries still return the previous type. Check orbit radius, positions, unlocks and prototype IDs for the star before adding layers, nodes, frames and shells. `.Rockets(...)` and `.Sails(...)` use the supply rules below. The game manages construction progress, rocket consumption and sail absorption.

Presets require zero nodes even in sandbox, with `force` or with `.RequireEmptySphere(false)`. Nested assignments during construction are rejected. Throw on failure to keep the previous assignment and log the error. DSPCore does not retry automatically. The author must clean up any partial geometry. Success triggers the usual removal and assignment notifications. Reselecting the same key skips construction. Switching away and back starts a new assignment.

Save imports, legacy migration, late registration, join snapshots and live updates restore the key without replaying the preset. Existing saves receive no automatic geometry. Vanilla saves the plan and progress. Multiplayer relies on Nebula for sphere replication, so verify the specific construction calls you use. DSPCore synchronizes the assignment key and receiver state.

`OnDraw` runs after the current sphere's `DrawModel`. Use the mesh tools below, filter by `DysonSphere.renderPlace`, and release resources in `OnRemoved` and `OnReset`. Only descriptors with `OpenEditor` add a type name marked ↗ to the selector. Clicking it invokes your own UI callback.

After each `UIDEPowerDesc.UpdateUI`, `FormatPowerValues` can return `MegaStructurePowerValues` for the upper-right power display. `Value1` through `Value4` correspond to demand, swarm, layers and hive losses. `SupplyRatio` replaces the supply percentage. Include units and leave fields null for vanilla text. Generation, charts and row visibility remain unchanged. Set properties on `MegaStructurePowerLabels` using an object initializer for `Label1`, `Label2`, `Label3`, `Label4`, `CircleLabel` and `ShowLegend4`. Omitted properties keep the vanilla settings. Call `mod.RefreshMegaStructureEditor()` after changing titles.

## Generation, launch items and receivers

Custom structures count shell power by default. `CountSwarmEnergy` affects generation, hive losses and editor readings.

### Silos and ejectors

Pass existing rocket and solar sail item IDs to `.Rockets(...)` and `.Sails(...)`. Both lists default to empty. Each call snapshots the list and throws an argument exception for null lists, duplicates, IDs outside 1 through 11999 or more than six entries per list. This uses the original machines and launch effects without requiring a separate sorter patch.

`mod.RegisterSiloAmmoOverride` and `mod.RegisterEjectorAmmoOverride` receive the sphere, planet ID and entity ID. Rules run in descending priority and ordinal qualified key order. Reusing a local key in the same mod replaces the rule. Next come `.ResolveRocket(...)` and `.ResolveSail(...)`. A valid return requests that item alone. Zero, invalid IDs and exceptions pass to the next choice. Exceptions are logged. Finally the list prefers the current item if listed, otherwise the first entry. `sphere.ResolveSiloAmmo(planetId, entityId, currentItemId)` and `sphere.ResolveEjectorAmmo` query this preference without changing inventory, returning the current item if nothing matches.

When empty, the launcher also requests alternatives in declaration order through the remaining free slots. Third-party demand can reduce the space available. The first delivery locks refills to that item until depletion. A rule change that excludes a loaded stack stops refills until it drains. When rules stop matching, DSPCore restores only items it changed this session and still controls. Ordinary stars without matching overrides keep third-party selections.

### Receivers

`AllowPowerMode` defaults to true. Call `.AddReceiverProduct(itemId, productHeat, allowAutoPile)` for each product. Heat must be positive. Use a static ID from 1 through 11999. Use `.AddReceiverProduct(resolveItemId, productHeat)` for a dynamic ID. Both overloads default to single-layer output. Incompatible modes request no power. `AllowAutoPile` limits belt output to available units, station piling level and four layers. The panel uses `mod.RequestReceiverProduct(planetId, generatorId, itemId)`. Generator zero selects the entire planet and item zero selects direct power. Switching one receiver offline or locally as host returns whole products to your inventory first. Excess stays in the original receiver until you retry. Bulk changes, remote requests and blueprint pastes skip receivers that still hold whole products. A remote request never pays the host. Clients apply host-confirmed mode changes by clearing the old local stock without a second refund. Repeated updates for the same mode preserve new output. Copy, paste and blueprints carry tagged settings and use the currently registered heat on restore.

## Editor, map and saves

`FormatOverview`, `FormatSphereInfo` and `FormatPowerDesc` supply selector text. Call `mod.RefreshMegaStructureEditor()` after telemetry changes. `.OnEditorStarChanged` reports the star and panel visibility. Supply unique IDs to `mod.RegisterStarmapToggle` and `mod.RegisterStarmapCursorInfo` for independent controls and hover text.

The first registration enables DSPCore save and network bridges. Only non-vanilla assignments occupy a sidecar block. Joining transfers the full table and planet loading synchronizes receiver modes. Once a client session activates, the join snapshot applies first, live state packets received before or while the snapshot is pending replay in arrival order, and later live states apply immediately. When the host rejects an assignment or receiver request it sends a targeted `DSPCore.MegaStructures.state` rejection notice with a reason to the requester, and the client records the latest rejection reason and logs it. Install matching gameplay mods, DSPCore and Nebula on both peers. DSPCore loads the bundled `bridges/DSPCore.NebulaAdapter.bridge` when it detects Nebula.

During join, the client queues up to 1,024 live updates. It drops further packets and warns once. A fresh snapshot then replaces the incomplete queue. Without a fresh snapshot, the client still processes accepted updates, but dropped changes require resynchronization. Switching worlds stops replay of the old snapshot.

## Per-vertex mapping

DSP compresses depth beyond 10,000 metres from the camera. Applying the centre's scale to the whole mesh can push an inner ring through an outer shell because each vertex has a different distance. Subdivide long strips along their length to reduce interpolation error between vertices.

Use `StellarVirtualMapping.ComputeRelativePosition(star, GameMain.localPlanet)` for the double-precision origin. On a planet it applies the inverse planet rotation to the star–planet offset. In space it subtracts the player's universal position. `GetDysonSphere(GameMain.data, star)` uses `star.index` and returns `null` for missing or out-of-range entries. Indexing with the one-based `star.id` would select the next star.

### Option A · Custom shader

Call `StellarVirtualMapping.CreateOversizedBoundsClone(sourceMesh)` once and submit the clone with the real world transform. The enlarged bounds prevent early CPU culling while preserving the shared `PrefabDesc.mesh`. Destroy the clone on teardown. Insert this after vertex animation and world transformation, before projection.

```hlsl
float3 delta = worldPos - _WorldSpaceCameraPos;
float r = length(delta);
if (r > 10000.0)
    worldPos = _WorldSpaceCameraPos + delta * ((log(r * 0.0001) + 1.0) * 10000.0 / r);
o.pos = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
```

### Option B · Existing shader

For a shader without virtual mapping, create one `VirtualMappedMesh` per independently drawn part from a readable mesh. Pass `GameCamera.main.transform.position` and the scaled radius around the origin to `Draw` each frame. A bounding sphere entirely within 10,000 metres uses the static clone. The first far draw creates the dynamic mesh and reusable arrays. `TransformVertices` rotates normals and tangent directions, preserves tangent `w` and produces world vertices for an identity draw. `Draw` submits submesh 0. Use separate instances for different poses in the same frame and call `Dispose()` on teardown.

A shader using `_VertaBuffer` can overwrite CPU positions. To freeze the expanded pose, call `BakeVertaFrame(sourceMesh, buffer, buffer.frameCount - 1)` while `buffer.data` is available. Use `CloneMaterialWithoutVertaAnim` to disable `_ENABLE_ANIM` on a material clone. Frames are zero-based and vertex counts must match. The array overload uses `frameStride` and `vertexSize` to extract positions and available normals and tangents. Colors stay on the mesh. Destroy both the baked mesh and the cloned material when finished. See the [scenario](Examples/StellarVirtualMapping.md) and [code](Examples/StellarVirtualMappingExample.cs).

The virtual mapping API validates its inputs: `TransformVertices` requires non-null source and destination arrays with matching vertex-channel lengths; `NeedsVirtualMapping` requires finite non-negative center distance and bounding radius; `CreateOversizedBoundsClone` requires a finite positive extent whose doubled bounds size does not overflow; `BakeVertaFrame(sourceMesh, ...)` requires a readable source mesh. Invalid input throws `ArgumentNullException`, `ArgumentException`, or `ArgumentOutOfRangeException`.

## Editor events, power-panel label overrides, and cross-mod receiver updates

- Use `mod.OnMegaStructureEditorStarChanged(callback)` for a single notification per editor transition. Dispose the returned handle on unload. `.OnEditorStarChanged(callback)` runs once per registered type.
- Use `.FormatPowerLabels(...)` returning `MegaStructurePowerLabels` to customize the Dyson editor power-desc labels for a structure; DSPCore restores vanilla labels automatically when switching back or closing the editor.
- Use `mod.UpdateReceiverProducts(key, transform)` for cross-mod balance adjustments of a registered structure's receiver products and heat values and query again for a fresh snapshot. Existing snapshots remain unchanged.
