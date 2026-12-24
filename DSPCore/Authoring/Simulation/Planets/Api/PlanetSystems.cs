using System;

namespace DSPCore;

public static partial class GameExtensions
{
    /// <summary>使用无参构造函数注册星球系统。Registers a planet system with a parameterless constructor.</summary>
    public static void RegisterPlanetSystem<TSystem>(this ModContext mod, string systemId)
        where TSystem : CorePlanetSystem, new() => mod.RegisterPlanetSystem(systemId, static _ => new TSystem());

    /// <summary>使用自定义工厂注册星球系统。Registers a planet system with a custom factory.</summary>
    public static void RegisterPlanetSystem(this ModContext mod, string systemId, Func<PlanetFactory, CorePlanetSystem> factory) =>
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
    public static bool TryGetPlanetSystem<T>(this PlanetFactory factory, string systemId, out T system)
        where T : CorePlanetSystem
    {
        return PlanetLifecycleRuntime.TryGet(factory, systemId, out system);
    }
    /// <summary>按本模组的本地键查询星球系统。Finds this mod's planet system by local key.</summary>
    public static bool TryGetPlanetSystem<T>(this ModContext mod, PlanetFactory target, string systemId, out T system) where T : CorePlanetSystem =>
        target.TryGetPlanetSystem((mod ?? throw new ArgumentNullException(nameof(mod))).LocalKey(systemId), out system);
}
