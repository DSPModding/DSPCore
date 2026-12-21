using BepInEx;
using DSPCore;

[BepInPlugin("com.example.logistics", "Logistics Example", "1.0.0")]
public sealed class LogisticsExamplePlugin : BaseUnityPlugin
{
    private System.IDisposable? speed;
    private System.IDisposable? energy;

    private void Awake()
    {
        var mod = DspCore.Bind(this, ModKind.Standard);
        speed = mod.RegisterLogisticsShipModifier("fast-ships", (ref LogisticsShipSpeedContext context) =>
        {
            context.SailSpeed = context.SailSpeed * 1.5f;
            context.WarpSpeed = context.WarpSpeed * 1.25f;
        }, options =>
        {
            options.Priority = 10;
            options.ClampBoundaryOvershoot = true;
        });

        energy = mod.RegisterLogisticsTripEnergyModifier("cheap-trips", (ref LogisticsTripEnergyContext context) =>
        {
            context.EnergyMultiplier *= 0.8;
        });
    }

    private void OnDestroy()
    {
        speed?.Dispose();
        energy?.Dispose();
    }
}
