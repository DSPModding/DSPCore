using System;

namespace DSPCore;

/// <summary>为绑定模组创建统计来源。Creates statistics sources for the bound mod.</summary>
public static class ModContextStatistics
{
    /// <summary>从局部键创建带完整来源键的描述，尚未登记。Creates an unregistered descriptor with a qualified source key from a local key.</summary>
    public static VirtualStatSourceDescriptor CreateVirtualStatSource(this ModContext mod, string key, int starIndex, string displayNameKey)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return new VirtualStatSourceDescriptor(ModContext.QualifySimulationKey(mod.Guid, key), mod.Guid, starIndex, displayNameKey);
    }
}
