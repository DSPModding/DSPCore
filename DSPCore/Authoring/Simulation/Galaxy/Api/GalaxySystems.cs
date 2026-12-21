using System;

namespace DSPCore;

/// <summary>
/// 恒星和银河系统能力的短入口。
/// Short entry point for star and galaxy system capabilities.
/// </summary>
public static class GalaxySystems
{
    /// <summary>使用无参构造函数注册恒星系统。Registers a star system with a parameterless constructor.</summary>
    public static void RegisterStarSystem<TSystem>(this ModContext mod, string systemId)
        where TSystem : CoreStarSystem, new() => mod.RegisterStarSystem(systemId, static _ => new TSystem());

    /// <summary>使用自定义工厂注册恒星系统。Registers a star system with a custom factory.</summary>
    public static void RegisterStarSystem(this ModContext mod, string systemId, Func<StarData, CoreStarSystem> factory) =>
        DspCore.StarSystems.Register(new StarSystemDescriptor(systemId,
            mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), factory));

    /// <summary>使用无参构造函数注册银河系统。Registers a galaxy system with a parameterless constructor.</summary>
    public static void RegisterGalaxySystem<TSystem>(this ModContext mod, string systemId)
        where TSystem : CoreGalaxySystem, new() => mod.RegisterGalaxySystem(systemId, static _ => new TSystem());

    /// <summary>使用自定义工厂注册银河系统。Registers a galaxy system with a custom factory.</summary>
    public static void RegisterGalaxySystem(this ModContext mod, string systemId, Func<GalaxyData, CoreGalaxySystem> factory) =>
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor(systemId,
            mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), factory));

    /// <summary>按恒星实例和系统 ID 查询已创建的恒星系统。Looks up an existing system by star instance and system ID.</summary>
    public static bool TryGetStarSystem<T>(this StarData star, string systemId, out T system) where T : CoreStarSystem =>
        GalaxyLifecycleRuntime.TryGetStar(star, systemId, out system);

    /// <summary>按银河实例和系统 ID 查询已创建的银河系统。Looks up an existing system by galaxy instance and system ID.</summary>
    public static bool TryGetGalaxySystem<T>(this GalaxyData galaxy, string systemId, out T system) where T : CoreGalaxySystem =>
        GalaxyLifecycleRuntime.TryGetGalaxy(galaxy, systemId, out system);
}
