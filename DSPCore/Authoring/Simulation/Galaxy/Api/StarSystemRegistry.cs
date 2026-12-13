using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理恒星级系统描述。
/// Manages star-level system descriptors.
/// </summary>
public sealed class StarSystemRegistry
{
    private readonly Dictionary<string, StarSystemDescriptor> descriptors = new(StringComparer.Ordinal);
    private volatile IReadOnlyCollection<StarSystemDescriptor> snapshot = Array.Empty<StarSystemDescriptor>();

    /// <summary>
    /// 注册或替换恒星系统描述。
    /// Registers or replaces a star system descriptor.
    /// </summary>
    /// <param name="descriptor">系统描述。System descriptor.</param>
    public void Register(StarSystemDescriptor descriptor)
    {
        lock (descriptors)
        {
            descriptors[descriptor.SystemId] = descriptor;
            var next = new StarSystemDescriptor[descriptors.Count];
            descriptors.Values.CopyTo(next, 0);
            snapshot = Array.AsReadOnly(next);
        }
    }

    /// <summary>
    /// 获取所有恒星系统描述快照。
    /// Gets a snapshot of all star system descriptors.
    /// </summary>
    /// <returns>系统描述集合。System descriptor collection.</returns>
    public IReadOnlyCollection<StarSystemDescriptor> GetAll()
    {
        return snapshot;
    }
}
