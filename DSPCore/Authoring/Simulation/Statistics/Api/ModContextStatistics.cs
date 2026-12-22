using System;
using System.Linq;

namespace DSPCore;

/// <summary>管理绑定模组的虚拟统计来源。Manages virtual statistics sources for the bound mod.</summary>
public static class ModContextStatistics
{
    /// <summary>以本地键登记恒星的虚拟统计来源，恒星下标从零开始。Registers a local statistics source for a zero-based star index.</summary>
    public static void RegisterVirtualStatSource(this ModContext mod, string key, int starIndex, string displayNameKey,
        Action<VirtualStatSourceOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (starIndex < 0) throw new ArgumentOutOfRangeException(nameof(starIndex));
        var sourceKey = ModContext.QualifySimulationKey(mod.Guid, key);
        var title = ModContext.RequireText(displayNameKey, nameof(displayNameKey));
        var options = new VirtualStatSourceOptions();
        configure?.Invoke(options);
        VirtualStatsRuntime.Register(new VirtualStatSourceDescriptor(sourceKey, mod.Guid, starIndex, title)
        {
            GetStorageCount = options.GetStorageCount,
            GetReferenceSpeed = options.GetReferenceSpeed,
            GetConsumeReferenceSpeed = options.GetConsumeReferenceSpeed,
            ItemIds = options.ItemIds == null ? null : Array.AsReadOnly(options.ItemIds.ToArray()),
            IncludeTraffic = options.IncludeTraffic,
            FacilityItemId = options.FacilityItemId
        });
    }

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
