namespace DSPCore;

internal static class LogisticsRuntime
{
    internal static LogisticsRegistry Registry { get; set; } = new();
    internal static bool HasShipSpeedModifiers() => Registry.HasShipSpeedModifiers;
    internal static bool HasTripEnergyModifiers => Registry.HasTripEnergyModifiers;

    internal static bool BeginShip(StationComponent station, int index, float baseSail, float baseWarp,
        ref float sail, ref float warp)
    {
        var context = new LogisticsShipSpeedContext(station, index, baseSail, baseWarp);
        Registry.ApplyShipSpeed(ref context);
        sail = context.SailSpeed;
        warp = context.WarpSpeed;
        return context.ClampBoundaryOvershoot;
    }

    internal static float ClampStepSpeed(float speed, double remaining, bool clamp) =>
        clamp && remaining >= 0 && speed > remaining * 60 ? (float)(remaining * 60) : speed;

    internal static long ResolveTripEnergy(StationComponent? station, double trip, float maxSpeed, bool canWarp, long baseCost)
    {
        var registry = Registry;
        if (!registry.HasTripEnergyModifiers)
        {
            return baseCost;
        }

        var context = new LogisticsTripEnergyContext(station, trip, maxSpeed, canWarp, baseCost);
        registry.ApplyTripEnergy(ref context);
        if (context.EnergyMultiplier == 1) return baseCost;
        var cost = baseCost * context.EnergyMultiplier;
        if (double.IsNaN(cost) || double.IsInfinity(cost) || cost < 0.0)
        {
            return baseCost;
        }

        return cost >= long.MaxValue ? long.MaxValue : (long)cost;
    }
}
