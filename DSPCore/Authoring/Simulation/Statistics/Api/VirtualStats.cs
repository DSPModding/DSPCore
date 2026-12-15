using System.Collections.Generic;

namespace DSPCore;

/// <summary>登记虚拟工厂并访问游戏原生统计对象。Registers virtual factories and exposes native statistics.</summary>
public static class VirtualStats
{
    /// <summary>登记来源，键采用模组 GUID 加冒号与局部名称。Registers a source keyed by owner GUID, colon and local name.</summary>
    public static void Register(VirtualStatSourceDescriptor descriptor) => VirtualStatsRuntime.Register(descriptor);

    /// <summary>注销来源并释放当前统计，未注册时返回 false。Unregisters a source and releases its statistics, returning false for an unknown key.</summary>
    public static bool Unregister(string sourceKey) => VirtualStatsRuntime.Unregister(sourceKey);

    /// <summary>检查来源是否已登记，包括当前星系中未挂载的来源。Checks registration even when the source is inactive in this galaxy.</summary>
    public static bool IsRegistered(string sourceKey) => VirtualStatsRuntime.IsRegistered(sourceKey);

    /// <summary>返回当前注册的来源。Lists registered sources.</summary>
    public static IReadOnlyList<VirtualStatSourceDescriptor> GetAll() => VirtualStatsRuntime.Sources.AsReadOnly();

    /// <summary>按稳定键取得活动来源的天体编号。Gets the virtual astro ID of an active source by stable key.</summary>
    public static bool TryGetVirtualAstroId(string sourceKey, out int virtualAstroId)
    {
        bool found = VirtualStatsRuntime.ByKey.TryGetValue(sourceKey, out var entry);
        virtualAstroId = entry?.Id ?? 0;
        return found;
    }

    /// <summary>按稳定键取得当前工厂统计。Gets live factory statistics by stable key.</summary>
    public static bool TryGetFactoryStat(string sourceKey, out FactoryProductionStat stat)
    {
        bool found = VirtualStatsRuntime.ByKey.TryGetValue(sourceKey, out var entry);
        stat = entry?.Production!;
        return found;
    }

    /// <summary>按虚拟天体编号取得工厂统计。Gets factory statistics by virtual astro ID.</summary>
    public static bool TryGetFactoryStatByVirtualAstroId(int virtualAstroId, out FactoryProductionStat stat)
    {
        bool found = VirtualStatsRuntime.ById.TryGetValue(virtualAstroId, out var entry);
        stat = entry?.Production!;
        return found;
    }

    /// <summary>取得已启用的运输统计。Gets enabled traffic statistics.</summary>
    public static bool TryGetTrafficStat(string sourceKey, out AstroTrafficStat stat)
    {
        VirtualStatsRuntime.ByKey.TryGetValue(sourceKey, out var entry);
        stat = entry?.Traffic!;
        return stat != null;
    }
}
