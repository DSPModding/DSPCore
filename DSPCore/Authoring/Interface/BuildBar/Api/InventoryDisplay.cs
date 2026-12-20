using System;
using System.Threading;

namespace DSPCore;

/// <summary>为扩展建造栏与物品选择器提供库存视图。Provides an inventory view for extra build rows and the item picker.</summary>
public static class InventoryDisplay
{
    /// <summary>以当前模组身份登记库存查询。Registers inventory queries for the bound mod.</summary>
    public static bool RegisterInventoryDisplay(this ModContext mod, Func<int, int> count, Func<int, bool> owns) =>
        Register(mod.Guid, count, owns);

    /// <summary>释放当前模组登记的库存查询。Removes inventory queries owned by the bound mod.</summary>
    public static bool UnregisterInventoryDisplay(this ModContext mod) => Unregister(mod.Guid);

    private sealed class Provider(string owner, Func<int, int> count, Func<int, bool> owns)
    {
        internal readonly string Owner = owner;
        internal readonly Func<int, int> Count = count;
        internal readonly Func<int, bool> Owns = owns;
        private int warnedCount;
        private int warnedOwns;

        internal void WarnOnce(bool counting, Exception error)
        {
            ref int warned = ref (counting ? ref warnedCount : ref warnedOwns);
            if (Interlocked.Exchange(ref warned, 1) == 0)
                DspCore.Logger?.LogWarning($"InventoryDisplay {Owner} {(counting ? "count" : "owns")} failed: {error}");
        }
    }

    private static readonly object Gate = new();
    private static volatile Provider? provider;

    /// <summary>登记总数和持有判断，同一作者可更新，已有其他提供方时返回 false。Registers count and ownership queries. The same owner may update them, while a different owner gets false.</summary>
    public static bool Register(string ownerModGuid, Func<int, int> count, Func<int, bool> owns)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException(nameof(ownerModGuid));
        if (count == null) throw new ArgumentNullException(nameof(count));
        if (owns == null) throw new ArgumentNullException(nameof(owns));
        lock (Gate)
        {
            if (provider != null && provider.Owner != ownerModGuid) return false;
            provider = new Provider(ownerModGuid, count, owns);
            return true;
        }
    }

    /// <summary>仅允许当前提供方释放库存视图。Only the current owner can release the inventory view.</summary>
    public static bool Unregister(string ownerModGuid)
    {
        lock (Gate)
        {
            if (provider == null || provider.Owner != ownerModGuid) return false;
            provider = null;
            return true;
        }
    }

    internal static bool HasItem(int id)
    {
        var current = provider;
        if (current == null) return false;
        try { return current.Owns(id); }
        catch (Exception error)
        {
            current.WarnOnce(false, error);
            return false;
        }
    }

    internal static int? Count(int id)
    {
        var current = provider;
        if (current == null) return null;
        try { return current.Count(id); }
        catch (Exception error)
        {
            current.WarnOnce(true, error);
            return null;
        }
    }
}
