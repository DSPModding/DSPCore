using System;

namespace DSPCore;

/// <summary>管理绑定模组的虚拟统计来源。Manages virtual statistics sources for the bound mod.</summary>
public static class ModContextStatistics
{
    /// <summary>从局部键创建带完整来源键的描述，尚未登记。Creates an unregistered descriptor with a qualified source key from a local key.</summary>
    public static VirtualStatSourceDescriptor CreateVirtualStatSource(this ModContext mod, string key, int starIndex, string displayNameKey)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return new VirtualStatSourceDescriptor(ModContext.QualifySimulationKey(mod.Guid, key), mod.Guid, starIndex,
            ModContext.RequireText(displayNameKey, nameof(displayNameKey)));
    }

    /// <summary>登记本模组创建的虚拟统计来源。Registers a virtual statistics source created by this mod.</summary>
    public static void RegisterVirtualStatSource(this ModContext mod, VirtualStatSourceDescriptor descriptor)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (descriptor.OwnerModGuid != mod.Guid) throw new ArgumentException("Source must belong to the bound mod.", nameof(descriptor));
        VirtualStatsRuntime.Register(descriptor);
    }

    /// <summary>按恒星下标登记带库存和参考速度的来源。Registers a source with storage and reference speed by star index.</summary>
    public static void RegisterVirtualStatSource(this ModContext mod, string key, int starIndex, string displayNameKey,
        Func<int, long>? getStorageCount = null, Func<int, double>? getReferenceSpeed = null) =>
        mod.RegisterVirtualStatSource(mod.CreateVirtualStatSource(key, starIndex, displayNameKey) with
        {
            GetStorageCount = getStorageCount,
            GetReferenceSpeed = getReferenceSpeed
        });

    /// <summary>按局部键注销本模组的来源并释放统计对象。Unregisters this mod's source by local key and releases its statistics.</summary>
    public static bool UnregisterVirtualStatSource(this ModContext mod, string key) =>
        VirtualStatsRuntime.Unregister(SourceKey(mod, key));

    /// <summary>按局部键查找本模组当前的生产统计。Looks up this mod's active production statistics by local key.</summary>
    public static bool TryGetVirtualFactoryStat(this ModContext mod, string key, out FactoryProductionStat stat) =>
        VirtualStats.TryGetFactoryStat(SourceKey(mod, key), out stat);

    /// <summary>按局部键查找本模组已启用的运输统计。Looks up this mod's enabled traffic statistics by local key.</summary>
    public static bool TryGetVirtualTrafficStat(this ModContext mod, string key, out AstroTrafficStat stat) =>
        VirtualStats.TryGetTrafficStat(SourceKey(mod, key), out stat);

    private static string SourceKey(ModContext mod, string key)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return VirtualStatsRuntime.ResolveSourceKey(mod.Guid, key);
    }
}
