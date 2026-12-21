using System;
using System.Collections.Generic;
using System.Reflection;
using DSPCore;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void EntityUpgrades()
    {
        var factory = CreateFactory(31, 2, 101, 501);
        var lower = UpgradeItem(101, 501);
        var higher = UpgradeItem(102, 502);
        var events = new List<string>();
        var first = DspCore.Bind("one", ModKind.Standard);
        var second = DspCore.Bind("two", ModKind.Standard);
        var old = new UpgradeProbe(events);
        var shared = new UpgradeProbe(events);
        var added = new UpgradeProbe(events);
        first.Component("lower", (_, _, _, _) => old, itemId: 101);
        first.Component("shared", (_, _, _, _) => shared, predicate: desc => desc.modelIndex == 501 || desc.modelIndex == 502);
        second.Component("higher", (_, _, _, _) => added, modelIndex: 502);
        EntityLifecycleRuntime.AttachComponents(factory, 2, lower.prefabDesc!, 9);
        events.Clear();
        SimulateUpgrade(factory, higher);
        EntityLifecycleRuntime.Update(factory, 1, true);
        Equal(1, old.Removed, "in-place upgrade must detach the old item component");
        Equal(0, old.Ticks, "retired component no longer ticks");
        Equal(1, shared.Ticks, "matching component keeps its original instance");
        Equal(1, added.Ticks, "new model component ticks once");
    }

    private static ItemProto UpgradeItem(int item, int model) => new()
    {
        ID = item, ModelIndex = model, prefabDesc = new PrefabDesc { modelIndex = model }
    };

    private static void SimulateUpgrade(PlanetFactory factory, ItemProto target)
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var patches = typeof(EntityLifecycleRuntimePatches);
        object?[] args = { factory, 2, target, null };
        patches.GetMethod("BeforeUpgrade", flags)?.Invoke(null, args);
        factory.entityPool[2].protoId = target.ID;
        factory.entityPool[2].modelIndex = target.ModelIndex;
        patches.GetMethod("AfterUpgrade", flags)?.Invoke(null, args);
    }

    private sealed class UpgradeProbe : CoreFactoryComponent
    {
        private readonly List<string> events;
        internal int Removed;
        internal int Ticks;
        internal UpgradeProbe(List<string> events) => this.events = events;
        public override void OnAdded(int prebuildId) => events.Add($"add {ComponentId} {prebuildId}");
        public override void OnRemoved()
        {
            Removed++;
            events.Add($"remove {ComponentId}");
        }
        public override void Update(long time, bool isActive) => Ticks++;
    }
}
