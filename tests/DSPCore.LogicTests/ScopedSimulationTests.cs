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
            var stat = new CombatStat();
            var game = new GameData();
            var skills = new SkillSystem();
            int deaths = 0;
            bool Notify(ref CombatStat target, GameData world, SkillSystem system)
            {
                deaths++;
                return ReferenceEquals(world, game) && ReferenceEquals(system, skills);
            }
            static bool Prevent(ref CombatStat target, GameData world, SkillSystem system) => false;
            using var firstHooks = a.RegisterCombatHooks(h => h.BeforeZeroHp = Prevent);
            using var secondHooks = b.RegisterCombatHooks(h => h.BeforeZeroHp = Notify);
            False(CombatPatches.HandleZeroHp(ref stat, game, skills), "a protected unit survives");
            Equal(0, deaths, "cancelled deaths do not reach the other mod");
            firstHooks.Dispose();
            Equal("sim.b", CombatHooks.Snapshot.Single().OwnerModGuid, "removal preserves the second mod's combat hooks");
            True(CombatPatches.HandleZeroHp(ref stat, game, skills), "the surviving hook sees the same world and allows vanilla");
            Equal(1, deaths, "one death observed after protection ends");
            using var cleared = b.RegisterCombatHooks(_ => { });
            Equal(0, CombatHooks.Snapshot.Length, "empty replacement removes the remaining group");
            True(CombatPatches.HandleZeroHp(ref stat, game, skills), "vanilla runs without hooks");
            Equal(1, deaths, "cleared hook is never called again");

            a.RegisterVirtualStatSource("orbit", 0, "orbit.name");
            b.RegisterVirtualStatSource("orbit", 0, "orbit.name");
            var sources = VirtualStats.GetAll();
            var left = sources.Single(x => x.OwnerModGuid == a.Guid);
            var right = sources.Single(x => x.OwnerModGuid == b.Guid);
            Equal("sim.a:orbit", left.SourceKey, "first qualified source");
            Equal("sim.b:orbit", right.SourceKey, "same local key in another mod");
            Equal("sim.b", right.OwnerModGuid, "source owner");
            Equal("sim.a", new ScopedProcessOwner(a).OwnerModGuid, "process owner");

            int calls = 0;
            using var old = a.Save.OnProtoIdsRemapped(_ => calls += 100);
            using var other = b.Save.OnProtoIdsRemapped(_ => calls += 10);
            using var current = a.Save.OnProtoIdsRemapped(_ => calls++);
            old.Dispose();
            var empty = new ProtoIdSnapshot([]);
            DspCore.Saves.NotifyRemapped(new ProtoIdRemapTable(empty, empty));
            Equal(11, calls, "replacement preserves the other mod's callback");

            current.Dispose();
            DspCore.Saves.NotifyRemapped(new ProtoIdRemapTable(empty, empty));
            Equal(21, calls, "only the other owner remains after removing the replacement");
            other.Dispose();
            DspCore.Saves.NotifyRemapped(new ProtoIdRemapTable(empty, empty));
            Equal(21, calls, "released subscribers stay silent");

            var state = new ScopedSimulationState(42);
            True(ReferenceEquals(state, a.Save.RegisterAuto(state, o => o.LoadOrder = CoreLoadOrder.Preload)), "prepared state retained");
            Equal(CoreLoadOrder.Preload, Saves.GetAll().Single(x => x.ModGuid == "sim.a").LoadOrder, "save order retained");
            var global = new ScopedSimulationState(7);
            True(ReferenceEquals(global, a.GlobalSave.RegisterAuto(global)), "prepared global state retained");
            var localSave = Saves.GetAll().Single(x => x.ModGuid == "sim.a").Handler;
            state.Value = 51;
            var payload = Multiplayer.Write(localSave.Export);
            state.Value = -1;
            global.Value = 8;
            Multiplayer.Read(payload, localSave.Import);
            Equal(51, state.Value, "deserialization updates the caller's original instance");
            Equal(8, global.Value, "local import cannot overwrite global state of the same type");
            b.GlobalSave.Register(writer => writer.Write(1), reader => reader.ReadInt32());
            True(Saves.GetGlobalAll().Any(x => x.ModGuid == "sim.a"), "global state preserved");
            True(Saves.GetGlobalAll().Any(x => x.ModGuid == "sim.b"), "global delegates use second owner");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
