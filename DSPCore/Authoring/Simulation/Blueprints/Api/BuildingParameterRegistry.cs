using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理蓝图和复制粘贴参数块适配器。
/// Manages blueprint and copy-paste parameter block adapters.
/// </summary>
internal sealed class BuildingParameterRegistry
{
    internal readonly LocalKeyIndex Keys = new();
    private readonly object syncRoot = new();
    private readonly Dictionary<string, BuildingParameterDescriptor> descriptors = new(StringComparer.Ordinal);
    private volatile BuildingParameterDescriptor[] snapshot = Array.Empty<BuildingParameterDescriptor>();

    internal bool IsEmpty => snapshot.Length == 0;

    /// <summary>
    /// 注册或替换参数块适配器。
    /// Registers or replaces a parameter block adapter.
    /// </summary>
    /// <param name="descriptor">参数块描述。Parameter block descriptor.</param>
    public void Register(BuildingParameterDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (descriptor.Copy == null || descriptor.Paste == null)
            throw new ArgumentException("Building parameter blocks require copy and paste callbacks.", nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.BlockId))
        {
            throw new ArgumentException("Building parameter block id cannot be empty.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
            throw new ArgumentException("Building parameter blocks require an owner GUID.", nameof(descriptor));

        lock (syncRoot)
        {
            if (descriptors.TryGetValue(descriptor.BlockId, out var previous) && previous.OwnerModGuid != descriptor.OwnerModGuid)
                throw new InvalidOperationException($"Block '{descriptor.BlockId}' belongs to '{previous.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            Keys.Register(descriptor.BlockId);
            descriptors[descriptor.BlockId] = descriptor;
            var next = new BuildingParameterDescriptor[descriptors.Count];
            descriptors.Values.CopyTo(next, 0);
            snapshot = next;
        }
    }

    /// <summary>
    /// 尝试读取参数块适配器。
    /// Tries to get a parameter block adapter.
    /// </summary>
    /// <param name="blockId">参数块 ID。Block ID.</param>
    /// <param name="descriptor">参数块描述。Parameter block descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryGet(string blockId, out BuildingParameterDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(blockId)) return false;
        lock (syncRoot)
        {
            var found = descriptors.TryGetValue(Keys.Resolve(blockId.Trim()), out var value);
            descriptor = value!;
            return found;
        }
    }

    /// <summary>
    /// 获取所有参数块适配器快照。
    /// Gets a snapshot of all parameter block adapters.
    /// </summary>
    /// <returns>参数块描述集合。Parameter block descriptor collection.</returns>
    public IReadOnlyCollection<BuildingParameterDescriptor> GetAll()
    {
        return snapshot;
    }

    internal BuildingParameterDescriptor[] GetSnapshot()
    {
        return snapshot;
    }
}
