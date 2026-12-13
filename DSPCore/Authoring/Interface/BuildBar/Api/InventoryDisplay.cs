using System;

namespace DSPCore;

/// <summary>为扩展建造栏与物品选择器提供库存视图。Provides an inventory view for extra build rows and the item picker.</summary>
public static class InventoryDisplay
{
    private static string? owner;
    private static Func<int, int>? getCount;
    private static Func<int, bool>? hasItem;

    /// <summary>登记总数和持有判断，同一作者可更新，已有其他提供方时返回 false。Registers count and ownership queries. The same owner may update them, while a different owner gets false.</summary>
    public static bool Register(string ownerModGuid, Func<int, int> count, Func<int, bool> owns)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException(nameof(ownerModGuid));
        if (count == null) throw new ArgumentNullException(nameof(count));
        if (owns == null) throw new ArgumentNullException(nameof(owns));
        if (owner != null && owner != ownerModGuid) return false;
        owner = ownerModGuid;
        getCount = count;
        hasItem = owns;
        return true;
    }

    internal static bool HasItem(int id) => hasItem?.Invoke(id) == true;
    internal static int? Count(int id) => getCount?.Invoke(id);
}
