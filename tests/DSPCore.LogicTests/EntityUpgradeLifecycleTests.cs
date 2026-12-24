using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DSPCore;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void EntityUpgradeLifecycle()
    {
        var factory = CreateFactory(31, 2, 101, 501);
        var lower = UpgradeItem(101, 501);
        var higher = UpgradeItem(102, 502);
        var events = new List<string>();
        var first = DspCore.Bind("one", ModKind.Standard);
        var second = DspCore.Bind("two", ModKind.Standard);
        EntityLifecycleRuntime.Initialize();
        var handler = DspCore.Saves.GetAll().Single(item => item.ModGuid == "DSPCore.EntityLifecycle").Handler;
        using var data = new MemoryStream();
        using (var writer = new BinaryWriter(data, Encoding.UTF8, true))
        {
            writer.Write(1);
            writer.Write(2);
            foreach (var id in new[] { "higher", "absent" })
            {
                writer.Write(31);
                writer.Write(2);
                writer.Write(id);
                writer.Write(sizeof(int));
                writer.Write(id == "higher" ? 74 : 95);
            }
        }
        data.Position = 0;
        using (var reader = new BinaryReader(data, Encoding.UTF8, true)) handler.Import(reader);

        var shared = new UpgradeObserver(events);
        var uncertain = new UpgradeObserver(new List<string>());
        var high = new UpgradeObserver(events);
        first.RegisterComponent("lower", m => m.ItemId = 101, (_, _, _, _) => new UpgradeObserver(events));
        first.RegisterComponent("shared", m => m.Predicate = _ => true, (_, _, _, _) => shared);
        first.RegisterComponent("uncertain",
            m => m.Predicate = desc => desc.modelIndex == 501 ? true : throw new InvalidOperationException("predicate"),
            (_, _, _, _) => uncertain);
        second.RegisterComponent("higher", m => { m.ItemId = 102; m.ModelIndex = 502; }, (_, _, _, _) => high);
        EntityLifecycleRuntime.AttachComponents(factory, 2, lower.prefabDesc!, 9);
        shared.Value = 17;
        events.Clear();

        EntityLifecycleRuntimePatches.BeforeUpgrade(factory, 2, higher, out var cancelled);
        EntityLifecycleRuntimePatches.AfterUpgrade(factory, 2, higher, cancelled);
        EntityLifecycleRuntimePatches.BeforeUpgrade(factory, 2, higher, out var failed);
        EntityLifecycleRuntimePatches.FinishUpgrade(failed);
        False(EntityLifecycleRuntime.EntityChange.InProgress(factory, 2), "finalizer releases the failed upgrade");
        EntityLifecycleRuntimePatches.BeforeUpgrade(factory, 2, higher, out var partial);
        factory.entityPool[2].protoId = higher.ID;
        EntityLifecycleRuntimePatches.AfterUpgrade(factory, 2, higher, partial);
        factory.entityPool[2].protoId = lower.ID;
        SimulateUpgrade(factory, lower);
        Equal(0, events.Count, "cancelled, failed and unchanged upgrades have no lifecycle effects");
        shared.DuringUpgrade = () => throw new InvalidOperationException("notify");
        SimulateUpgrade(factory, higher);
        Equal("remove lower,shared 101/501>102/502,import higher,add higher 0", string.Join(",", events),
            "detach before notification and import before addition despite a throwing callback");
        Equal(2, DspCore.Errors.Reports.Count, "one report each for predicate and notification");
        Equal(17, shared.Value, "retained instance is not initialized again");
        Equal(74, high.Value, "new match consumes its pending state");
        Equal(0, uncertain.Removed, "predicate failure preserves an existing instance");

        high.Value = 81;
        uncertain.Value = 29;
        // Unknown data must survive an actual export, even while the upgraded entity has live components.
        using var saved = new MemoryStream();
        using (var writer = new BinaryWriter(saved, Encoding.UTF8, true)) handler.Export(writer);
        saved.Position = 0;
        using (var reader = new BinaryReader(saved, Encoding.UTF8, true))
        {
            Equal(2, reader.ReadInt32(), "entity save includes trailing identity table");
            var count = reader.ReadInt32();
            var ids = new Dictionary<string, int>();
            for (var i = 0; i < count; i++)
            {
                Equal(31, reader.ReadInt32(), "exported planet");
                Equal(2, reader.ReadInt32(), "exported entity");
                var id = reader.ReadString();
                Equal(sizeof(int), reader.ReadInt32(), "component payload size");
                ids.Add(id, reader.ReadInt32());
            }
            Equal(4, ids.Count, "three active components plus absent mod");
            Equal(81, ids["two:higher"], "live progress replaces the imported value");
            Equal(17, ids["one:shared"], "retained component persists its progress");
            Equal(29, ids["one:uncertain"], "failed matcher cannot silently discard a live component");
            Equal(95, ids["absent"], "absent mod payload preserved");
            False(ids.ContainsKey("one:lower"), "retired component no longer saved");
        }

        events.Clear();
        shared.DuringUpgrade = null;
        second.RegisterComponent<CounterComponent>("absent", m => m.ItemId = 101);
        SimulateUpgrade(factory, lower);
        Equal("remove higher,shared 102/502>101/501,add lower 0", string.Join(",", events), "downgrade reconciles the opposite difference");
        True(factory.TryGetComponent<CounterComponent>(2, out var restored) && restored.Value == 95, "previously absent mod restores on downgrade");

        restored!.Value = 103;
        shared.DuringUpgrade = () =>
        {
            shared.DuringUpgrade = null;
            SimulateUpgrade(factory, lower);
        };
        events.Clear();
        SimulateUpgrade(factory, higher);
        Equal("remove lower,shared 101/501>102/502,shared 102/502>101/501,add lower 0", string.Join(",", events),
            "nested downgrade supersedes outer additions");

        True(factory.TryGetComponent<CounterComponent>(2, out var fresh) && fresh.Value == 0,
            "nested downgrade creates a new component without replaying the consumed import");
        EntityLifecycleRuntimePatches.BeforeUpgrade(factory, 2, higher, out var stale);
        EntityLifecycleRuntime.RemoveComponents(factory, 2);
        factory.entityPool[2].protoId = higher.ID;
        factory.entityPool[2].modelIndex = higher.ModelIndex;
        events.Clear();
        EntityLifecycleRuntimePatches.AfterUpgrade(factory, 2, higher, stale);
        Equal(0, events.Count, "recycled id matching the original target does not revive an obsolete upgrade");

        second.RegisterComponent("higher", m => m.ItemId = 102, (planet, id, _, _) =>
        {
            EntityLifecycleRuntime.RemoveComponents(planet, id);
            return new UpgradeObserver(events);
        });
        SimulateUpgrade(factory, lower);
        events.Clear();
        SimulateUpgrade(factory, higher);
        False(factory.TryGetComponent<CoreFactoryComponent>(2, out _), "removal during a factory cannot repopulate the recycled slot");
        False(events.Contains("add higher 0"), "abandoned factory result receives no callbacks");

        var recycled = CreateFactory(31, 2, 101, 501);
        saved.Position = 0;
        using (var reader = new BinaryReader(saved, Encoding.UTF8, true)) handler.Import(reader);
        EntityLifecycleRuntime.AttachComponents(recycled, 2, lower.prefabDesc!, 0);
        Equal(0, shared.Value, "a matching predicate cannot import the prior occupant's data for another proto");
    }

    private sealed class UpgradeObserver : CoreFactoryComponent
    {
        private readonly List<string> events;
        internal int Value;
        internal int Removed;
        internal Action? DuringUpgrade;
        internal UpgradeObserver(List<string> events) => this.events = events;
        public override void OnAdded(int prebuildId) => events.Add($"add {ComponentId} {prebuildId}");
        public override void OnRemoved()
        {
            Removed++;
            events.Add($"remove {ComponentId}");
        }
        public override void OnUpgraded(int oldProtoId, int oldModelIndex, PrefabDesc newDesc)
        {
            events.Add($"{ComponentId} {oldProtoId}/{oldModelIndex}>{Factory!.entityPool[EntityId].protoId}/{newDesc.modelIndex}");
            DuringUpgrade?.Invoke();
        }
        public override void IntoOtherSave() => Value = 0;
        public override void Import(BinaryReader reader)
        {
            events.Add($"import {ComponentId}");
            Value = reader.ReadInt32();
        }
        public override void Export(BinaryWriter writer) => writer.Write(Value);
    }
}
