using BepInEx;
using DSPCore;

[BepInPlugin("com.example.logistics", "Logistics Example", "1.0.0")]
public sealed class LogisticsExamplePlugin : BaseUnityPlugin
{
    private System.IDisposable? speed;
    private System.IDisposable? energy;

    private void Awake()
    {
        speed = Logistics.RegisterShipModifier("fast-ships", Info.Metadata.GUID, (ref LogisticsShipSpeedContext context) =>
        {
            context.SailSpeed = context.SailSpeed * 1.5f;
            context.WarpSpeed = context.WarpSpeed * 1.25f;
        }, priority: 10, clampBoundaryOvershoot: true);

        energy = Logistics.RegisterTripEnergyModifier("cheap-trips", Info.Metadata.GUID, (ref LogisticsTripEnergyContext context) =>
        {
            context.EnergyMultiplier *= 0.8;
        }, priority: 0);
    }

    private void OnDestroy()
    {
        speed?.Dispose();
        energy?.Dispose();
    }
}
