using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private sealed class ScopedSimulationState(int value)
    {
        [CoreSaveField("value")]
        public int Value { get; set; } = value;
    }

    private sealed class ScopedProcessOwner(ModContext mod) : ModProductionProcess(mod) { }

    private static void ScopedSimulationTests()
    {
        DspCore.ResetForTests();
        var a = DspCore.Bind("sim.a", ModKind.Standard, "alpha");
        var b = DspCore.Bind("sim.b", ModKind.Standard, "beta");
        try
        {
            static bool Record(ref CombatStat stat, GameData game, SkillSystem skills) => true;
            using var firstHooks = a.RegisterCombatHooks(h => h.BeforeZeroHp = Record);
            using var secondHooks = b.RegisterCombatHooks(h => h.BeforeZeroHp = Record);
            firstHooks.Dispose();
            Equal("sim.b", CombatHooks.Snapshot.Single().OwnerModGuid, "removal preserves the second mod's combat hooks");
            using var cleared = b.RegisterCombatHooks(_ => { });
            Equal(0, CombatHooks.Snapshot.Length, "empty replacement removes the remaining group");

            var left = a.CreateVirtualStatSource("orbit", 0, "orbit.name");
            var right = b.CreateVirtualStatSource("orbit", 0, "orbit.name");
            Equal("sim.a:orbit", left.SourceKey, "first qualified source");
            Equal("sim.b:orbit", right.SourceKey, "same local key in another mod");
            Equal("sim.b", right.OwnerModGuid, "source owner");
            Equal("sim.a", new ScopedProcessOwner(a).OwnerModGuid, "process owner");

            int calls = 0;
            using var old = a.OnProtoIdsRemapped(_ => calls += 100);
            using var other = b.OnProtoIdsRemapped(_ => calls += 10);
            using var current = a.OnProtoIdsRemapped(_ => calls++);
            old.Dispose();
            var empty = new ProtoIdSnapshot([]);
            DspCore.Saves.NotifyRemapped(new ProtoIdRemapTable(empty, empty));
            Equal(11, calls, "replacement preserves the other mod's callback");

            var state = new ScopedSimulationState(42);
            True(ReferenceEquals(state, a.SaveAuto(state, o => o.LoadOrder = CoreLoadOrder.Preload)), "prepared state retained");
            Equal(CoreLoadOrder.Preload, Saves.GetAll().Single(x => x.ModGuid == "sim.a").LoadOrder, "save order retained");
            var global = new ScopedSimulationState(7);
            True(ReferenceEquals(global, a.GlobalSaveAuto(global)), "prepared global state retained");
            b.GlobalSave(writer => writer.Write(1), reader => reader.ReadInt32());
            True(Saves.GetGlobalAll().Any(x => x.ModGuid == "sim.a"), "global state preserved");
            True(Saves.GetGlobalAll().Any(x => x.ModGuid == "sim.b"), "global delegates use second owner");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
