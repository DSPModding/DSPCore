using System.Collections.Generic;

namespace DSPCore;

/// <summary>登记虚拟工厂并访问游戏原生统计对象。Registers virtual factories and exposes native statistics.</summary>
public static class VirtualStats
{
    /// <summary>登记来源，键采用模组 GUID 加冒号与局部名称。Registers a source keyed by owner GUID, colon and local name.</summary>
    public static void Register(VirtualStatSourceDescriptor descriptor) => VirtualStatsRuntime.Register(descriptor);

    /// <summary>注销来源并释放当前统计，空键或未注册时返回 false。Unregisters a source and releases its statistics, returning false for a null or empty key or an unknown key.</summary>
    public static bool Unregister(string sourceKey) => VirtualStatsRuntime.Unregister(sourceKey);

    /// <summary>检查来源是否已登记，空键返回 false，包括当前星系中未挂载的来源。Checks registration even when the source is inactive in this galaxy and returns false for a null or empty key.</summary>
    public static bool IsRegistered(string sourceKey) => VirtualStatsRuntime.IsRegistered(sourceKey);

    /// <summary>返回当前注册来源的快照。Returns a snapshot of the registered sources.</summary>
    public static IReadOnlyList<VirtualStatSourceDescriptor> GetAll() => VirtualStatsRuntime.Sources.ToArray();

    /// <summary>按稳定键取得活动来源的天体编号，空键返回 false。Gets the virtual astro ID of an active source by stable key and returns false for a null or empty key.</summary>
    public static bool TryGetVirtualAstroId(string sourceKey, out int virtualAstroId)
    {
        virtualAstroId = 0;
        if (string.IsNullOrEmpty(sourceKey) || !VirtualStatsRuntime.ByKey.TryGetValue(sourceKey, out var entry)) return false;
        virtualAstroId = entry.Id;
        return true;
    }

    /// <summary>按稳定键取得当前工厂统计，空键返回 false。Gets live factory statistics by stable key and returns false for a null or empty key.</summary>
    public static bool TryGetFactoryStat(string sourceKey, out FactoryProductionStat stat)
    {
        stat = null!;
        if (string.IsNullOrEmpty(sourceKey) || !VirtualStatsRuntime.ByKey.TryGetValue(sourceKey, out var entry)) return false;
        stat = entry.Production;
        return true;
    }

    /// <summary>按虚拟天体编号取得工厂统计。Gets factory statistics by virtual astro ID.</summary>
    public static bool TryGetFactoryStatByVirtualAstroId(int virtualAstroId, out FactoryProductionStat stat)
    {
        stat = null!;
        if (!VirtualStatsRuntime.ById.TryGetValue(virtualAstroId, out var entry)) return false;
        stat = entry.Production;
        return true;
    }

    /// <summary>取得已启用的运输统计，空键返回 false。Gets enabled traffic statistics and returns false for a null or empty key.</summary>
    public static bool TryGetTrafficStat(string sourceKey, out AstroTrafficStat stat)
    {
        stat = null!;
        if (string.IsNullOrEmpty(sourceKey) || !VirtualStatsRuntime.ByKey.TryGetValue(sourceKey, out var entry)) return false;
        stat = entry.Traffic!;
        return stat != null;
    }
}
