using System;

namespace DSPCore;

public static partial class GameExtensions
{
    /// <summary>订阅工厂生产前的回调，释放句柄即可退订。Subscribes before factory production until the handle is disposed.</summary>
    public static IDisposable OnBeforeFactoryTick(this ModContext mod, Action<PlanetFactory, long, bool> handler) =>
        SimulationEvents.Subscribe(SimulationEvents.BeforeFactoryTick, mod, handler);

    /// <summary>订阅工厂生产后的回调，释放句柄即可退订。Subscribes after factory production until the handle is disposed.</summary>
    public static IDisposable OnFactoryTick(this ModContext mod, Action<PlanetFactory, long, bool> handler) =>
        SimulationEvents.Subscribe(SimulationEvents.FactoryTick, mod, handler);

    /// <summary>订阅研究站输出后的回调，释放句柄即可退订。Subscribes after lab output until the handle is disposed.</summary>
    public static IDisposable OnAfterLabOutput(this ModContext mod, Action<PlanetFactory, long> handler) =>
        SimulationEvents.Subscribe(SimulationEvents.AfterLabOutput, mod, handler);

    /// <summary>订阅电力系统更新后的回调，释放句柄即可退订。Subscribes after the power update until the handle is disposed.</summary>
    public static IDisposable OnPowerTick(this ModContext mod, Action<PlanetFactory, long, bool> handler) =>
        SimulationEvents.Subscribe(SimulationEvents.PowerTick, mod, handler);

    /// <summary>订阅工厂绘制时的回调，释放句柄即可退订。Subscribes during factory rendering until the handle is disposed.</summary>
    public static IDisposable OnFactoryDraw(this ModContext mod, Action<PlanetFactory> handler) =>
        SimulationEvents.Subscribe(SimulationEvents.FactoryDraw, mod, handler);


    /// <summary>使用无参构造函数注册星球系统。Registers a planet system with a parameterless constructor.</summary>
    internal static void RegisterPlanetSystem<TSystem>(this ModContext mod, string systemId)
        where TSystem : CorePlanetSystem, new() => mod.RegisterPlanetSystem(systemId, static _ => new TSystem());

    /// <summary>使用自定义工厂注册星球系统。Registers a planet system with a custom factory.</summary>
    internal static void RegisterPlanetSystem(this ModContext mod, string systemId, Func<PlanetFactory, CorePlanetSystem> factory) =>
        DspCore.PlanetSystems.Register(new PlanetSystemDescriptor(
            (mod ?? throw new ArgumentNullException(nameof(mod))).LocalKey(systemId), mod.Guid, factory));

    /// <summary>
    /// 尝试获取指定星球工厂上的系统实例。
    /// Tries to get a system instance on a planet factory.
    /// </summary>
    /// <typeparam name="T">系统类型。System type.</typeparam>
    /// <param name="factory">星球工厂。Planet factory.</param>
    /// <param name="systemId">系统 ID。System ID.</param>
    /// <param name="system">系统实例。System instance.</param>
    /// <returns>存在并类型匹配时返回 true。Returns true when present and type matched.</returns>
    internal static bool TryGetPlanetSystem<T>(this PlanetFactory factory, string systemId, out T system)
        where T : CorePlanetSystem
    {
        return PlanetLifecycleRuntime.TryGet(factory, systemId, out system);
    }
    /// <summary>按本模组的本地键查询星球系统。Finds this mod's planet system by local key.</summary>
    internal static bool TryGetPlanetSystem<T>(this ModContext mod, PlanetFactory target, string systemId, out T system) where T : CorePlanetSystem =>
        target.TryGetPlanetSystem((mod ?? throw new ArgumentNullException(nameof(mod))).LocalKey(systemId), out system);
}
