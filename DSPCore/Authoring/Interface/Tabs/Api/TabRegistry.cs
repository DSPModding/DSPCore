using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理作者声明的分页，并由运行时适配到多个游戏界面。
/// Manages author-declared tabs and lets runtime adapters project them into game UIs.
/// </summary>
internal sealed class TabRegistry
{
    private readonly Dictionary<(string Owner, string Id), TabRegistration> tabs = new();
    private int nextCustomSlot = TabSlot.FirstCustomValue;
    private int version;

    internal int Version => version;

    internal bool TryAdopt(CoreTabDescriptor descriptor, int slot)
    {
        if (slot < TabSlot.FirstCustomValue || slot > int.MaxValue / 10000 ||
            string.IsNullOrWhiteSpace(descriptor.Id) || descriptor.Id != descriptor.Id.Trim() ||
            string.IsNullOrWhiteSpace(descriptor.OwnerModGuid)) return false;
        var key = (descriptor.OwnerModGuid, descriptor.Id);
        if (tabs.TryGetValue(key, out var existing)) return existing.Slot.Value == slot && existing.Descriptor == descriptor;
        if (tabs.Values.Any(tab => tab.Slot.Value == slot)) return false;
        tabs.Add(key, new TabRegistration(descriptor, new TabSlot(slot)));
        nextCustomSlot = Math.Max(nextCustomSlot, slot + 1);
        version++;
        return true;
    }

    /// <summary>
    /// 注册一个分页；同一模组的同一 ID 会替换描述但保留原槽位，不同模组的同名 ID 各自分配独立槽位。
    /// Registers a tab; the same mod and id replaces the descriptor while keeping its slot, and different mods with the same id receive separate slots.
    /// </summary>
    /// <param name="descriptor">分页描述。Tab descriptor.</param>
    /// <returns>分配给该分页的槽位。Slot assigned to this tab.</returns>
    public TabSlot AddTab(CoreTabDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.Id))
        {
            throw new ArgumentException("Tab id cannot be empty.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
        {
            throw new ArgumentException("Tab owner mod GUID cannot be empty.", nameof(descriptor));
        }

        var owner = descriptor.OwnerModGuid.Trim();
        var id = descriptor.Id.Trim();
        var key = (owner, id);
        if (tabs.TryGetValue(key, out var existing))
        {
            tabs[key] = new TabRegistration(descriptor, existing.Slot);
            version++;
            return existing.Slot;
        }

        nextCustomSlot = LegacyCoexistenceRuntime.GetNextAvailableTabSlot(nextCustomSlot);
        var slot = new TabSlot(nextCustomSlot++);
        tabs[key] = new TabRegistration(descriptor, slot);
        LegacyCoexistenceRuntime.ReserveTabSlotInCommonApi(owner + ":" + id, slot.Value);
        version++;
        return slot;
    }

    /// <summary>
    /// 尝试获取已注册分页的槽位；传入短 ID 时仅在唯一匹配时成功，重复短 ID 可使用 <c>ownerModGuid:id</c> 唯一标识查找。
    /// Tries to get the slot assigned to a registered tab; a short id succeeds only when unique, while duplicated short ids can be resolved with the <c>ownerModGuid:id</c> unique identifier.
    /// </summary>
    /// <param name="id">分页 ID 或 <c>ownerModGuid:id</c> 唯一标识。Tab id or <c>ownerModGuid:id</c> unique identifier.</param>
    /// <param name="slot">分页槽位。Tab slot.</param>
    /// <returns>找到唯一匹配时返回 true。True when a unique match is found.</returns>
    public bool TryGetSlot(string id, out TabSlot slot)
    {
        slot = default;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        var trimmed = id.Trim();
        TabRegistration? match = null;
        var shortMatchCount = 0;
        foreach (var registration in tabs.Values)
        {
            if (!string.Equals(registration.Descriptor.Id.Trim(), trimmed, StringComparison.Ordinal))
            {
                continue;
            }

            match = registration;
            shortMatchCount++;
        }

        if (shortMatchCount == 1)
        {
            slot = match.GetValueOrDefault().Slot;
            return true;
        }

        if (shortMatchCount > 1)
        {
            return false;
        }

        foreach (var registration in tabs.Values)
        {
            var owner = registration.Descriptor.OwnerModGuid.Trim();
            var shortId = registration.Descriptor.Id.Trim();
            if (!string.Equals(owner + ":" + shortId, trimmed, StringComparison.Ordinal))
            {
                continue;
            }

            if (match != null)
            {
                return false;
            }

            match = registration;
        }

        if (match == null)
        {
            return false;
        }

        slot = match.GetValueOrDefault().Slot;
        return true;
    }

    internal bool TryGetSlot(string ownerModGuid, string id, out TabSlot slot)
    {
        slot = default;
        if (string.IsNullOrWhiteSpace(ownerModGuid) || string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        if (tabs.TryGetValue((ownerModGuid.Trim(), id.Trim()), out var registration))
        {
            slot = registration.Slot;
            return true;
        }

        return TryGetSlot(id, out slot);
    }

    /// <summary>
    /// 获取所有分页，按排序值、ID 和所属模组 GUID 排序。
    /// Gets all tabs ordered by sort order, id, and owner mod GUID.
    /// </summary>
    /// <returns>分页描述快照。Snapshot of tab descriptors.</returns>
    public IReadOnlyList<CoreTabDescriptor> GetAll()
    {
        return tabs.Values
            .Select(item => item.Descriptor)
            .OrderBy(item => item.Order)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ThenBy(item => item.OwnerModGuid, StringComparer.Ordinal)
            .ToArray();
    }

    internal IReadOnlyList<TabRegistration> GetRegistrations()
    {
        return tabs.Values
            .OrderBy(item => item.Descriptor.Order)
            .ThenBy(item => item.Descriptor.Id, StringComparer.Ordinal)
            .ThenBy(item => item.Descriptor.OwnerModGuid, StringComparer.Ordinal)
            .ToArray();
    }

    internal readonly struct TabRegistration
    {
        public TabRegistration(CoreTabDescriptor descriptor, TabSlot slot)
        {
            Descriptor = descriptor;
            Slot = slot;
        }

        public CoreTabDescriptor Descriptor { get; }

        public TabSlot Slot { get; }

        internal string UniqueId => Descriptor.OwnerModGuid.Trim() + ":" + Descriptor.Id.Trim();
    }
}
