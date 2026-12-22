using System;
using System.Threading;

namespace DSPCore;

/// <summary>为扩展建造栏与物品选择器提供库存视图。Provides an inventory view for extra build rows and the item picker.</summary>
internal static class InventoryDisplay
{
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

    /// <summary>为本模组登记库存查询，默认按数量大于零判断持有。Registers this mod's inventory queries, defaulting to a positive count for ownership.</summary>
    internal static bool RegisterInventoryDisplay(ModContext mod, Func<int, int> getItemCount, Func<int, bool>? hasAnyItem = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (getItemCount == null) throw new ArgumentNullException(nameof(getItemCount));
        lock (Gate)
        {
            if (provider != null && provider.Owner != mod.Guid) return false;
            provider = new Provider(mod.Guid, getItemCount, hasAnyItem ?? (id => getItemCount(id) > 0));
            return true;
        }
    }

    /// <summary>仅释放本模组登记的库存查询。Removes inventory queries owned by this mod only.</summary>
    internal static bool UnregisterInventoryDisplay(ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        lock (Gate)
        {
            if (provider == null || provider.Owner != mod.Guid) return false;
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

public static partial class ModExtensions
{
    /// <summary>登记建造栏与选择器的库存查询，默认按数量判断持有。Registers inventory lookups for the build bar and pickers, using the count for ownership by default.</summary>
    public static bool RegisterInventoryDisplay(this ModContext mod, Func<int, int> getItemCount, Func<int, bool>? hasAnyItem = null) =>
        InventoryDisplay.RegisterInventoryDisplay(mod, getItemCount, hasAnyItem);

    /// <summary>释放本模组登记的库存查询。Releases this mod's inventory lookup.</summary>
    public static bool UnregisterInventoryDisplay(this ModContext mod) => InventoryDisplay.UnregisterInventoryDisplay(mod);
}
