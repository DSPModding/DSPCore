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
        int sharedCreations = 0;
        var shared = new UpgradeProbe(events);
        var added = new UpgradeProbe(events);
        first.RegisterComponent("lower", m => m.ItemId = 101, (_, _, _, _) => old);
        first.RegisterComponent("shared", m => m.Predicate = desc => desc.modelIndex == 501 || desc.modelIndex == 502,
            (_, _, _, _) =>
            {
                sharedCreations++;
                return shared;
            });
        second.RegisterComponent("higher", m => m.ModelIndex = 502, (_, _, _, _) => added);
        EntityLifecycleRuntime.AttachComponents(factory, 2, lower.prefabDesc!, 9);
        True(events.Contains("add lower 9") && events.Contains("add shared 9"), "initial build forwards its prebuild identity");
        events.Clear();
        SimulateUpgrade(factory, higher);
        SimulateUpgrade(factory, higher);
        Equal("remove lower,add higher 0", string.Join(",", events), "repeat upgrade cannot recreate retained components");
        EntityLifecycleRuntime.Update(factory, 1, true);
        Equal(1, old.Removed, "in-place upgrade must detach the old item component");
        Equal(0, old.Ticks, "retired component no longer ticks");
        Equal(1, sharedCreations, "a retained component never needs another factory call");
        Equal(1, shared.Ticks, "matching component keeps its original instance");
        Equal(1, added.Ticks, "new model component ticks once");
        EntityLifecycleRuntime.RemoveComponents(factory, 2);
        EntityLifecycleRuntime.RemoveComponents(factory, 2);
        EntityLifecycleRuntime.Update(factory, 2, true);
        Equal(1, old.Removed, "demolition cannot retire the previous generation again");
        Equal(1, shared.Removed, "retained component released once");
        Equal(1, added.Removed, "second owner released once");
        Equal(2, shared.Ticks + added.Ticks, "demolished entity leaves the tick list");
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
