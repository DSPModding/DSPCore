using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理图标资源注册、查找和 fallback。
/// Manages icon resource registration, lookup, and fallback.
/// </summary>
internal sealed class IconSetRegistry
{
    private readonly object syncRoot = new();
    private readonly Dictionary<string, IconDescriptor> icons = new(StringComparer.Ordinal);

    /// <summary>
    /// 注册一个图标描述；同一模组重复注册同一 ID 会替换旧描述，其他模组占用该 ID 时抛出异常。
    /// Registers an icon descriptor; the same mod replaces its existing ID while another mod owning the ID throws.
    /// </summary>
    /// <param name="descriptor">图标描述。Icon descriptor.</param>
    internal void Register(IconDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.Id))
        {
            throw new ArgumentException("Icon id cannot be empty.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
        {
            throw new ArgumentException("Icon owner mod GUID cannot be empty.", nameof(descriptor));
        }

        lock (syncRoot)
        {
            if (icons.TryGetValue(descriptor.Id, out var existing) &&
                !string.Equals(existing.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Icon '{descriptor.Id}' belongs to '{existing.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            }

            icons[descriptor.Id] = descriptor;
        }
    }

    /// <summary>
    /// 尝试按图标 ID 获取图标描述；空 ID 返回 false。
    /// Tries to get an icon descriptor by icon id; returns false for an empty id.
    /// </summary>
    /// <param name="id">图标 ID。Icon id.</param>
    /// <param name="descriptor">返回的图标描述。Returned icon descriptor.</param>
    /// <returns>找到图标时返回 true。Returns true when the icon exists.</returns>
    internal bool TryGet(string id, out IconDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        lock (syncRoot)
        {
            var found = icons.TryGetValue(id, out var value);
            descriptor = value!;
            return found;
        }
    }

    /// <summary>
    /// 获取所有图标描述。
    /// Gets all icon descriptors.
    /// </summary>
    /// <returns>图标描述快照。Snapshot of icon descriptors.</returns>
    internal IReadOnlyCollection<IconDescriptor> GetAll()
    {
        lock (syncRoot)
        {
            return new List<IconDescriptor>(icons.Values);
        }
    }
}
