using System;
using System.IO;
using System.Linq;
using BepInEx;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static string MappingPath => Path.Combine(Paths.ConfigPath, "DSPCore", "StableProtoIds.tsv");

    private static void ProtoRegistrationPhases()
    {
        var registry = DspCore.ProtoRegistration;
        int callbacks = 0;
        registry.Data("a", data =>
        {
            callbacks++;
            data.RegisterItem(new ProtoStableId("ore", 9520), new ItemProto());
            var captured = data.Items;
            data.RegisterItem(new ItemProto { ID = 9521 });
            registry.DataUpdates("b", later =>
            {
                var ore = later.GetItem("a:ore")!;
                ore.StackSize = 73;
                Reject<InvalidOperationException>(() => later.RegisterItem(new ItemProto { ID = 9523 }));
                SequenceEqual(new[] { 9520 }, captured.Select(p => p.ID), "captured membership remains fixed");
                Equal(73, captured.Single().StackSize, "captured objects still reflect edits");
                SequenceEqual(new[] { 9520, 9521 }, later.Items.Select(p => p.ID), "fresh view merges LDB and registrations only once");
            });
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
            Reject<InvalidOperationException>(() => registry.Data("late", _ => { }));
        });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        var before = File.ReadAllText(MappingPath);
        var late = new ItemProto { ID = 1 };
        Reject<InvalidOperationException>(() => registry.RegisterItem(late, "late", new ProtoStableId("late", 9522)));
        Reject<InvalidOperationException>(() => registry.Data("late", _ => { }));
        Reject<ArgumentOutOfRangeException>(() => registry.RegisterPhaseAction("a", (CoreDataPhase)99, _ => { }));
        Reject<ArgumentOutOfRangeException>(() => registry.RegisterItem(late, "a", "late", (CoreDataPhase)0));
        Reject<ArgumentNullException>(() => registry.Register(null!, late, "a", CoreDataPhase.DataUpdates));
        Reject<ArgumentNullException>(() => registry.RegisterRecipe(null!, "a", CoreDataPhase.DataUpdates));
        Reject<ArgumentNullException>(() => registry.RegisterItem(late, "a", (ProtoStableId)null!, CoreDataPhase.DataUpdates));
        Equal(1, late.ID, "late proto unchanged");
        Equal(before, File.ReadAllText(MappingPath), "no late mappings");
        Equal(2, registry.GetAll().Count, "no late registrations");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(73, LDB.items.Select(9520)!.StackSize, "cross-mod change survives repeated phase dispatch");
        Equal(1, callbacks, "once despite reentry");
        SequenceEqual(new[] { 9520, 9521 }, LDB.items.dataArray.Select(p => p.ID), "only Data declarations");
        Equal(0, DspCore.Errors.Reports.Count, "no callback errors");
    }

    private static void StableModelReuse()
    {
        var first = new ProtoRegistryFacade();
        var second = new ProtoRegistryFacade();
        void Register(ProtoRegistryFacade facade, ModelProto proto, ProtoStableId stable) =>
            facade.Register(typeof(ModelProto), proto, "a", CoreDataPhase.Data, ProtoKind.Model, null, stable);
        var original = new ModelProto();
        Register(first, original, new ProtoStableId("tower", 1001, ["old"]));
        DspCore.Models.Register(new ModelDescriptor("b", 100, 1001));
        var before = File.ReadAllText(MappingPath);
        var next = new ModelProto { ID = 44 };
        Reject<InvalidOperationException>(() => Register(second, next, new ProtoStableId("tower", 1002, ["new-alias"])));
        Equal(44, next.ID, "reuse conflict leaves caller ID alone");
        False(second.TryResolveId(ProtoKind.Unknown, "a:new-alias", out _), "no facade alias");
        False(second.TryResolveId(ProtoKind.Model, "a:new-alias", out _), "no global alias");
        Equal(0, second.GetAll().Count, "no rejected registration");
        True(first.TryResolveId(ProtoKind.Model, "a:old", out var id) && id == 1001, "previous mapping intact");
        Equal(before, File.ReadAllText(MappingPath), "TSV intact");
        Register(second, next, new ProtoStableId("new", 1001));
        True(next.ID != 1001, "new key probes past clone");
        LDB.models.dataArray = [new ModelProto { ID = 100, prefabDesc = new() }];
        ModelRuntime.Apply();
        Equal("b", ProtoIds.GetSnapshot().Find(ProtoKind.Model, 1001)!.OwnerModGuid, "clone cannot activate another facade's identity");
    }

    private static void StableIdLoadRecovery()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MappingPath)!);
        File.WriteAllText(MappingPath, "Item\ta\tx\t9400\nItem\ta\tx\t9401\n");
        var item = new ItemProto();
        void Register() => DspCore.ProtoRegistration.RegisterItem(item, "a", "x");
        Reject<InvalidDataException>(Register);
        File.WriteAllText(MappingPath, "Item\ta\tx\t9402\n");
        Register();
        Equal(9402, item.ID, "retry reads corrected mapping");
        var other = new ItemProto();
        DspCore.ProtoRegistration.RegisterItem(other, "b", new ProtoStableId("y", 9400));
        Equal(9400, other.ID, "partial read reserved nothing");
    }

    private static void StableIdWriteFailures()
    {
        var registry = DspCore.ProtoRegistration;
        var failed = new ItemProto { ID = 50 };
        var folder = Path.GetDirectoryName(MappingPath)!;
        Directory.CreateDirectory(Paths.ConfigPath);
        File.WriteAllText(folder, "block directory creation");
        Reject<IOException>(() => registry.RegisterItem(failed, "a", new ProtoStableId("failed", 9400, ["old"])));
        Equal(50, failed.ID, "write failed before caller ID changed");
        False(registry.TryResolveId(ProtoKind.Item, "a:failed", out _), "write failure left no primary");
        False(registry.TryResolveId(ProtoKind.Item, "a:old", out _), "write failure left no alias");
        False(registry.TryGetStableKey(ProtoKind.Item, 9400, out _), "write failure left no reverse");
        var batch = new ItemProto();
        registry.Data("b", data => data.RegisterItem(new ProtoStableId("batch", 9400), batch));
        Reject<IOException>(() => ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data));
        Equal(9400, batch.ID, "first failure reserved nothing");
        True(ReferenceEquals(batch, LDB.items.Select(9400)), "batch already applied");
        True(registry.TryResolveId(ProtoKind.Item, "b:batch", out var id) && id == 9400, "batch assignment retained");
        File.Delete(folder);
        StableProtoIdRuntime.FlushIfDirty();
        Contains(File.ReadAllText(MappingPath), "Item\tb\tbatch\t9400", "retry preserves assigned ID");
        False(File.ReadAllText(MappingPath).Contains("failed"), "retry did not publish rejected mapping");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        Equal(1, LDB.items.dataArray.Length, "retry did not replay registrations");
    }

    private static void StableModelRanges()
    {
        int Reserve(string name, int preferred, int count, params string[] aliases) => StableProtoIdRuntime.ResolveForRegistration(
            ProtoKind.Model, "a", new ProtoStableId(name, preferred, aliases), 0, [], count);
        Equal(1100, Reserve("tower", 1100, 3), "initial range");
        StableProtoIdRuntime.ResetForTests();
        File.SetLastWriteTimeUtc(MappingPath, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var before = File.GetLastWriteTimeUtc(MappingPath);
        Equal(1100, Reserve("tower", 0, 3), "range reused");
        Equal(before, File.GetLastWriteTimeUtc(MappingPath), "unchanged range not written");
        StableProtoIdRuntime.ResetForTests();
        Equal(1150, Reserve("control", 1150, 1), "load historical reservations");
        File.Move(MappingPath, MappingPath + ".backup");
        Directory.CreateDirectory(MappingPath);
        Reject<IOException>(() => Reserve("renamed", 0, 1, "tower"));
        Directory.Delete(MappingPath);
        File.Move(MappingPath + ".backup", MappingPath);
        False(StableProtoIdRuntime.TryResolveId(ProtoKind.Model, "a", "tower", out _), "failed migration did not assign alias");
        True(Reserve("other", 1101, 1) != 1101, "failed shrink did not free tail");
        Contains(File.ReadAllText(MappingPath), "#variant/2/tower", "failed shrink did not remove historical rows");
        Equal(1100, Reserve("renamed", 0, 1, "tower"), "alias and shrink");
        False(File.ReadAllText(MappingPath).Contains("tower"), "all variant rows removed");
        Equal(1101, Reserve("free", 1101, 2), "tail released immediately");
        // A prior rename from three variants to two removed the old primary and variant 1 only.
        StableProtoIdRuntime.ResetForTests();
        File.AppendAllText(MappingPath, "Model\ta\t#variant/2/old/tower\t1152\n");
        Equal(1100, Reserve("renamed", 0, 1, "old/tower"), "migrated primary unchanged");
        Equal(1152, Reserve("recovered", 1152, 1), "orphaned variant tail recovered");
    }

    private static void ActiveProtoMetadata()
    {
        var snapshot = ProtoIds.GetSnapshot();
        foreach (string owner in new[] { "", "a\u0001b", new string('界', 342) })
            Reject<InvalidDataException>(() => StableProtoIdRuntime.Activate(ProtoKind.Item, 9400, owner));
        Reject<ArgumentNullException>(() => DspCore.ProtoRegistration.RegisterItem(new ItemProto(), null!));
        Reject<InvalidDataException>(() => StableProtoIdRuntime.Activate(ProtoKind.Model, 1100, "a", new string('p', 1025)));
        var invalid = new ModelProto { PrefabPath = new string('界', 342) };
        var data = new ProtoPhaseContext("a", CoreDataPhase.Data, DspCore.ProtoRegistration);
        Reject<InvalidDataException>(() => data.RegisterModel("bad", invalid));
        False(File.Exists(MappingPath), "invalid binding not persisted");
        True(ReferenceEquals(snapshot, ProtoIds.GetSnapshot()), "invalid metadata did not poison Active");
        StableProtoIdRuntime.Activate(ProtoKind.Model, 1100, "b", new string('p', 1024));
        Equal(1, ProtoIds.GetSnapshot().Entries.Count, "maximum valid path serializes");
    }

    private static void StableModelSegmentValidation()
    {
        LDB.items.dataArray = [new ItemProto { ID = 2305, ModelIndex = 100, ModelCount = 2 }];
        LDB.models.dataArray = [new ModelProto { ID = 100, prefabDesc = new() }, new ModelProto { ID = 101, prefabDesc = new() }];
        int configured = 0;
        void Clone(string owner, int start, Action<ModelProto> edit) => DspCore.ProtoRegistration.Data(owner, data =>
        {
            data.CloneBuilding("tower", 2305, modelIndex: start).ConfigurePrefab(_ => configured++);
            edit(data.GetModel(start)!);
            edit(data.GetModel(start + 1)!);
        });
        Clone("primary", 1100, model => { if (model.ID == 1100) model.ID = 1190; });
        Clone("valid", 1102, _ => { });
        Clone("secondary", 1104, model => { if (model.ID == 1105) model.PrefabPath = new string('x', 1025); });
        ModelProto? rejected = null;
        Clone("moved", 1106, model => { if (model.ID == 1107) { rejected = model; model.ID = 1191; } });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        SequenceEqual(new[] { 100, 101, 1102, 1103 }, LDB.models.dataArray.Select(m => m.ID), "only complete ranges applied");
        Equal(3, DspCore.Errors.Reports.Count, "one report per invalid range");
        var active = ProtoIds.GetSnapshot().Entries.Single(e => e.Kind == ProtoKind.Model);
        Equal((1102, 2), (active.RuntimeId, active.Count), "no partial range in snapshot");
        var later = new ProtoPhaseContext("valid", CoreDataPhase.DataUpdates, DspCore.ProtoRegistration);
        True(!later.TryGetModel("secondary:tower", out _) && !later.TryGetModel(1101, out _), "invalid ranges invisible");
        False(later.TryGetModelId("moved:tower", out _), "rejected range releases its stable key");
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        ModelRuntime.ConfigurePrefab(rejected!);
        Equal(2, configured, "only valid range configured");
    }

    private static void ProtoGroupIsolation()
    {
        var vanilla = new ItemProto { ID = 1001 };
        LDB.items.dataArray = [vanilla];
        var registry = DspCore.ProtoRegistration;
        var bad = new ItemProto();
        var good = new ItemProto();
        var duplicate = new ItemProto { ID = 9401 };
        var last = new ItemProto { ID = 9402 };
        registry.RegisterItem(bad, "bad", new ProtoStableId("bad", 9400));
        bad.ID = 9401;
        registry.RegisterItem(good, "a", new ProtoStableId("good", 9401));
        registry.RegisterItem(new ItemProto { ID = 1001 }, "bad");
        try { registry.RegisterItem(duplicate, "b"); throw new Exception("duplicate accepted"); }
        catch (InvalidOperationException ex)
        {
            True(ex.Message.Contains("9401") && ex.Message.Contains("a/Item") && ex.Message.Contains("b/Item"), "conflict identifies both owners");
        }
        registry.RegisterItem(last, "c");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        SequenceEqual(new[] { vanilla, good, last }, LDB.items.dataArray, "illegal entries do not suppress neighbors");
        Equal(2, ProtoIds.GetSnapshot().Entries.Count, "only valid entries active");
        False(registry.TryResolveId(ProtoKind.Item, "bad:bad", out _), "rejected identity no longer resolves");
        var later = new ProtoPhaseContext("c", CoreDataPhase.DataUpdates, registry);
        True(!later.TryGetItem("bad:bad", out _) && ReferenceEquals(good, later.GetItem(9401)), "rejected entries invisible");
        Equal(2, DspCore.Errors.Reports.Count, "each deferred failure is diagnosed once");
        Reject<InvalidOperationException>(() => later.RegisterItem(new ItemProto { ID = 1001 }));
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        True(ReferenceEquals(vanilla, LDB.items.Select(1001)), "late replacement cannot override vanilla");
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(0, bad.PreloadCalls + duplicate.PreloadCalls, "no rejected preloads");
        Equal(2, good.PreloadCalls, "valid neighbor initialized and refreshed");
    }
}
