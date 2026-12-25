using System;

namespace DSPCore;

public static partial class GameExtensions
{
    /// <summary>订阅星区更新后按银河的回调，释放句柄即可退订。Subscribes once per galaxy after a space sector tick until the handle is disposed.</summary>
    public static IDisposable OnGalaxyTick(this ModContext mod, Action<GalaxyData, long> handler) =>
        SimulationEvents.Subscribe(SimulationEvents.GalaxyTick, mod, handler);

    /// <summary>订阅星区更新后按恒星的回调，释放句柄即可退订。Subscribes once per star after a space sector tick until the handle is disposed.</summary>
    public static IDisposable OnStarTick(this ModContext mod, Action<StarData, long> handler) =>
        SimulationEvents.Subscribe(SimulationEvents.StarTick, mod, handler);


    /// <summary>使用无参构造函数注册恒星系统。Registers a star system with a parameterless constructor.</summary>
    internal static void RegisterStarSystem<TSystem>(this ModContext mod, string systemId)
        where TSystem : CoreStarSystem, new() => mod.RegisterStarSystem(systemId, static _ => new TSystem());

    /// <summary>使用自定义工厂注册恒星系统。Registers a star system with a custom factory.</summary>
    internal static void RegisterStarSystem(this ModContext mod, string systemId, Func<StarData, CoreStarSystem> factory) =>
        DspCore.StarSystems.Register(new StarSystemDescriptor(
            (mod ?? throw new ArgumentNullException(nameof(mod))).LocalKey(systemId), mod.Guid, factory));

    /// <summary>使用无参构造函数注册银河系统。Registers a galaxy system with a parameterless constructor.</summary>
    internal static void RegisterGalaxySystem<TSystem>(this ModContext mod, string systemId)
        where TSystem : CoreGalaxySystem, new() => mod.RegisterGalaxySystem(systemId, static _ => new TSystem());

    /// <summary>使用自定义工厂注册银河系统。Registers a galaxy system with a custom factory.</summary>
    internal static void RegisterGalaxySystem(this ModContext mod, string systemId, Func<GalaxyData, CoreGalaxySystem> factory) =>
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor(
            (mod ?? throw new ArgumentNullException(nameof(mod))).LocalKey(systemId), mod.Guid, factory));

    /// <summary>按恒星实例和系统 ID 查询已创建的恒星系统。Looks up an existing system by star instance and system ID.</summary>
    internal static bool TryGetStarSystem<T>(this StarData star, string systemId, out T system) where T : CoreStarSystem =>
        GalaxyLifecycleRuntime.TryGetStar(star, systemId, out system);

    /// <summary>按银河实例和系统 ID 查询已创建的银河系统。Looks up an existing system by galaxy instance and system ID.</summary>
    internal static bool TryGetGalaxySystem<T>(this GalaxyData galaxy, string systemId, out T system) where T : CoreGalaxySystem =>
        GalaxyLifecycleRuntime.TryGetGalaxy(galaxy, systemId, out system);
    /// <summary>按本模组的本地键查询银河系统。Finds this mod's galaxy system by local key.</summary>
    internal static bool TryGetGalaxySystem<T>(this ModContext mod, GalaxyData target, string systemId, out T system) where T : CoreGalaxySystem =>
        target.TryGetGalaxySystem((mod ?? throw new ArgumentNullException(nameof(mod))).LocalKey(systemId), out system);

    /// <summary>按本模组的本地键查询恒星系统。Finds this mod's star system by local key.</summary>
    internal static bool TryGetStarSystem<T>(this ModContext mod, StarData target, string systemId, out T system) where T : CoreStarSystem =>
        target.TryGetStarSystem((mod ?? throw new ArgumentNullException(nameof(mod))).LocalKey(systemId), out system);
}
