using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    internal static void LogisticsTests()
    {
        var changing = new LogisticsRegistry();
        bool requested = false;
        using var handle = changing.RegisterShipModifier("late", "ship", (ref LogisticsShipSpeedContext c) => c.WarpSpeed++, isEnabled: () =>
        {
            bool snapshot = requested;
            if (!requested)
            {
                requested = true;
                changing.Refresh();
            }
            return snapshot;
        });
        True(changing.HasShipSpeedModifiers, "refresh requested during evaluation must see the new setting");
        var registry = new LogisticsRegistry();
        var previous = LogisticsRuntime.Registry;
        try
        {
            LogisticsRuntime.Registry = registry;
            Equal(false, LogisticsRuntime.HasShipSpeedModifiers(), "empty registry bypasses ship patch");
            Equal(false, LogisticsRuntime.HasTripEnergyModifiers, "empty registry bypasses energy patch");
            var station = new StationComponent { workShipCount = 2 };
            var sail = 100f;
            var warp = 360f;
            LogisticsRuntime.BeginShip(station, 0, 100f, 360f, ref sail, ref warp);
            Equal(100f, sail, "bypass keeps sail speed");
            Equal(360f, warp, "bypass keeps warp speed");

            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10000; i++)
            {
                if (LogisticsRuntime.HasShipSpeedModifiers() || LogisticsRuntime.HasTripEnergyModifiers) throw new InvalidOperationException();
            }
            Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "zero allocation bypass");
            int seen = -1;
            var order = new System.Collections.Generic.List<string>();
            var enabled = true;
            var first = registry.RegisterShipModifier("low", "mod.b", (ref LogisticsShipSpeedContext context) =>
            {
                order.Add("low");
                context.SailSpeed *= 2f;
                context.WarpSpeed *= 2f;
            }, priority: 1, isEnabled: () => enabled);
            var second = registry.RegisterShipModifier("high", "mod.a", (ref LogisticsShipSpeedContext context) =>
            {
                order.Add("high");
                seen = context.ShipIndex;
                context.SailSpeed += 50f;
                context.ClampBoundaryOvershoot = true;
            }, priority: 5);

            Equal(true, LogisticsRuntime.HasShipSpeedModifiers(), "registered modifiers activate ship patch");
            sail = 100f;
            warp = 360f;
            LogisticsRuntime.BeginShip(station, 0, 100f, 360f, ref sail, ref warp);
            Equal(0, seen, "first ship");
            Equal("high,low", string.Join(",", order), "descending priority composition");
            Equal(300f, sail, "composed sail speed");
            Equal(720f, warp, "composed warp speed");

            order.Clear();
            LogisticsRuntime.BeginShip(station, 1, 100f, 360f, ref sail, ref warp);
            Equal(1, seen, "actual loop index");
            Equal(2, order.Count, "second ship inherits base speeds");
            Equal(300f, sail, "second ship adjusted independently");

            order.Clear();
            LogisticsRuntime.BeginShip(station, 0, 100f, 360f, ref sail, ref warp);
            Equal(300f, sail, "next tick restores vanilla baseline");

            Equal((float)(0.5 * 60.0), LogisticsRuntime.ClampStepSpeed(600f, 0.5, true), "opt-in boundary clamp limits step");
            var plain = new LogisticsRegistry();
            LogisticsRuntime.Registry = plain;
            plain.RegisterShipModifier("no-clamp", "mod.a", (ref LogisticsShipSpeedContext context) => context.SailSpeed *= 2f);
            LogisticsRuntime.BeginShip(station, 0, 100f, 360f, ref sail, ref warp);
            Equal(600f, LogisticsRuntime.ClampStepSpeed(600f, 0.5, false), "clamp stays opt-in");

            LogisticsRuntime.Registry = registry;
            enabled = false;
            registry.Refresh();
            order.Clear();
            LogisticsRuntime.BeginShip(station, 1, 75, 270, ref sail, ref warp);
            Equal("high", string.Join(",", order), "disabled callback leaves the actual ship loop");
            Equal(125f, sail, "ship starts from its current technology speed");
            Equal(270f, warp, "no warp boost from a disabled owner");
            True(registry.Describe().Any(line => line.Contains("mod.a/high")), "active modifier remains visible");
            Equal(false, registry.Describe().Any(line => line.Contains("mod.b/low")), "disabled entry stays registered but inactive");

            var replace = registry.RegisterShipModifier("same", "mod.c", (ref LogisticsShipSpeedContext c) => c.WarpSpeed = 1f);
            var newer = registry.RegisterShipModifier("same", "mod.c", (ref LogisticsShipSpeedContext c) => c.WarpSpeed = 2f);
            replace.Dispose();
            var broken = registry.RegisterShipModifier("throw", "mod.c", (ref LogisticsShipSpeedContext c) =>
            {
                c.WarpSpeed = 99;
                throw new InvalidOperationException();
            }, -1);
            LogisticsRuntime.BeginShip(station, 1, 100, 200, ref sail, ref warp);
            Equal(2f, warp, "replacement survives old disposal and throwing callback rolls back");
            broken.Dispose();
            newer.Dispose();
            first.Dispose();
            second.Dispose();
            Equal(false, LogisticsRuntime.HasShipSpeedModifiers(), "disposed handles remove modifiers");

            var energy = registry.RegisterTripEnergyModifier("cost", "mod.a", (ref LogisticsTripEnergyContext context) =>
            {
                context.EnergyMultiplier *= context.CanWarp ? 2.0 : 0.5;
            }, priority: 2);
            var extra = registry.RegisterTripEnergyModifier("bonus", "mod.b", (ref LogisticsTripEnergyContext context) =>
            {
                context.EnergyMultiplier += 0.25;
            }, priority: 1);
            Equal(900000L, LogisticsRuntime.ResolveTripEnergy(station, 1000.0, 360f, true, 400000L), "energy multipliers compose on vanilla cost");
            Equal(300000L, LogisticsRuntime.ResolveTripEnergy(station, 1000.0, 360f, false, 400000L), "non-warp multiplier composes");
            var bypass = new LogisticsRegistry();
            LogisticsRuntime.Registry = bypass;
            Equal(400000L, LogisticsRuntime.ResolveTripEnergy(station, 1000.0, 360f, true, 400000L), "no energy modifier keeps vanilla cost");
            LogisticsRuntime.Registry = registry;
            energy.Dispose();
            Equal(500000L, LogisticsRuntime.ResolveTripEnergy(station, 1000, 360, true, 400000), "second owner still adjusts the base cost");
            extra.Dispose();
            Equal(400000L, LogisticsRuntime.ResolveTripEnergy(station, 1000, 360, true, 400000), "original registry restores vanilla cost");
            Equal(false, LogisticsRuntime.HasTripEnergyModifiers, "disposed energy handles remove modifiers");

            registry.RegisterTripEnergyModifier("nan", "mod.a", (ref LogisticsTripEnergyContext context) => context.EnergyMultiplier = double.NaN);
            Equal(400000L, LogisticsRuntime.ResolveTripEnergy(station, 1000.0, 360f, true, 400000L), "non-finite multiplier falls back to vanilla");
        }
        finally
        {
            LogisticsRuntime.Registry = previous;
        }
    }
}
