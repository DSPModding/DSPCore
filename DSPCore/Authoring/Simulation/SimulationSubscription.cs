using System;
using System.Threading;

namespace DSPCore;

internal sealed class SimulationSubscription(Action? unsubscribe) : IDisposable
{
    public void Dispose() => Interlocked.Exchange(ref unsubscribe, null)?.Invoke();
}

internal static class SimulationEvents
{
    internal static readonly Lifecycle.Callbacks<Action<PlanetFactory, long, bool>> BeforeFactoryTick = new();
    internal static readonly Lifecycle.Callbacks<Action<PlanetFactory, long, bool>> FactoryTick = new();
    internal static readonly Lifecycle.Callbacks<Action<PlanetFactory, long>> AfterLabOutput = new();
    internal static readonly Lifecycle.Callbacks<Action<PlanetFactory, long, bool>> PowerTick = new();
    internal static readonly Lifecycle.Callbacks<Action<PlanetFactory>> FactoryDraw = new();
    internal static readonly Lifecycle.Callbacks<Action<GalaxyData, long>> GalaxyTick = new();
    internal static readonly Lifecycle.Callbacks<Action<StarData, long>> StarTick = new();

    internal static IDisposable Subscribe<T>(Lifecycle.Callbacks<T> callbacks, ModContext mod, T handler) where T : Delegate
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return callbacks.Add(handler);
    }

    internal static void Clear()
    {
        BeforeFactoryTick.Clear();
        FactoryTick.Clear();
        AfterLabOutput.Clear();
        PowerTick.Clear();
        FactoryDraw.Clear();
        GalaxyTick.Clear();
        StarTick.Clear();
    }

    internal static void Raise<T>(Lifecycle.Callbacks<Action<T, long>> callbacks, T target, long time)
    {
        foreach (var callback in callbacks.Snapshot)
        {
            try { callback(target, time); }
            catch (Exception ex) { DspCore.Errors.ReportException("DSPCore.Simulation", ex); }
        }
    }

    internal static void Raise(Lifecycle.Callbacks<Action<PlanetFactory, long, bool>> callbacks, PlanetFactory factory, long time, bool active)
    {
        foreach (var callback in callbacks.Snapshot)
        {
            try { callback(factory, time, active); }
            catch (Exception ex) { DspCore.Errors.ReportException("DSPCore.Simulation", ex); }
        }
    }
}
