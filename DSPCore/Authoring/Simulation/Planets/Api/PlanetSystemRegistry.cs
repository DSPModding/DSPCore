using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理作者注册的星球系统描述。
/// Manages author-registered planet system descriptors.
/// </summary>
internal sealed class PlanetSystemRegistry
{
    internal readonly LocalKeyIndex Keys = new();
    private readonly object syncRoot = new();
    private readonly Dictionary<string, PlanetSystemDescriptor> descriptors = new(StringComparer.Ordinal);
    private volatile PlanetSystemDescriptor[] snapshot = Array.Empty<PlanetSystemDescriptor>();
    private volatile IReadOnlyCollection<PlanetSystemDescriptor> view = Array.AsReadOnly(Array.Empty<PlanetSystemDescriptor>());

    internal bool IsEmpty => snapshot.Length == 0;

    /// <summary>
    /// 注册或替换同一模组的星球系统描述；系统 ID 被其他模组占用时抛出异常。
    /// Registers or replaces a planet system descriptor for the same owner; throws when another mod already owns the system ID.
    /// </summary>
    /// <param name="descriptor">系统描述。System descriptor.</param>
    public void Register(PlanetSystemDescriptor descriptor)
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

        lock (syncRoot)
        {
            if (descriptors.TryGetValue(descriptor.SystemId, out var existing) &&
                !string.Equals(existing.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Planet system '{descriptor.SystemId}' belongs to '{existing.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            }

            Keys.Register(descriptor.SystemId);
            descriptors[descriptor.SystemId] = descriptor;
            var next = new PlanetSystemDescriptor[descriptors.Count];
            descriptors.Values.CopyTo(next, 0);
            snapshot = next;
            view = Array.AsReadOnly(next);
        }
    }

    /// <summary>
    /// 尝试读取系统描述；空 ID 返回 false。
    /// Tries to get a system descriptor; returns false for an empty ID.
    /// </summary>
    /// <param name="systemId">系统 ID。System ID.</param>
    /// <param name="descriptor">系统描述。System descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryGet(string systemId, out PlanetSystemDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(systemId))
        {
            return false;
        }

        lock (syncRoot)
        {
            var found = descriptors.TryGetValue(Keys.Resolve(systemId), out var value);
            descriptor = value!;
            return found;
        }
    }

    /// <summary>
    /// 获取所有系统描述快照。
    /// Gets a snapshot of all system descriptors.
    /// </summary>
    /// <returns>系统描述集合。System descriptor collection.</returns>
    public IReadOnlyCollection<PlanetSystemDescriptor> GetAll()
    {
        return view;
    }

    internal PlanetSystemDescriptor[] GetSnapshot()
    {
        return snapshot;
    }
}
