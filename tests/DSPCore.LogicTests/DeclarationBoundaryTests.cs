using System;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void AtomicThemeDeclarations()
    {
        var theme = new ThemeProto().SetVeinDistribution(1, 2, 3, 4).SetRareVein(1, 1, 2, 3, 4)
            .SetGasGiantResources([1, 11999], [0, 1]);
        var original = (theme.VeinSpot, theme.VeinCount, theme.VeinOpacity, theme.RareVeins, theme.RareSettings, theme.GasItems, theme.GasSpeeds);
        void Reject(Action write)
        {
            NamedSaveExpect<ArgumentOutOfRangeException>(write, "invalid resource declaration");
            True(original == (theme.VeinSpot, theme.VeinCount, theme.VeinOpacity, theme.RareVeins, theme.RareSettings, theme.GasItems, theme.GasSpeeds), "no array replacement on failure");
            SequenceEqual(new[] { 1f, 2f, 3f, 4f }, theme.RareSettings, "existing rare tuple intact");
            SequenceEqual(new[] { 1, 11999 }, theme.GasItems, "failed second entry did not mutate the first ID in place");
            SequenceEqual(new[] { 0f, 1f }, theme.GasSpeeds, "failed second entry cannot alter a valid zero yield");
        }
        Reject(() => theme.SetVeinDistribution(63, -1, 0, 0));
        foreach (int id in new[] { int.MinValue, 0, 12000, int.MaxValue }) Reject(() => theme.SetGasGiantResources([1, id], [1, 1]));
        foreach (float x in new[] { -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Reject(() => theme.SetVeinDistribution(63, 1, x, 0));
            Reject(() => theme.SetVeinDistribution(63, 1, 0, x));
            Reject(() => theme.SetRareVein(1, x, 0, 0, 0));
            Reject(() => theme.SetRareVein(1, 0, x, 0, 0));
            Reject(() => theme.SetRareVein(1, 0, 0, x, 0));
            Reject(() => theme.SetRareVein(63, 0, 0, 0, x));
            Reject(() => theme.SetGasGiantResources([1, 2], [0, x]));
        }
    }

    private static void BlueprintOwnership()
    {
        False(DspCore.Blueprints.TryGet(null!, out _), "missing block lookup");
        int value = 0;
        void Register(string key, string owner, int payload) => DspCore.Bind(owner, ModKind.Standard).RegisterBlueprint(key, (_, _) => [payload], (_, _, data) => value = data[0]);
        NamedSaveExpect<ArgumentException>(() => Register("one", " ", 0), "missing owner");
        Register(" one ", " alpha ", 1);
        Register("one", "alpha", 2);
        NamedSaveExpect<ArgumentException>(() => Register("alpha:one", "beta", 3), "cannot claim another owner");
        True(DspCore.Blueprints.TryGet(" one ", out var block) && block.BlockId == "alpha:one" && block.OwnerModGuid == "alpha", "canonical descriptor retained");
        var parameters = new BuildingParameters();
        var factory = new PlanetFactory();
        BuildingParameterRuntime.AddCopiedBlocks(ref parameters, 1, factory);
        BuildingParameterRuntime.Paste(parameters, 2, factory);
        Equal(2, value, "same owner replacement survives conflicting registration");
        value = 0;
        BuildingParameterRuntime.Paste(parameters, -2, factory);
        Equal(0, value, "preview placement never calls a live entity handler");
        BuildingParameterRuntime.Paste(parameters, 3, factory);
        Equal(2, value, "preview did not consume the block");
    }

    private static void LogisticsReentry()
    {
        var registry = new LogisticsRegistry();
        bool nested = false;
        var old = registry.RegisterShipModifier("speed", "a", (ref LogisticsShipSpeedContext c) => c.SailSpeed = 1, isEnabled: () =>
        {
            if (nested) return true;
            nested = true;
            registry.RegisterShipModifier("speed", "a", (ref LogisticsShipSpeedContext c) => c.SailSpeed = 9);
            return true;
        });
        old.Dispose();
        var ship = new LogisticsShipSpeedContext();
        registry.ApplyShipSpeed(ref ship);
        Equal(9f, ship.SailSpeed, "predicate replacement survives outer publish and stale dispose");
        var energy = registry.RegisterTripEnergyModifier("energy", "a", (ref LogisticsTripEnergyContext c) => c.EnergyMultiplier = 5);
        bool finished = false;
        registry.RegisterTripEnergyModifier("other", "b", (ref LogisticsTripEnergyContext c) => { }, isEnabled: () =>
        {
            finished = Task.Run(energy.Dispose).Wait(2000);
            return false;
        });
        True(finished, "worker can dispose during predicate");
        False(registry.HasTripEnergyModifiers, "removed energy modifier stays retired");
        int cycles = 0;
        bool ReplaceAgain()
        {
            if (++cycles < 100) registry.RegisterTripEnergyModifier("cycle", "broken", (ref LogisticsTripEnergyContext c) => { }, isEnabled: ReplaceAgain);
            return true;
        }
        registry.RegisterTripEnergyModifier("cycle", "broken", (ref LogisticsTripEnergyContext c) => { }, isEnabled: ReplaceAgain);
        True(cycles < 100 && !registry.HasTripEnergyModifiers, "cyclic replacements stop without publishing an unchecked modifier");
    }
}
