using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static byte[] BlueprintParameterTail(BlueprintData data)
    {
        using var stream = new MemoryStream();
        BlueprintIdentityPatches.Export(data, new BinaryWriter(stream));
        return stream.ToArray();
    }

    private static void BlueprintParameterDetachDefaults()
    {
        var block = new BuildingParameterBlock("mod.detach", [1, 2]);
        var onlyTags = BuildingParameterRuntime.AppendBlocks(Array.Empty<int>(), [block]);
        var tagSource = (int[])onlyTags.Clone();
        var tagOriginal = tagSource;
        var detached = BuildingParameterRuntime.DetachBlocks(ref tagSource);
        True(ReferenceEquals(detached, tagOriginal), "detach returns the original tagged array");
        True(tagSource == null, "tag-only source detaches to null for vanilla default branches");

        var parameters = new BuildingParameters { type = BuildingType.BattleBase, parameters = (int[])onlyTags.Clone() };
        var originalClipboard = parameters.parameters;
        BuildingParameterRuntimePatches.BeforeToParamsArray(ref parameters, out var interrupted);
        BuildingParameterRuntimePatches.RestoreAfterFailure(ref parameters, interrupted, new IOException("vanilla export failed"));
        True(ReferenceEquals(originalClipboard, parameters.parameters), "failed export restores clipboard before retry");
        BuildingParameterRuntimePatches.BeforeToParamsArray(ref parameters, out var saved);
        True(parameters.parameters == null, "ToParamsArray exposes null to vanilla BattleBase defaults");
        True(saved != null && saved.Length == onlyTags.Length, "ToParamsArray saves the tagged source");
        var raw = new[] { 5, 6, 7, 8 };
        var count = raw.Length;
        BuildingParameterRuntimePatches.ToParamsArray(ref parameters, ref raw, ref count, saved);
        SequenceEqual(new[] { 5, 6, 7, 8 }, raw.Take(4).ToArray(), "vanilla default prefix preserved");
        Equal(4 + onlyTags.Length, count, "tagged blocks appended after vanilla defaults");
        True(ReferenceEquals(parameters.parameters, saved), "ToParamsArray restores the clipboard");
        SequenceEqual(new[] { 1, 2 }, BuildingParameterRuntime.ReadBlocks(raw)[0].Data, "detached block data round trips");

        var input = (int[])onlyTags.Clone();
        BuildingParameterRuntimePatches.BeforeFromParamsArray(ref input, out var previous);
        True(input == null, "FromParamsArray exposes null to vanilla Marker defaults");
        var parsed = new BuildingParameters { type = BuildingType.Marker };
        BuildingParameterRuntimePatches.FromParamsArray(ref parsed, previous);
        var restored = BuildingParameterRuntime.ReadBlocks(parsed.parameters);
        Equal(1, restored.Count, "Marker defaults receive the preserved block");
        SequenceEqual(new[] { 1, 2 }, restored[0].Data, "Marker block payload preserved");

        var prefixed = BuildingParameterRuntime.AppendBlocks(new[] { 11, 12 }, [block]);
        var prefixedSource = (int[])prefixed.Clone();
        var prefixedOriginal = prefixedSource;
        var returned = BuildingParameterRuntime.DetachBlocks(ref prefixedSource);
        True(ReferenceEquals(returned, prefixedOriginal), "prefixed detach returns the original tagged array");
        SequenceEqual(new[] { 11, 12 }, prefixedSource, "prefixed detach copies only vanilla parameters");
        Equal(0, BuildingParameterRuntime.ReadBlocks(prefixedSource).Count, "detached vanilla prefix has no blocks");
        prefixedSource[0] = 27;
        SequenceEqual(prefixed, prefixedOriginal, "vanilla prefix edits cannot change the tagged clipboard");

        int[] nullSource = null!;
        True(BuildingParameterRuntime.DetachBlocks(ref nullSource) == null && nullSource == null, "null parameters stay null");
        var empty = Array.Empty<int>();
        True(BuildingParameterRuntime.DetachBlocks(ref empty) == null && empty.Length == 0, "empty parameters stay empty");
    }

    private static void BlueprintParameterMinerReusedBuffer()
    {
        var block = new BuildingParameterBlock("mod.miner", [41, 42]);
        var tagged = BuildingParameterRuntime.AppendBlocks(Array.Empty<int>(), [block]);
        var parameters = new BuildingParameters { type = BuildingType.Miner, parameters = tagged };
        BuildingParameterRuntimePatches.BeforeToParamsArray(ref parameters, out var saved);
        True(parameters.parameters == null, "tag-only miner exposes null to vanilla early return");

        var raw = new int[12];
        for (var i = 0; i < raw.Length; i++) raw[i] = 777;
        var count = raw.Length; // Vanilla Miner returns without resetting _paramCount.
        BuildingParameterRuntimePatches.ToParamsArray(ref parameters, ref raw, ref count, saved);
        SequenceEqual(tagged, raw, "stale miner buffer zeros are not prepended before blocks");
        Equal(tagged.Length, count, "miner count starts at zero");
        SequenceEqual(new[] { 41, 42 }, BuildingParameterRuntime.ReadBlocks(raw)[0].Data, "miner block payload preserved");
        True(ReferenceEquals(parameters.parameters, tagged), "miner clipboard restored");

        var beltTagged = BuildingParameterRuntime.AppendBlocks(new[] { 3, 4 }, [block]);
        var belt = new BuildingParameters { type = BuildingType.Belt, parameters = (int[])beltTagged.Clone() };
        BuildingParameterRuntimePatches.BeforeToParamsArray(ref belt, out var beltSaved);
        var beltRaw = new[] { 3, 4, 777, 777 };
        var beltCount = 2;
        BuildingParameterRuntimePatches.ToParamsArray(ref belt, ref beltRaw, ref beltCount, beltSaved);
        SequenceEqual(new[] { 3, 4 }, beltRaw.Take(2).ToArray(), "non-miner keeps vanilla prefix");
        Equal(beltTagged.Length, beltCount, "non-miner appends after vanilla prefix");
        SequenceEqual(beltTagged, beltRaw.Take(beltCount), "only the live prefix can precede a block in a reused buffer");
    }

    private static void BlueprintParameterDescriptorFailureIsolation()
    {
        DspCore.Blueprints.Register(new BuildingParameterDescriptor("mod.a", "mod.a", (_, _) => null, (_, _, _) => { })
        {
            RemapIds = (p, map) => p[0] = map(ProtoKind.Item, p[0])
        });
        DspCore.Blueprints.Register(new BuildingParameterDescriptor("mod.b", "mod.b", (_, _) => null, (_, _, _) => { })
        {
            RemapIds = (p, _) =>
            {
                p[0] = 123;
                throw new InvalidOperationException("mod.b remap failed");
            }
        });
        DspCore.Blueprints.Register(new BuildingParameterDescriptor("mod.c", "mod.c", (_, _) => null, (_, _, _) => { })
        {
            RemapIds = (p, map) => p[0] = map(ProtoKind.Tech, p[0])
        });

        var entries = new[]
        {
            new ProtoIdEntry(ProtoKind.Item, "mod", "a", 9001),
            new ProtoIdEntry(ProtoKind.Tech, "mod", "t", 9111)
        };
        var active = new ProtoIdSnapshot(entries);
        var shifted = new ProtoIdSnapshot(entries.Select(e => e with { RuntimeId = e.RuntimeId + 1 }));
        var blocks = new[]
        {
            new BuildingParameterBlock("mod.a", [9001]),
            new BuildingParameterBlock("mod.b", [9001]),
            new BuildingParameterBlock("mod.c", [9111])
        };
        var tagged = BuildingParameterRuntime.AppendBlocks(new[] { 7 }, blocks);
        var source = new BlueprintData
        {
            buildings =
            [
                new BlueprintBuilding
                {
                    index = 0,
                    itemId = 2001,
                    modelIndex = 35,
                    parameters = (int[])tagged.Clone()
                },
                new BlueprintBuilding { index = 1, itemId = 9001, modelIndex = 35, parameters = [7] }
            ]
        };

        source.buildings[0].outputObj = source.buildings[1];
        source.buildings[1].inputObj = source.buildings[0];
        var body = BlueprintIdentity.Project(source, active);
        Equal(1, DspCore.Errors.Reports.Count, "failing remap reported once during sharing");
        True(DspCore.Errors.Reports[0].Message.Contains("mod.b remap failed"), "failing descriptor reported");
        Equal(1, body.buildings.Length, "only the vanilla belt remains visible without the mod");
        True(body.buildings[0].outputObj == null, "projected belt cannot point into an omitted building");
        SequenceEqual(new[] { 7 }, body.buildings[0].parameters, "projected body keeps vanilla parameters");
        var tail = BlueprintParameterTail(body);
        True(tail.Length > 0, "share tail is still produced");

        BlueprintIdentity.Restore(body, new BinaryReader(new MemoryStream(tail)), saved => new(saved, shifted));
        Equal(2, DspCore.Errors.Reports.Count, "failing remap reported once during import");
        Equal(2, body.buildings.Length, "one failed private block does not discard a managed building");
        Equal(9002, (int)body.buildings[1].itemId, "omitted building restored with its current item");
        True(body.buildings[0].outputObj == body.buildings[1] && body.buildings[1].inputObj == body.buildings[0], "restored graph reconnects both directions");
        var restored = BuildingParameterRuntime.ReadBlocks(body.buildings[0].parameters);
        Equal(3, restored.Count, "all blocks survive failing import");
        SequenceEqual(new[] { 7 }, body.buildings[0].parameters.Take(1).ToArray(), "restored vanilla prefix");
        SequenceEqual(new[] { 9002 }, restored.Single(b => b.BlockId == "mod.a").Data, "other mod block remapped on import");
        SequenceEqual(new[] { 9001 }, restored.Single(b => b.BlockId == "mod.b").Data, "failing block keeps original data");
        SequenceEqual(new[] { 9112 }, restored.Single(b => b.BlockId == "mod.c").Data, "remaining mod block remapped on import");
        True(source.buildings[0].parameters.SequenceEqual(tagged), "source blueprint remains untouched");
    }

    private static void BlueprintParameterPrebuildCopyMerge()
    {
        var copiedIds = new List<int>();
        DspCore.Blueprints.Register(new BuildingParameterDescriptor(
            "mod.a",
            "mod.a",
            (_, objectId) =>
            {
                copiedIds.Add(objectId);
                return new BuildingParameterBlock("mod.a", [objectId, 2]);
            },
            (_, _, _) => { }));
        DspCore.Blueprints.Register(new BuildingParameterDescriptor("mod.b", "mod.b", (_, _) => null, (_, _, _) => { }));

        var prebuild = BuildingParameterRuntime.AppendBlocks(new[] { 11, 12 }, new[]
        {
            new BuildingParameterBlock("mod.a", [1]),
            new BuildingParameterBlock("mod.b", [9, 8]),
            new BuildingParameterBlock("mod.c", [5])
        });
        var copy = new BuildingParameters { parameters = new[] { 11, 12 } };
        BuildingParameterRuntime.PreserveBlocksFromParamsArray(ref copy, prebuild);
        Equal(3, BuildingParameterRuntime.ReadBlocks(copy.parameters).Count, "prebuild copy starts with all blocks");

        BuildingParameterRuntime.AddCopiedBlocks(ref copy, -7, new PlanetFactory());
        Equal(1, copiedIds.Count, "descriptor copy ran for the prebuild");
        Equal(-7, copiedIds[0], "prebuild id passed to descriptor copy");
        var blocks = BuildingParameterRuntime.ReadBlocks(copy.parameters);
        Equal(3, blocks.Count, "updated block merge preserves unregistered and null-copy blocks");
        SequenceEqual(new[] { 11, 12 }, copy.parameters.Take(2).ToArray(), "prebuild vanilla prefix preserved");
        SequenceEqual(new[] { -7, 2 }, blocks.Single(b => b.BlockId == "mod.a").Data, "updated block replaces existing block");
        SequenceEqual(new[] { 9, 8 }, blocks.Single(b => b.BlockId == "mod.b").Data, "null-copy block keeps existing payload");
        SequenceEqual(new[] { 5 }, blocks.Single(b => b.BlockId == "mod.c").Data, "unregistered block kept");
        BuildingParameterRuntime.AddCopiedBlocks(ref copy, -8, new PlanetFactory());
        var updated = BuildingParameterRuntime.ReadBlocks(copy.parameters);
        SequenceEqual(new[] { -7, -8 }, copiedIds, "one copy per target");
        Equal(3, updated.Count, "repeated copy replaces the previous block without duplicates");
        SequenceEqual(new[] { -8, 2 }, updated.Single(b => b.BlockId == "mod.a").Data, "new target wins");
        SequenceEqual(new[] { 1 }, BuildingParameterRuntime.ReadBlocks(prebuild).Single(b => b.BlockId == "mod.a").Data, "copy never changes the source prebuild");
    }

    private static void BlueprintOtherPaste()
    {
        const int tower = 2314;
        var factory = new PlanetFactory { entityPool = new EntityData[4] };
        factory.entityPool[1] = new EntityData { id = 1, protoId = tower };
        factory.entityPool[2] = new EntityData { id = 2, protoId = tower };
        factory.entityPool[3] = new EntityData { id = 3, protoId = 2101 };
        var mod = DspCore.Bind("tower.mod", ModKind.Standard);
        var other = DspCore.Bind("other.mod", ModKind.Standard);
        int checks = 0, writes = 0, applied = 0;
        bool allowed = true;
        mod.RegisterBlueprint("tower", (_, id) => id == 1 ? [42] : null,
            (f, id, data) => { writes++; applied = data[0] + id; }, o =>
            {
                o.CanPaste = (_, _, data) => { checks++; return allowed && data is [42]; };
                o.ApplyPrebuild = (_, _, _) => throw new InvalidOperationException("not a prebuild");
            });
        var copy = new BuildingParameters { type = BuildingType.Other, itemId = tower };
        BuildingParameterRuntime.AddCopiedBlocks(ref copy, 1, factory);
        var tagged = copy.parameters;
        bool Preview(BuildingParameters source, int target = 2)
        {
            bool result = false;
            BuildingParameterRuntimePatches.CanPasteToFactoryObject(source, ref result, target, factory);
            return result;
        }
        bool Paste(BuildingParameters source, int target = 2)
        {
            var original = source.parameters;
            BuildingParameterRuntimePatches.BeforePaste(ref source, target, factory, out var saved);
            bool result = false;
            BuildingParameterRuntimePatches.PasteToFactoryObject(ref source, ref result, target, factory, saved);
            True(ReferenceEquals(original, source.parameters), "clipboard restored for retry");
            return result;
        }
        True(Preview(copy), "registered block authorizes a matching Other tower");
        Equal(0, writes, "preview does not write");
        allowed = false;
        False(Paste(copy), "direct paste rechecks approval after preview");
        allowed = true;
        True(Paste(copy), "blueprint cover can paste without preview");
        Equal(44, applied, "target receives the copied mode");
        string? tip = null;
        BuildingParameterRuntimePatches.CopiedTipText(copy, ref tip);
        Equal("设置已复制", tip, "copy feedback");
        tip = "custom";
        BuildingParameterRuntimePatches.PastedTipText(copy, ref tip);
        Equal("custom", tip, "retain mod feedback");
        tip = null;
        BuildingParameterRuntimePatches.PastedTipText(copy, ref tip);
        Equal("设置已粘贴", tip, "paste feedback");
        Equal(3, checks, "one validation per operation");
        foreach (var target in new[] { -1, 0, 3, 4 })
            False(Preview(copy, target) || Paste(copy, target), "invalid or different item rejected");
        Equal(3, checks, "invalid targets skip validation");
        copy.type = BuildingType.Assembler;
        False(Preview(copy) || Paste(copy), "cannot override vanilla assembler refusal");
        copy.type = BuildingType.Other;
        copy.parameters = [1, 2];
        False(Preview(copy) || Paste(copy), "no tags");
        tip = null;
        BuildingParameterRuntimePatches.CopiedTipText(copy, ref tip);
        BuildingParameterRuntimePatches.PastedTipText(copy, ref tip);
        True(tip == null, "no feedback for untagged Other");
        var peer = new BuildingParameterBlock("peer", [1]);
        copy.parameters = BuildingParameterRuntime.AppendBlocks(null, [peer]);
        False(Preview(copy) || Paste(copy), "unknown tag alone");
        Equal(4, checks, "a direct assembler attempt checks once before vanilla can reject it");
        other.RegisterBlueprint("peer", (_, _) => null, (_, _, _) => writes++);
        False(Preview(copy) || Paste(copy), "a missing validator cannot authorize a paste");
        copy.parameters = BuildingParameterRuntime.AppendBlocks(null, [new("tower", [42]), peer]);
        False(Preview(copy) || Paste(copy), "unchecked blocks cannot ride along");
        other.RegisterBlueprint("peer", (_, _) => null, (_, _, _) => writes++, o => o.CanPaste = (_, _, _) => false);
        False(Preview(copy) || Paste(copy), "one veto blocks the entire operation");
        other.RegisterBlueprint("peer", (_, _) => null, (_, _, _) => writes++, o => o.CanPaste = (_, _, _) => throw new IOException("invalid mode"));
        False(Paste(copy), "validator failure blocks all writes");
        Equal(1, writes, "no partial writes on rejection");
        other.RegisterBlueprint("peer", (_, _) => null, (_, _, _) => writes++, o => o.CanPaste = (_, _, _) => true);
        True(Paste(copy), "both registered blocks approve");
        Equal(3, writes, "one write per approved block");
        other.RegisterBlueprint("peer", (_, _) => null, (_, _, _) => writes++, o => o.CanPaste = (_, _, _) =>
        {
            other.RegisterBlueprint("peer", (_, _) => null, (_, _, _) => writes++);
            return true;
        });
        False(Paste(copy), "replacing a handler during approval invalidates the operation");
        Equal(3, writes, "replacement cannot inherit approval");
        copy.parameters = tagged;
        factory.entityPool[2].id = 0;
        False(Preview(copy) || Paste(copy), "stale target cannot receive settings");
    }

    private static void BlueprintParameterTargetValidation()
    {
        LDB.items.dataArray =
        [
            new ItemProto { ID = 1001, prefabDesc = new PrefabDesc() },
            new ItemProto { ID = 1002, prefabDesc = null }
        ];
        var factory = new PlanetFactory { entityPool = new EntityData[10] };
        factory.entityPool[3] = new EntityData { id = 3, protoId = 1001 };
        factory.entityPool[4] = new EntityData { id = 4, protoId = 1002 };
        factory.entityPool[5] = new EntityData { id = 6, protoId = 1001 };
        factory.entityPool[7] = new EntityData { id = 7, protoId = 1001 };

        int canPasteCalls = 0, pasteCalls = 0, applyCalls = 0;
        DspCore.Blueprints.Register(new BuildingParameterDescriptor(
            "mod.guard",
            "mod.guard",
            (_, _) => new BuildingParameterBlock("mod.guard", [1]),
            (_, _, _) => pasteCalls++,
            canPaste: (_, entityId, _) =>
            {
                canPasteCalls++;
                return entityId == 3;
            },
            applyPrebuild: (_, _, _) => applyCalls++));
        var tagged = BuildingParameterRuntime.AppendBlocks(new[] { 9 }, [new BuildingParameterBlock("mod.guard", [1])]);

        var clipboard = new BuildingParameters { parameters = (int[])tagged.Clone() };
        BuildingParameterRuntimePatches.BeforePaste(ref clipboard, 3, factory, out var refused);
        var vanilla = false;
        BuildingParameterRuntimePatches.PasteToFactoryObject(ref clipboard, ref vanilla, 3, factory, refused);
        Equal(1, canPasteCalls, "validation precedes a vanilla refusal");
        canPasteCalls = 0;
        False(vanilla, "a valid target cannot override vanilla rejection");
        Equal(0, pasteCalls, "failed vanilla action must not apply private settings");
        SequenceEqual(tagged, clipboard.parameters, "failed vanilla action restores clipboard for retry");
        var result = BuildingParameterRuntimePatches.BeforePaste(ref clipboard, 7, factory, out var pasteState);
        BuildingParameterRuntimePatches.PasteToFactoryObject(ref clipboard, ref result, 7, factory, pasteState);
        False(result, "direct paste enforces descriptor CanPaste");
        Equal(0, pasteCalls, "rejected direct paste does not invoke paste");
        Equal(1, canPasteCalls, "rejected direct paste checked descriptor");
        True(clipboard.parameters.SequenceEqual(tagged), "rejected direct paste restores clipboard");

        result = BuildingParameterRuntimePatches.BeforePaste(ref clipboard, 3, factory, out pasteState);
        BuildingParameterRuntimePatches.PasteToFactoryObject(ref clipboard, ref result, 3, factory, pasteState);
        True(result, "valid paste accepted");
        Equal(1, pasteCalls, "valid paste invokes paste once");
        Equal(2, canPasteCalls, "valid paste checked descriptor once");

        foreach (var id in new[] { 9, 5, factory.entityPool.Length, int.MaxValue })
        {
            result = BuildingParameterRuntimePatches.BeforePaste(ref clipboard, id, factory, out pasteState);
            BuildingParameterRuntimePatches.PasteToFactoryObject(ref clipboard, ref result, id, factory, pasteState);
            False(result, $"invalid entity {id} cannot paste");
            Equal(1, pasteCalls, $"invalid entity {id} does not invoke paste");
            Equal(2, canPasteCalls, $"invalid entity {id} does not invoke CanPaste");
            var canResult = true;
            BuildingParameterRuntimePatches.CanPasteToFactoryObject(clipboard, ref canResult, id, factory);
            False(canResult, $"invalid entity {id} cannot pass CanPasteToFactoryObject");
        }

        var canPaste = true;
        BuildingParameterRuntimePatches.CanPasteToFactoryObject(clipboard, ref canPaste, 3, factory);
        True(canPaste, "valid entity passes CanPasteToFactoryObject");
        Equal(3, canPasteCalls, "CanPasteToFactoryObject checks descriptor for valid entity");
        var canReject = true;
        BuildingParameterRuntimePatches.CanPasteToFactoryObject(clipboard, ref canReject, 7, factory);
        False(canReject, "descriptor rejection overrides vanilla CanPaste result");
        Equal(4, canPasteCalls, "CanPasteToFactoryObject checks descriptor rejection");

        var raw = (int[])tagged.Clone();
        BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 7, ref raw, out var prebuildState);
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(0, prebuildState, factory);
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(-3, prebuildState, factory);
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(9, prebuildState, factory);
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(5, prebuildState, factory);
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(4, prebuildState, factory);
        Equal(0, applyCalls, "invalid or prefabless targets do not apply prebuild");
        BuildingParameterRuntime.ApplyPrebuild(9, tagged, factory);
        BuildingParameterRuntime.ApplyPrebuild(5, tagged, factory);
        BuildingParameterRuntime.ApplyPrebuild(4, tagged, factory);
        Equal(0, applyCalls, "direct prebuild apply validates target and prefab");
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(3, prebuildState, factory);
        Equal(1, applyCalls, "valid built entity applies prebuild once");
        BuildingParameterRuntime.ApplyPrebuild(3, tagged, factory);
        Equal(2, applyCalls, "direct prebuild apply works for valid prefab target");
    }

    private static void BlueprintParameterPrebuildComponentOrdering()
    {
        LDB.items.dataArray =
        [
            new ItemProto { ID = 1001, prefabDesc = new PrefabDesc() },
            new ItemProto { ID = 1002, prefabDesc = null }
        ];
        var factory = new PlanetFactory
        {
            entityPool = new EntityData[11],
            prebuildPool = new PrebuildData[5]
        };
        factory.entityPool[7] = new EntityData { id = 7, protoId = 1001 };
        factory.entityPool[9] = new EntityData { id = 9, protoId = 1002 };

        factory.planet = new PlanetData { id = 35, factory = factory };
        var events = new List<string>();
        var owner = DspCore.Bind("tower", ModKind.Standard);
        owner.RegisterComponent("mode", m => m.ItemId = 1001, (_, _, _, _) => new UpgradeProbe(events));
        var applied = new List<(int EntityId, int[] Data)>();
        DspCore.Blueprints.Register(new BuildingParameterDescriptor(
            "mod.prebuild",
            "mod.prebuild",
            (_, _) => new BuildingParameterBlock("mod.prebuild", [77, 88]),
            (_, _, _) => { },
            applyPrebuild: (target, entityId, block) =>
            {
                events.Add(target.TryGetComponent<UpgradeProbe>(entityId, out _) ? "apply" : "missing");
                applied.Add((entityId, block.Data));
            }));
        DspCore.Blueprints.Register(new BuildingParameterDescriptor(
            "mod.fail",
            "mod.fail",
            (_, _) => null,
            (_, _, _) => { },
            applyPrebuild: (_, _, _) => throw new InvalidOperationException("apply failure")));
        var blocks = new[]
        {
            new BuildingParameterBlock("mod.prebuild", [77, 88]),
            new BuildingParameterBlock("mod.fail", [1])
        };

        var prefix = new int[2050];
        prefix[2048] = 501;
        prefix[2049] = 502;
        var minerTagged = BuildingParameterRuntime.AppendBlocks(prefix, blocks);
        var minerOriginal = (int[])minerTagged.Clone();
        factory.prebuildPool[1] = new PrebuildData { id = 1, parameters = minerOriginal, paramCount = minerOriginal.Length };
        BuildingParameterRuntimePatches.BeforeCreateEntityLogicComponents(factory, 7, 1, out var minerState);
        try
        {
            True(minerState != null, "large miner prebuild detached");
            Equal(2050, factory.prebuildPool[1].paramCount, "miner vanilla count excludes blocks");
            Equal(2050, factory.prebuildPool[1].parameters.Length, "miner vanilla array excludes blocks");
            Equal(502, factory.prebuildPool[1].parameters[2049], "miner vein tail remains in vanilla prefix");
            Equal(0, BuildingParameterRuntime.ReadBlocks(factory.prebuildPool[1].parameters).Count, "miner tail has no DSPCore blocks");
            var detached = factory.prebuildPool[1].parameters;
            BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 7, ref detached, out var applyState);
            True(applyState != null, "prebuild apply reattaches original tagged parameters");
            BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(8, applyState, factory);
            BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(9, applyState, factory);
            Equal(0, applied.Count, "invalid or prefabless construction does not apply prebuild");
            BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(7, applyState, factory);
            Equal(0, applied.Count, "inner application only restores vanilla state");
            var desc = LDB.items.dataArray[0].prefabDesc!;
            EntityLifecycleRuntimePatches.CreateEntityLogicComponents(factory, 7, desc, 1);
            EntityLifecycleRuntimePatches.CreateEntityLogicComponents(factory, 7, desc, 1);
            SequenceEqual(new[] { "add mode 1", "apply" }, events, "blueprint sees the component after OnAdded");
            Equal(1, applied.Count, "large miner applies block once");
            SequenceEqual(new[] { 77, 88 }, applied[0].Data, "large miner block payload");
            Equal(1, DspCore.Errors.Reports.Count, "failing prebuild callback reported once");
        }
        finally
        {
            BuildingParameterRuntimePatches.RestoreCreateEntityLogicComponents(factory, minerState);
        }
        True(ReferenceEquals(minerOriginal, factory.prebuildPool[1].parameters), "miner prebuild parameters restored");
        Equal(minerOriginal.Length, factory.prebuildPool[1].paramCount, "miner prebuild count restored");

        var inserterTagged = BuildingParameterRuntime.AppendBlocks(new[] { 2 }, blocks);
        var inserterOriginal = (int[])inserterTagged.Clone();
        factory.prebuildPool[2] = new PrebuildData { id = 2, parameters = inserterOriginal, paramCount = inserterOriginal.Length };
        BuildingParameterRuntimePatches.BeforeCreateEntityLogicComponents(factory, 7, 2, out var inserterState);
        try
        {
            Equal(1, factory.prebuildPool[2].paramCount, "inserter duration count excludes blocks");
            Equal(2, factory.prebuildPool[2].parameters[0], "inserter duration preserved");
            var inserterDetached = factory.prebuildPool[2].parameters;
            BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 7, ref inserterDetached, out var inserterApplyState);
            BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(7, inserterApplyState, factory);
            EntityLifecycleRuntimePatches.CreateEntityLogicComponents(factory, 7, LDB.items.dataArray[0].prefabDesc!, 2);
            Equal(2, applied.Count, "inserter applies block once");
            SequenceEqual(new[] { 77, 88 }, applied[1].Data, "inserter block payload");
        }
        finally
        {
            BuildingParameterRuntimePatches.RestoreCreateEntityLogicComponents(factory, inserterState);
        }
        True(ReferenceEquals(inserterOriginal, factory.prebuildPool[2].parameters), "inserter parameters restored");

        var geothermalTagged = BuildingParameterRuntime.AppendBlocks(Array.Empty<int>(), blocks);
        var geothermalOriginal = (int[])geothermalTagged.Clone();
        factory.prebuildPool[3] = new PrebuildData { id = 3, parameters = geothermalOriginal, paramCount = geothermalOriginal.Length };
        BuildingParameterRuntimePatches.BeforeCreateEntityLogicComponents(factory, 7, 3, out var geothermalState);
        try
        {
            Equal(0, factory.prebuildPool[3].paramCount, "geothermal prebuild count excludes blocks");
            True(factory.prebuildPool[3].parameters == null, "geothermal tag-only prebuild exposes null parameters");
            int[] unrelated = null!;
            BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 8, ref unrelated, out var unrelatedState);
            True(unrelatedState == null, "nested plain application does not steal pending tag-only data");
            var geothermalDetached = factory.prebuildPool[3].parameters;
            BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 7, ref geothermalDetached, out var geothermalApplyState);
            BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(7, geothermalApplyState, factory);
            EntityLifecycleRuntimePatches.CreateEntityLogicComponents(factory, 7, LDB.items.dataArray[0].prefabDesc!, 3);
            Equal(3, applied.Count, "geothermal applies block once");
        }
        finally
        {
            BuildingParameterRuntimePatches.RestoreCreateEntityLogicComponents(factory, geothermalState);
        }
        True(ReferenceEquals(geothermalOriginal, factory.prebuildPool[3].parameters), "geothermal parameters restored");

        var oldFormat = BuildingParameterRuntime.AppendBlocks(new[] { 1, 1, 1 }, blocks);
        factory.prebuildPool[2] = new PrebuildData { id = 2, parameters = oldFormat, paramCount = oldFormat.Length };
        BuildingParameterRuntimePatches.BeforeCreateEntityLogicComponents(factory, 7, 2, out var convertedState);
        var duration = new[] { 3 };
        try
        {
            factory.prebuildPool[2].parameters = duration;
            factory.prebuildPool[2].paramCount = 1;
            var converted = duration;
            BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 7, ref converted, out var convertedBlocks);
            True(ReferenceEquals(duration, converted), "vanilla sees the converted inserter duration");
            BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(7, convertedBlocks, factory);
            EntityLifecycleRuntimePatches.CreateEntityLogicComponents(factory, 7, LDB.items.dataArray[0].prefabDesc!, 2);
            Equal(4, applied.Count, "converted inserter still receives its extension block");
            SequenceEqual(new[] { 7, 7, 7, 7 }, applied.Select(a => a.EntityId), "callbacks receive the completed entity, never the prebuild ID");
            Equal(4, DspCore.Errors.Reports.Count, "one failure per construction with no cross-owner suppression");
        }
        finally
        {
            BuildingParameterRuntimePatches.RestoreCreateEntityLogicComponents(factory, convertedState);
        }
        True(ReferenceEquals(duration, factory.prebuildPool[2].parameters), "cleanup preserves the vanilla replacement");
        // Simulate a vanilla exception after applying parameters. Only the finalizer runs.
        BuildingParameterRuntimePatches.BeforeCreateEntityLogicComponents(factory, 7, 1, out var failed);
        var aborted = factory.prebuildPool[1].parameters;
        BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 7, ref aborted, out var pending);
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(7, pending, factory);
        BuildingParameterRuntimePatches.RestoreCreateEntityLogicComponents(factory, failed);
        EntityLifecycleRuntimePatches.CreateEntityLogicComponents(factory, 7, LDB.items.dataArray[0].prefabDesc!, 1);
        Equal(4, applied.Count, "aborted construction cannot leak into a reused prebuild slot");
        // An author callback can remove the target and reuse its exact entity ID and proto.
        EntityLifecycleRuntime.RemoveComponents(factory, 7);
        owner.RegisterComponent("replace", m => m.ItemId = 1001, (target, id, _, _) =>
        {
            EntityLifecycleRuntime.RemoveComponents(target, id);
            return new UpgradeProbe(events);
        });
        BuildingParameterRuntimePatches.BeforeCreateEntityLogicComponents(factory, 7, 1, out var replaced);
        try
        {
            var current = factory.prebuildPool[1].parameters;
            BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 7, ref current, out var payload);
            BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(7, payload, factory);
            EntityLifecycleRuntimePatches.CreateEntityLogicComponents(factory, 7, LDB.items.dataArray[0].prefabDesc!, 1);
            Equal(4, applied.Count, "reentrant removal invalidates old blueprint even when slot fields match");
        }
        finally
        {
            BuildingParameterRuntimePatches.RestoreCreateEntityLogicComponents(factory, replaced);
        }
        var plain = new[] { 3 };
        factory.prebuildPool[4] = new PrebuildData { id = 4, parameters = plain, paramCount = 1 };
        BuildingParameterRuntimePatches.BeforeCreateEntityLogicComponents(factory, 7, 4, out var plainState);
        True(plainState == null && ReferenceEquals(plain, factory.prebuildPool[4].parameters), "plain prebuild is untouched");
        Equal(4, applied.Count, "plain prebuild does not apply blocks");
    }
}
