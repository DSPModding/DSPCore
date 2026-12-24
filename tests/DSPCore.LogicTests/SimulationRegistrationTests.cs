using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private sealed class SimulationSaveState
    {
        [CoreSaveField("count")]
        public int Count { get; set; } = 2;
    }

    private static void SimulationRegistrationTests()
    {
        DspCore.ResetForTests();
        var first = DspCore.Bind("simulation.registration.a", ModKind.Standard);
        var second = DspCore.Bind("simulation.registration.b", ModKind.Standard);
        try
        {
            var state = first.Save.RegisterAuto<SimulationSaveState>(options =>
            {
                options.Version = 3;
                options.LoadOrder = CoreLoadOrder.Preload;
                options.Migrate = (version, value) => value.Count += version;
                options.IntoOtherSave = value => value.Count++;
            });
            var registration = Saves.GetAll().Single(x => x.ModGuid == first.Guid);
            Equal(CoreLoadOrder.Preload, registration.LoadOrder, "configured save phase");
            state.Count = 9;
            var saved = Multiplayer.Write(registration.Handler.Export);
            state.Count = 67;
            Multiplayer.Read(saved, registration.Handler.Import);
            Equal(12, state.Count, "migration sees the saved version and imported state");
            registration.Handler.IntoOtherSave();
            Equal(3, state.Count, "reset restores the registered default before the callback");
            Multiplayer.Read(saved, registration.Handler.Import);
            Equal(12, state.Count, "reloading the same save migrates persisted data once per load");

            static bool Record(ref CombatStat stat, GameData game, SkillSystem skills) => true;
            using var oldCombat = first.RegisterCombatHooks(h => h.BeforeZeroHp = Record);
            using var otherCombat = second.RegisterCombatHooks(h => h.BeforeZeroHp = Record);
            using var newCombat = first.RegisterCombatHooks(h => h.BeforeZeroHp = Record);
            oldCombat.Dispose();
            Equal(2, CombatHooks.Snapshot.Length, "stale handle preserves identical replacement");
            newCombat.Dispose();
            Equal(second.Guid, CombatHooks.Snapshot.Single().OwnerModGuid, "combat removal preserves the other owner");

            int calls = 0;
            Action<ProtoIdRemapTable> increment = _ => calls++;
            using var oldRemap = first.Save.OnProtoIdsRemapped(increment);
            using var newRemap = first.Save.OnProtoIdsRemapped(increment);
            using var otherRemap = second.Save.OnProtoIdsRemapped(_ => calls += 10);
            var empty = new ProtoIdSnapshot([]);
            var table = new ProtoIdRemapTable(empty, empty);
            oldRemap.Dispose();
            DspCore.Saves.NotifyRemapped(table);
            Equal(11, calls, "stale handle preserves the same delegate registered again");
            newRemap.Dispose();
            DspCore.Saves.NotifyRemapped(table);
            Equal(21, calls, "remap removal preserves the other owner");

            int resets = 0;
            Action<int> count = _ => resets++;
            using var left = first.OnMegaStructureReset(count);
            using var right = second.OnMegaStructureReset(count);
            MegaStructures.Reset(0);
            Equal(2, resets, "both registrations run even for a shared delegate");
            left.Dispose();
            left.Dispose();
            MegaStructures.Reset(0);
            Equal(3, resets, "repeated disposal removes only one subscription");
            right.Dispose();
            MegaStructures.Reset(0);
            Equal(3, resets, "no callbacks remain after both owners unload");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
