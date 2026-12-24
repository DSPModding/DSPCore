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
    private readonly Dictionary<(string Owner, string Id), int> positions = new();
    private readonly List<TabRegistration> tabs = new();
    private int nextCustomSlot = TabSlot.FirstCustomValue;
    private int version;

    internal int Version => version;

    internal bool Contains(TabSlot page) => page.Value is 1 or 2 || tabs.Any(tab => tab.Slot == page);

    internal static string NormalizeLocalId(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.IndexOf(':') >= 0)
            throw new ArgumentException("A local tab id must be nonempty and cannot contain ':'.", nameof(id));
        return id.Trim();
    }

    internal bool TryAdopt(CoreTabDescriptor descriptor, int slot)
    {
        if (slot < TabSlot.FirstCustomValue || slot > int.MaxValue / 10000 ||
            string.IsNullOrWhiteSpace(descriptor.Id) || descriptor.Id != descriptor.Id.Trim() ||
            string.IsNullOrWhiteSpace(descriptor.OwnerModGuid)) return false;
        // Imported IDs can contain colons. Keep them intact under the legacy owner.
        var key = (descriptor.OwnerModGuid.Trim(), descriptor.Id);
        if (positions.TryGetValue(key, out var position))
            return tabs[position].Slot.Value == slot && tabs[position].Descriptor == descriptor;
        if (tabs.Any(tab => tab.Slot.Value == slot)) return false;
        positions.Add(key, tabs.Count);
        tabs.Add(new TabRegistration(descriptor, new TabSlot(slot)));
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

        var id = NormalizeLocalId(descriptor.Id);
        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
        {
            throw new ArgumentException("Tab owner mod GUID cannot be empty.", nameof(descriptor));
        }

        var owner = descriptor.OwnerModGuid.Trim();
        var key = (owner, id);
        if (positions.TryGetValue(key, out var position))
        {
            var existing = tabs[position];
            tabs[position] = new TabRegistration(descriptor, existing.Slot);
            version++;
            return existing.Slot;
        }

        nextCustomSlot = LegacyCoexistenceRuntime.GetNextAvailableTabSlot(nextCustomSlot);
        var slot = new TabSlot(nextCustomSlot++);
        positions.Add(key, tabs.Count);
        tabs.Add(new TabRegistration(descriptor, slot));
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
        var separator = trimmed.IndexOf(':');
        if (separator >= 0)
        {
            return TryGetExact(trimmed.Substring(0, separator), trimmed.Substring(separator + 1), out slot);
        }

        TabSlot? match = null;
        foreach (var pair in positions)
        {
            if (pair.Key.Id != trimmed) continue;
            if (match.HasValue) return false;
            match = tabs[pair.Value].Slot;
        }

        slot = match.GetValueOrDefault();
        return match.HasValue;
    }

    internal bool TryGetSlot(string ownerModGuid, string id, out TabSlot slot)
    {
        slot = default;
        if (string.IsNullOrWhiteSpace(ownerModGuid) || string.IsNullOrWhiteSpace(id)) return false;
        return TryGetExact(ownerModGuid.Trim(), id.Trim(), out slot);
    }

    private bool TryGetExact(string owner, string id, out TabSlot slot)
    {
        slot = default;
        if (!positions.TryGetValue((owner, id), out var position)) return false;
        slot = tabs[position].Slot;
        return true;
    }

    /// <summary>
    /// 按首次注册顺序获取分页快照。
    /// Gets a snapshot of tabs in first registration order.
    /// </summary>
    public IReadOnlyList<CoreTabDescriptor> GetAll() => tabs.Select(item => item.Descriptor).ToArray();

    internal IReadOnlyList<TabRegistration> GetRegistrations() => tabs.ToArray();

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
