using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理恒星级系统描述。
/// Manages star-level system descriptors.
/// </summary>
internal sealed class StarSystemRegistry
{
    internal readonly LocalKeyIndex Keys = new();
    private readonly Dictionary<string, StarSystemDescriptor> descriptors = new(StringComparer.Ordinal);
    private volatile IReadOnlyCollection<StarSystemDescriptor> snapshot = Array.Empty<StarSystemDescriptor>();

    /// <summary>
    /// 注册或替换同一模组的恒星系统描述；系统 ID 被其他模组占用时抛出异常。
    /// Registers or replaces a star system descriptor for the same owner; throws when another mod already owns the system ID.
    /// </summary>
    /// <param name="descriptor">系统描述。System descriptor.</param>
    public void Register(StarSystemDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.SystemId))
        {
            throw new ArgumentException("System id cannot be empty.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
        {
            throw new ArgumentException("System owner mod GUID cannot be empty.", nameof(descriptor));
        }

        if (descriptor.Factory == null)
        {
            throw new ArgumentException("System factory cannot be null.", nameof(descriptor));
        }

        lock (descriptors)
        {
            if (descriptors.TryGetValue(descriptor.SystemId, out var existing) &&
                !string.Equals(existing.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Star system '{descriptor.SystemId}' belongs to '{existing.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            }

            Keys.Register(descriptor.SystemId);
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
