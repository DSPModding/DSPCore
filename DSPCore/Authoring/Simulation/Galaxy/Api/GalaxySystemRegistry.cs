using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理银河级系统描述。
/// Manages galaxy-level system descriptors.
/// </summary>
internal sealed class GalaxySystemRegistry
{
    internal readonly LocalKeyIndex Keys = new();
    private readonly Dictionary<string, GalaxySystemDescriptor> descriptors = new(StringComparer.Ordinal);
    private volatile IReadOnlyCollection<GalaxySystemDescriptor> snapshot = Array.Empty<GalaxySystemDescriptor>();

    /// <summary>
    /// 注册或替换同一模组的银河系统描述；系统 ID 被其他模组占用时抛出异常。
    /// Registers or replaces a galaxy system descriptor for the same owner; throws when another mod already owns the system ID.
    /// </summary>
    /// <param name="descriptor">系统描述。System descriptor.</param>
    public void Register(GalaxySystemDescriptor descriptor)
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
                    $"Galaxy system '{descriptor.SystemId}' belongs to '{existing.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            }

            Keys.Register(descriptor.SystemId);
            descriptors[descriptor.SystemId] = descriptor;
            var next = new GalaxySystemDescriptor[descriptors.Count];
            descriptors.Values.CopyTo(next, 0);
            snapshot = Array.AsReadOnly(next);
        }
    }

    /// <summary>
    /// 获取所有银河系统描述快照。
    /// Gets a snapshot of all galaxy system descriptors.
    /// </summary>
    /// <returns>系统描述集合。System descriptor collection.</returns>
    public IReadOnlyCollection<GalaxySystemDescriptor> GetAll()
    {
        return snapshot;
    }
}
