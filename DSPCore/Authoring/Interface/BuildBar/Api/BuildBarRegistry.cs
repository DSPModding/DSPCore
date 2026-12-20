using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理按分类排布的物品、固定槽位绑定和玩家覆盖。
/// Manages grouped items, fixed build bar bindings and player overrides.
/// </summary>
public sealed class BuildBarRegistry
{
    private readonly Dictionary<BuildBarSlot, int> bindings = new();
    private readonly Dictionary<BuildBarSlot, int> playerOverrides = new();
    private readonly List<DeferredBuildBarBinding> deferredBindings = new();
    private int pendingDeferredBindingCount;
    private Dictionary<BuildBarSlot, int>? cachedEffectiveBindings;
    // Match the bounds projected by BuildBarRuntime: row 1 uses the vanilla
    // UIBuildMenu.protos table, while extended rows use the capped button pool.
    internal const int MaxVanillaCategory = 15;
    internal const int MaxExtendedCategory = 9;
    internal const int MaxButtonIndex = 12;
    internal const int MaxProjectedRow = 64;
    private int cachedMaxRow = 1;
    private int version;
    private bool materializingDeferredBindings;

    private List<(string Owner, int Category, ItemProto Item)>? declarations = new();
    private bool declarationsClosed;
    private const int GroupWidth = 10;

    internal bool DeclareItem(string owner, int category, ItemProto item)
    {
        if (declarationsClosed || declarations == null || item == null || category < 1 || category > MaxExtendedCategory)
            return false;
        declarations.Add((owner, category, item));
        return true;
    }

    internal bool CloseDeclarations()
    {
        if (declarationsClosed) return false;
        declarationsClosed = true;
        if (declarations?.Count == 0) declarations = null;
        return NeedsLayout;
    }

    internal bool NeedsLayout => declarationsClosed && declarations != null;

    internal void PlaceGroups(Dictionary<BuildBarSlot, int> vanilla)
    {
        if (!NeedsLayout || materializingDeferredBindings) return;
        var pending = declarations!;
        declarations = null;
        MaterializeDeferredBindings();
        var occupied = new bool[MaxExtendedCategory + 1, MaxProjectedRow + 1, GroupWidth + 1];
        foreach (var slot in vanilla.Keys.Concat(bindings.Keys).Concat(playerOverrides.Keys).Concat(deferredBindings.Select(x => x.Slot)))
        {
            if (slot.Category <= MaxExtendedCategory && slot.Index <= GroupWidth)
                occupied[slot.Category, slot.Row, slot.Index] = true;
        }
        var placed = new HashSet<(int Category, int Id)>();
        foreach (var pair in vanilla.Concat(bindings)) placed.Add((pair.Key.Category, pair.Value));

        var groups = new List<(int Category, string Owner, List<int> Items)>();
        foreach (var author in pending.GroupBy(x => (x.Category, x.Owner)).OrderBy(x => x.Key.Owner, StringComparer.Ordinal))
        {
            var (category, owner) = author.Key;
            var items = new List<int>(GroupWidth);
            foreach (var id in author.Select(x => x.Item.ID).OrderBy(id => id))
            {
                if (id <= 0 || id >= 12000 || LDB.items.Select(id) == null)
                {
                    DspCore.Logger?.LogWarning($"Build bar item {id} from {owner} is missing in category {category}.");
                    continue;
                }
                if (!placed.Add((category, id))) continue;
                if (items.Count == GroupWidth) items = new List<int>(GroupWidth);
                if (items.Count == 0) groups.Add((category, owner, items));
                items.Add(id);
            }
        }

        // Stable sorting keeps full groups in ID order and resolves ties by owner.
        var before = bindings.Count;
        foreach (var group in groups.OrderByDescending(x => x.Items.Count))
        {
            if (!TryPlaceGroup(group.Category, group.Items, occupied))
                DspCore.Logger?.LogWarning($"No contiguous build bar space for {group.Owner} in category {group.Category} ({group.Items.Count} items).");
        }
        if (bindings.Count != before) InvalidateCache();
    }

    private bool TryPlaceGroup(int category, List<int> items, bool[,,] occupied)
    {
        for (var row = 1; row <= MaxProjectedRow; row++)
        {
            var length = 0;
            for (var index = 1; index <= GroupWidth; index++)
            {
                length = occupied[category, row, index] ? 0 : length + 1;
                if (length != items.Count) continue;
                for (var i = 0; i < length; i++)
                {
                    var slot = new BuildBarSlot(category, row, index - length + 1 + i);
                    occupied[category, row, slot.Index] = true;
                    bindings.Add(slot, items[i]);
                }
                return true;
            }
        }
        return false;
    }

    internal bool HasPlayerOverrides => playerOverrides.Count != 0;

    internal int Version
    {
        get
        {
            MaterializeDeferredBindings();
            return version;
        }
    }

    /// <summary>
    /// 把一个物品 ID 绑定到快捷建造栏槽位。
    /// Binds an item id to a quick build bar slot.
    /// </summary>
    /// <param name="category">建造栏分类，从 1 开始；第 1 行支持 1–15，扩展行支持 1–9。Build bar category starting from 1; row 1 supports 1-15 and extended rows support 1-9.</param>
    /// <param name="row">建造栏行号，从 1 开始；1 为原版行，2–64 为扩展行。Build bar row starting from 1; 1 is the vanilla row and 2-64 are extended rows.</param>
    /// <param name="index">按钮索引，从 1 开始，最大 12。Button index starting from 1, up to 12.</param>
    /// <param name="itemId">物品 ID。Item id.</param>
    /// <returns>绑定写入当前作者默认绑定时返回 true；参数越界或非法时返回 false。Returns true when the binding becomes the current author default; returns false when arguments are out of range or invalid.</returns>
    public bool BindQuickBar(int category, int row, int index, int itemId)
    {
        return BindQuickBar(new BuildBarSlot(category, row, index), itemId);
    }

    /// <summary>
    /// 把一个物品 ID 绑定到快捷建造栏槽位。
    /// Binds an item id to a quick build bar slot.
    /// </summary>
    /// <param name="tab">旧名称：建造栏分类，从 1 开始；第 1 行支持 1–15，扩展行支持 1–9。Old name: build bar category starting from 1; row 1 supports 1-15 and extended rows support 1-9.</param>
    /// <param name="row">建造栏行号，从 1 开始；1 为原版行，2–64 为扩展行。Build bar row starting from 1; 1 is the vanilla row and 2-64 are extended rows.</param>
    /// <param name="index">按钮索引，从 1 开始，最大 12。Button index starting from 1, up to 12.</param>
    /// <param name="itemId">物品 ID。Item id.</param>
    /// <param name="compat">兼容参数，请不要传入。Compatibility parameter; do not pass.</param>
    /// <returns>绑定写入当前作者默认绑定时返回 true；参数越界或非法时返回 false。Returns true when the binding becomes the current author default; returns false when arguments are out of range or invalid.</returns>
    [System.Obsolete("Use BindQuickBar(category, row, index, itemId) instead.")]
    public bool BindQuickBar(int tab, int row, int index, int itemId, bool compat = true)
    {
        return BindQuickBar(tab, row, index, itemId);
    }

    /// <summary>
    /// 把一个物品 ID 绑定到快捷建造栏槽位。
    /// Binds an item id to a quick build bar slot.
    /// </summary>
    /// <param name="slot">建造栏槽位；第 1 行分类 1–15，扩展行分类 1–9、行 2–64，索引 1–12。Build bar slot; row 1 supports categories 1-15, extended rows support categories 1-9, rows 2-64, and indices 1-12.</param>
    /// <param name="itemId">物品 ID。Item id.</param>
    /// <returns>绑定写入当前作者默认绑定时返回 true；参数越界或非法时返回 false。Returns true when the binding becomes the current author default; returns false when arguments are out of range or invalid.</returns>
    public bool BindQuickBar(BuildBarSlot slot, int itemId)
    {
        return BindQuickBarWithResult(slot, itemId).Applied;
    }

    /// <summary>
    /// 把一个物品 ID 绑定到快捷建造栏槽位，并返回冲突与覆盖结果。
    /// Binds an item id to a quick build bar slot and returns conflict and replacement details.
    /// </summary>
    /// <param name="category">建造栏分类，从 1 开始；第 1 行支持 1–15，扩展行支持 1–9。Build bar category starting from 1; row 1 supports 1-15 and extended rows support 1-9.</param>
    /// <param name="row">建造栏行号，从 1 开始；1 为原版行，2–64 为扩展行。Build bar row starting from 1; 1 is the vanilla row and 2-64 are extended rows.</param>
    /// <param name="index">按钮索引，从 1 开始，最大 12。Button index starting from 1, up to 12.</param>
    /// <param name="itemId">物品 ID。Item id.</param>
    /// <param name="conflictPolicy">已有默认绑定时的处理策略。Policy used when another default binding already exists.</param>
    /// <returns>结构化绑定结果；参数越界或非法时为 Invalid。Structured binding result; Invalid when arguments are out of range or invalid.</returns>
    public BuildBarBindResult BindQuickBarWithResult(
        int category,
        int row,
        int index,
        int itemId,
        BuildBarConflictPolicy conflictPolicy = BuildBarConflictPolicy.KeepExisting)
    {
        return BindQuickBarWithResult(new BuildBarSlot(category, row, index), itemId, conflictPolicy);
    }

    /// <summary>
    /// 把一个物品 ID 绑定到快捷建造栏槽位，并返回冲突与覆盖结果。
    /// Binds an item id to a quick build bar slot and returns conflict and replacement details.
    /// </summary>
    /// <param name="slot">建造栏槽位；第 1 行分类 1–15，扩展行分类 1–9、行 2–64，索引 1–12。Build bar slot; row 1 supports categories 1-15, extended rows support categories 1-9, rows 2-64, and indices 1-12.</param>
    /// <param name="itemId">物品 ID。Item id.</param>
    /// <param name="conflictPolicy">已有默认绑定时的处理策略。Policy used when another default binding already exists.</param>
    /// <returns>结构化绑定结果；参数越界或非法时为 Invalid。Structured binding result; Invalid when arguments are out of range or invalid.</returns>
    public BuildBarBindResult BindQuickBarWithResult(
        BuildBarSlot slot,
        int itemId,
        BuildBarConflictPolicy conflictPolicy = BuildBarConflictPolicy.KeepExisting)
    {
        if (!IsSupportedSlot(slot) || itemId <= 0)
        {
            return BuildBarBindResult.Invalid(slot, itemId);
        }

        MaterializeDeferredBindings();

        if (!bindings.TryGetValue(slot, out var existingItemId))
        {
            bindings[slot] = itemId;
            InvalidateCache();
            return new BuildBarBindResult(BuildBarBindStatus.Applied, slot, itemId, 0, itemId);
        }

        if (existingItemId == itemId)
        {
            return new BuildBarBindResult(BuildBarBindStatus.AlreadyBound, slot, itemId, existingItemId, existingItemId);
        }

        if (conflictPolicy != BuildBarConflictPolicy.ReplaceExisting)
        {
            return new BuildBarBindResult(BuildBarBindStatus.Occupied, slot, itemId, existingItemId, existingItemId);
        }

        bindings[slot] = itemId;
        InvalidateCache();
        return new BuildBarBindResult(BuildBarBindStatus.Replaced, slot, itemId, existingItemId, itemId);
    }

    internal bool BindQuickBarDeferred(
        BuildBarSlot slot,
        Func<int> itemIdResolver,
        BuildBarConflictPolicy conflictPolicy = BuildBarConflictPolicy.KeepExisting)
    {
        if (!IsSupportedSlot(slot) || itemIdResolver == null)
        {
            return false;
        }

        int immediateId;
        try
        {
            immediateId = itemIdResolver();
        }
        catch (Exception ex)
        {
            // Keep a failing resolver from aborting deferred registration and quarantine it until an explicit retry.
            var failed = new DeferredBuildBarBinding(slot, itemIdResolver, conflictPolicy) { Failed = true };
            failed.Warn(ex);
            deferredBindings.Add(failed);
            return true;
        }

        if (immediateId > 0)
        {
            return BindQuickBarWithResult(slot, immediateId, conflictPolicy).Applied;
        }

        deferredBindings.Add(new DeferredBuildBarBinding(slot, itemIdResolver, conflictPolicy));
        pendingDeferredBindingCount++;
        return true;
    }

    /// <summary>
    /// 获取所有建造栏绑定。
    /// Gets all build bar bindings.
    /// </summary>
    /// <returns>建造栏绑定快照。Snapshot of build bar bindings.</returns>
    public IReadOnlyDictionary<BuildBarSlot, int> GetAll()
    {
        MaterializeDeferredBindings();
        return new Dictionary<BuildBarSlot, int>(bindings);
    }

    /// <summary>
    /// 设置玩家自定义建造栏覆盖；覆盖优先于作者默认绑定。
    /// Sets a player-defined build bar override; overrides take precedence over author defaults.
    /// </summary>
    /// <param name="slot">建造栏槽位；第 1 行分类 1–15，扩展行分类 1–9、行 2–64，索引 1–12。Build bar slot; row 1 supports categories 1-15, extended rows support categories 1-9, rows 2-64, and indices 1-12.</param>
    /// <param name="itemId">物品 ID；传 0 表示玩家显式清空该槽位。Item id; pass 0 to explicitly empty this slot.</param>
    /// <returns>覆盖被接受时返回 true；参数越界或非法时返回 false。Returns true when the override is accepted; returns false when arguments are out of range or invalid.</returns>
    public bool SetPlayerOverride(BuildBarSlot slot, int itemId)
    {
        if (!IsSupportedSlot(slot) || itemId < 0)
        {
            return false;
        }

        playerOverrides[slot] = itemId;
        InvalidateCache();
        return true;
    }

    /// <summary>
    /// 设置玩家自定义建造栏覆盖；覆盖优先于作者默认绑定。
    /// Sets a player-defined build bar override; overrides take precedence over author defaults.
    /// </summary>
    /// <param name="category">建造栏分类，从 1 开始；第 1 行支持 1–15，扩展行支持 1–9。Build bar category starting from 1; row 1 supports 1-15 and extended rows support 1-9.</param>
    /// <param name="row">建造栏行号，从 1 开始；1 为原版行，2–64 为扩展行。Build bar row starting from 1; 1 is the vanilla row and 2-64 are extended rows.</param>
    /// <param name="index">按钮索引，从 1 开始，最大 12。Button index starting from 1, up to 12.</param>
    /// <param name="itemId">物品 ID；传 0 表示玩家显式清空该槽位。Item id; pass 0 to explicitly empty this slot.</param>
    /// <returns>覆盖被接受时返回 true；参数越界或非法时返回 false。Returns true when the override is accepted; returns false when arguments are out of range or invalid.</returns>
    public bool SetPlayerOverride(int category, int row, int index, int itemId)
    {
        return SetPlayerOverride(new BuildBarSlot(category, row, index), itemId);
    }

    /// <summary>
    /// 设置玩家自定义建造栏覆盖；覆盖优先于作者默认绑定。
    /// Sets a player-defined build bar override; overrides take precedence over author defaults.
    /// </summary>
    /// <param name="tab">旧名称：建造栏分类，从 1 开始；第 1 行支持 1–15，扩展行支持 1–9。Old name: build bar category starting from 1; row 1 supports 1-15 and extended rows support 1-9.</param>
    /// <param name="row">建造栏行号，从 1 开始；1 为原版行，2–64 为扩展行。Build bar row starting from 1; 1 is the vanilla row and 2-64 are extended rows.</param>
    /// <param name="index">按钮索引，从 1 开始，最大 12。Button index starting from 1, up to 12.</param>
    /// <param name="itemId">物品 ID；传 0 表示玩家显式清空该槽位。Item id; pass 0 to explicitly empty this slot.</param>
    /// <param name="compat">兼容参数，请不要传入。Compatibility parameter; do not pass.</param>
    /// <returns>覆盖被接受时返回 true；参数越界或非法时返回 false。Returns true when the override is accepted; returns false when arguments are out of range or invalid.</returns>
    [System.Obsolete("Use SetPlayerOverride(category, row, index, itemId) instead.")]
    public bool SetPlayerOverride(int tab, int row, int index, int itemId, bool compat = true)
    {
        return SetPlayerOverride(tab, row, index, itemId);
    }

    /// <summary>
    /// 清除一个玩家自定义建造栏覆盖。
    /// Clears a player-defined build bar override.
    /// </summary>
    /// <param name="slot">建造栏槽位。Build bar slot.</param>
    /// <returns>存在并移除时返回 true。Returns true when an override was removed.</returns>
    public bool ClearPlayerOverride(BuildBarSlot slot)
    {
        if (!playerOverrides.Remove(slot))
        {
            return false;
        }

        InvalidateCache();
        return true;
    }

    /// <summary>
    /// 清除所有玩家自定义建造栏覆盖。
    /// Clears all player-defined build bar overrides.
    /// </summary>
    public void ClearPlayerOverrides()
    {
        if (playerOverrides.Count == 0)
        {
            return;
        }

        playerOverrides.Clear();
        InvalidateCache();
    }

    /// <summary>
    /// 获取所有玩家自定义建造栏覆盖。
    /// Gets all player-defined build bar overrides.
    /// </summary>
    /// <returns>玩家覆盖快照。Snapshot of player overrides.</returns>
    public IReadOnlyDictionary<BuildBarSlot, int> GetPlayerOverrides()
    {
        return new Dictionary<BuildBarSlot, int>(playerOverrides);
    }

    /// <summary>
    /// 获取作者默认绑定叠加玩家覆盖后的有效建造栏绑定。
    /// Gets effective build bar bindings after applying player overrides on top of author defaults.
    /// </summary>
    /// <returns>有效绑定快照。Snapshot of effective bindings.</returns>
    public IReadOnlyDictionary<BuildBarSlot, int> GetEffectiveBindings()
    {
        return new Dictionary<BuildBarSlot, int>(GetEffectiveBindingsCached());
    }

    internal IReadOnlyDictionary<BuildBarSlot, int> GetEffectiveBindingsReadOnly()
    {
        return GetEffectiveBindingsCached();
    }

    internal int GetMaxRow()
    {
        GetEffectiveBindingsCached();
        return cachedMaxRow;
    }

    private Dictionary<BuildBarSlot, int> GetEffectiveBindingsCached()
    {
        MaterializeDeferredBindings();
        if (cachedEffectiveBindings != null)
        {
            return cachedEffectiveBindings;
        }

        var effective = new Dictionary<BuildBarSlot, int>(bindings);
        foreach (var pair in playerOverrides)
        {
            if (pair.Value == 0)
            {
                effective.Remove(pair.Key);
            }
            else
            {
                effective[pair.Key] = pair.Value;
            }
        }

        var maxRow = 1;
        foreach (var slot in effective.Keys)
        {
            if (slot.Row > maxRow && IsSupportedSlot(slot))
            {
                maxRow = slot.Row;
            }
        }

        cachedEffectiveBindings = effective;
        cachedMaxRow = maxRow;
        return effective;
    }

    private void InvalidateCache()
    {
        cachedEffectiveBindings = null;
        version++;
    }

    private void MaterializeDeferredBindings()
    {
        if (pendingDeferredBindingCount == 0 || materializingDeferredBindings)
        {
            return;
        }

        materializingDeferredBindings = true;
        var changed = false;
        try
        {
            // Only drain entries present when this pass starts so a reentrant
            // resolver that queues another binding cannot extend the pass forever.
            var initialCount = deferredBindings.Count;
            var index = 0;
            for (var processed = 0; processed < initialCount && index < deferredBindings.Count; processed++)
            {
                var pending = deferredBindings[index];
                if (pending.Failed)
                {
                    index++;
                    continue;
                }

                int resolvedId;
                try
                {
                    resolvedId = pending.ItemIdResolver();
                }
                catch (Exception ex)
                {
                    pending.Failed = true;
                    pendingDeferredBindingCount--;
                    pending.Warn(ex);
                    index++;
                    continue;
                }

                if (resolvedId <= 0)
                {
                    index++;
                    continue;
                }

                deferredBindings.RemoveAt(index);
                pendingDeferredBindingCount--;
                if (!bindings.TryGetValue(pending.Slot, out var existingItemId))
                {
                    bindings[pending.Slot] = resolvedId;
                    cachedEffectiveBindings = null;
                    changed = true;
                }
                else if (existingItemId != resolvedId && pending.ConflictPolicy == BuildBarConflictPolicy.ReplaceExisting)
                {
                    bindings[pending.Slot] = resolvedId;
                    cachedEffectiveBindings = null;
                    changed = true;
                }
            }
        }
        finally
        {
            materializingDeferredBindings = false;
            if (changed)
            {
                InvalidateCache();
            }
        }
    }

    /// <summary>
    /// 重新启用此前抛异常的延迟绑定，并立即尝试一次解析。
    /// Re-arms previously throwing deferred bindings and attempts one resolution pass.
    /// </summary>
    internal void RetryFailedDeferredBindings()
    {
        if (materializingDeferredBindings)
        {
            return;
        }

        var revived = false;
        for (var index = 0; index < deferredBindings.Count; index++)
        {
            var pending = deferredBindings[index];
            if (!pending.Failed)
            {
                continue;
            }

            pending.Failed = false;
            pendingDeferredBindingCount++;
            revived = true;
        }

        if (revived)
        {
            MaterializeDeferredBindings();
        }
    }

    internal static bool IsSupportedSlot(BuildBarSlot slot)
    {
        if (slot.Category < 1 || slot.Row < 1 || slot.Index < 1 || slot.Index > MaxButtonIndex)
        {
            return false;
        }

        return slot.Row == 1
            ? slot.Category <= MaxVanillaCategory
            : slot.Row <= MaxProjectedRow && slot.Category <= MaxExtendedCategory;
    }

    private sealed class DeferredBuildBarBinding
    {
        private bool warned;

        public DeferredBuildBarBinding(BuildBarSlot slot, Func<int> itemIdResolver, BuildBarConflictPolicy conflictPolicy)
        {
            Slot = slot;
            ItemIdResolver = itemIdResolver;
            ConflictPolicy = conflictPolicy;
        }

        public BuildBarSlot Slot { get; }
        public Func<int> ItemIdResolver { get; }
        public BuildBarConflictPolicy ConflictPolicy { get; }
        public bool Failed { get; set; }

        public void Warn(Exception error)
        {
            if (warned)
            {
                return;
            }

            warned = true;
            DspCore.Logger?.LogWarning($"Build bar deferred item resolver for slot category {Slot.Category}, row {Slot.Row}, index {Slot.Index} failed: {error}");
        }
    }
}
