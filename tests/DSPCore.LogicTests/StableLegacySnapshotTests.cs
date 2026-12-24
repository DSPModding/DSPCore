using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void StableLegacyRulesAndSnapshots()
    {
        Equal(0, ProtoIds.GetLegacyIds().Count, "no legacy rules at start");
        var early = ProtoIds.GetLegacyIds();
        StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(ProtoKind.Item, "mod.a", "ore", 8061, "v1"));
        Equal(1, ProtoIds.GetLegacyIds().Count, "declared legacy rule visible");
        Equal(0, early.Count, "earlier legacy view remains an immutable snapshot");
        Reject<NotSupportedException>(() => ((IList<LegacyProtoId>)early).Clear());

        StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(ProtoKind.Item, "mod.a", "ore", 8061, "v1"));
        Equal(1, ProtoIds.GetLegacyIds().Count, "exact duplicate rule is idempotent");
        Reject<InvalidOperationException>(() => StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(ProtoKind.Item, "mod.a", "ore", 8062, "v1")));
        Equal(1, ProtoIds.GetLegacyIds().Count, "conflicting saved id adds no rule");
        Equal(8061, ProtoIds.GetLegacyIds().Single().SavedId, "existing saved id retained");
        Reject<InvalidOperationException>(() => StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(ProtoKind.Item, "mod.a", "other", 8061, "v1")));
        Equal(1, ProtoIds.GetLegacyIds().Count, "ambiguous source mapping adds no rule");

        var limits = new (ProtoKind Kind, int Max)[]
        {
            (ProtoKind.Item, 11999), (ProtoKind.Recipe, 11999), (ProtoKind.Tech, 11999),
            (ProtoKind.Tutorial, 11999), (ProtoKind.Signal, 999), (ProtoKind.Model, 2047)
        };
        foreach (var (kind, max) in limits)
        {
            Equal(1 + Array.IndexOf(limits, (kind, max)), ProtoIds.GetLegacyIds().Count, "legacy rules before " + kind);
            string key = "max-" + kind;
            StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(kind, "mod.a", key, max, "bounds"));
            Equal(2 + Array.IndexOf(limits, (kind, max)), ProtoIds.GetLegacyIds().Count, "upper bound accepted for " + kind);
            Reject<ArgumentOutOfRangeException>(() => StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(kind, "mod.a", key + "-over", max + 1, "bounds")));
            Reject<ArgumentOutOfRangeException>(() => StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(kind, "mod.a", key + "-zero", 0, "bounds")));
            Reject<ArgumentOutOfRangeException>(() => StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(kind, "mod.a", key + "-negative", -1, "bounds")));
            Equal(2 + Array.IndexOf(limits, (kind, max)), ProtoIds.GetLegacyIds().Count, "rejected bounds add no rule for " + kind);
        }
        Reject<ArgumentOutOfRangeException>(() => StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(ProtoKind.Unknown, "mod.a", "unknown", 1, "bounds")));
        Equal(7, ProtoIds.GetLegacyIds().Count, "unknown proto kind adds no rule");

        var frozen = ProtoIds.GetLegacyIds();
        int beforeConcurrent = ProtoIds.GetLegacyIds().Count;
        Parallel.For(0, 64, i =>
        {
            StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(ProtoKind.Item, "mod.b", "parallel-" + i, 2000 + i, "batch"));
            True(ProtoIds.GetLegacyIds().Count >= beforeConcurrent, "snapshot remains readable during concurrent declarations");
        });
        var after = ProtoIds.GetLegacyIds();
        Equal(beforeConcurrent, frozen.Count, "concurrent declarations cannot mutate an already published view");
        foreach (int i in Enumerable.Range(0, 64))
            Equal(2000 + i, after.Single(e => e.OwnerModGuid == "mod.b" && e.StableKey == "parallel-" + i).SavedId, "each concurrent owner key retains its own ID");
        Equal(beforeConcurrent + 64, after.Count, "concurrent legacy declarations all preserved");
        Equal(after.Count, after.Select(e => (e.Kind, e.OwnerModGuid, e.StableKey, e.Migration, e.ItemKey)).Distinct().Count(), "concurrent legacy rules unique");
    }

    private static void CrossModuleLegacyRemap()
    {
        DspCore.ProtoRegistration.Data("mod.a", data =>
        {
            data.RegisterItem(new ProtoStableId("ore", 9100), new ItemProto());
            data.RegisterLegacyId(ProtoKind.Item, "ore", 8061, "v1");
        });
        DspCore.ProtoRegistration.Data("mod.b", data =>
        {
            data.RegisterItem(new ProtoStableId("ore", 9200), new ItemProto());
            data.RegisterLegacyId(ProtoKind.Item, "ore", 8062, "v1");
        });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        Equal(0, DspCore.Errors.Reports.Count, "cross-mod legacy declarations accepted");
        Equal(2, ProtoIds.GetSnapshot().Entries.Count, "both modules active");
        Equal(2, ProtoIds.GetLegacyIds().Count, "both legacy rules stored");

        var a = DspCore.Bind("mod.a", ModKind.Standard);
        ProtoIdRemapPlanner.Start();
        try
        {
            a.Save.ActivateLegacyProtoIds("v1");
            var singleOwner = ProtoIdRemapPlanner.Finish(null)!;
            Equal((9100, 8062), (singleOwner.MapItem(8061), singleOwner.MapItem(8062)), "shared migration name does not activate another owner");
        }
        finally { ProtoIdLoadContext.Clear(); }
        ProtoIdRemapPlanner.Start();
        try
        {
            a.Save.ActivateLegacyProtoIds("v1");
            DspCore.Bind("mod.b", ModKind.Standard).Save.ActivateLegacyProtoIds("v1");
            var map = ProtoIdRemapPlanner.Finish(null)!;
            Equal(9100, map.MapItem(8061), "mod.a legacy id remapped");
            Equal(9200, map.MapItem(8062), "mod.b legacy id remapped");
            Equal(8063, map.MapItem(8063), "unmanaged legacy id preserved");
            Equal(2, map.Saved.Entries.Count, "both legacy identities projected");
            True(map.Saved.Entries.Any(e => e.OwnerModGuid == "mod.a" && e.StableKey == "ore" && e.RuntimeId == 8061), "mod.a source identity retained");
            True(map.Saved.Entries.Any(e => e.OwnerModGuid == "mod.b" && e.StableKey == "ore" && e.RuntimeId == 8062), "mod.b source identity retained");
        }
        finally
        {
            ProtoIdLoadContext.Clear();
        }
    }

    private static void ProtoSnapshotNullValidation()
    {
        ProtoIdEntry[] entries =
        [
            new(ProtoKind.Item, "m", "a", 9001),
            new(ProtoKind.Model, "m", "tower", 1000, 2, "tower/path")
        ];
        var snapshot = new ProtoIdSnapshot(entries);
        var digest = snapshot.Digest;
        entries[0] = new ProtoIdEntry(ProtoKind.Item, "m", "replacement", 9100);
        Equal(9001, snapshot.Entries.Single(e => e.Kind == ProtoKind.Item).RuntimeId, "caller can reuse its staging buffer");
        Reject<ArgumentNullException>(() => new ProtoIdSnapshot(null!));
        Reject<InvalidDataException>(() => new ProtoIdSnapshot([entries[0], null!]));
        Reject<InvalidDataException>(() => new ProtoIdSnapshot(Enumerable.Repeat<ProtoIdEntry>(null!, 1)));
        Reject<ArgumentNullException>(() => snapshot.Write(null!));
        Reject<ArgumentNullException>(() => ProtoIdSnapshot.Read(null!));
        Reject<ArgumentNullException>(() => snapshot.Compare(null!));
        Reject<ArgumentNullException>(() => ProtoIds.GetSnapshot().Compare(null!));
        Reject<ArgumentNullException>(() => ProtoIds.Resolve(null!));
        Reject<ArgumentNullException>(() => new ProtoIdRemapTable(null!, snapshot));
        Reject<ArgumentNullException>(() => new ProtoIdRemapTable(snapshot, null!));
        Equal(digest, snapshot.Digest, "rejected snapshot writes do not mutate source");
        Equal(2, snapshot.Entries.Count, "snapshot entries remain intact");
        using var stream = new MemoryStream();
        snapshot.Write(new BinaryWriter(stream));
        stream.Position = 0;
        True(snapshot.Compare(ProtoIdSnapshot.Read(new BinaryReader(stream))).Matches, "snapshot still round-trips after rejected calls");
        var identity = new ProtoIdRemapTable(snapshot, snapshot);
        Equal(9001, identity.MapItem(9001), "identity mapping item");
        Equal(1001, identity.MapModel(1001), "identity mapping variant");
        Equal(0, ProtoIds.GetSnapshot().Entries.Count, "rejected calls did not publish active identities");
        Equal(0, ProtoIds.GetLegacyIds().Count, "rejected calls did not register legacy rules");
    }
}
