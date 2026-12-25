using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 提供阶段内可见 Proto 的查询和修改入口。
/// Provides lookup and mutation access to protos visible in a data phase.
/// </summary>
internal sealed class ProtoAccessView
{
    internal ProtoAccessView(ProtoRegistryFacade registry, CoreDataPhase phase)
    {
        this.registry = registry;
        Phase = phase;
    }

    private readonly ProtoRegistryFacade registry;

    /// <summary>
    /// 当前访问所在的数据阶段。
    /// Gets the data phase that owns this access view.
    /// </summary>
    public CoreDataPhase Phase { get; }

    /// <summary>
    /// 当前阶段是否适合修改跨模组数据。
    /// Gets whether the current phase is suitable for cross-mod mutation.
    /// </summary>
    public bool CanMutate => ProtoRegistrationRuntime.CanMutate(this);

    /// <summary>
    /// 按整数 ID 查找可见物品原型。
    /// Finds a visible item proto by integer ID.
    /// </summary>
    /// <param name="itemId">物品 ID。Item ID.</param>
    /// <returns>物品原型；找不到时返回 null。Item proto, or null when missing.</returns>
    public ItemProto? FindItem(int itemId)
    {
        return FindRegistered<ItemProto>(itemId, ProtoKind.Item) ?? LDB.items?.Select(itemId);
    }

    /// <summary>
    /// 按跨模组稳定标识符（格式：modGuid:key）查找可见物品原型。
    /// Finds a visible item proto by its cross-mod stable identifier (format: modGuid:key).
    /// </summary>
    /// <param name="qualifiedKey">跨模组稳定标识符。Cross-mod stable identifier.</param>
    /// <returns>物品原型；找不到时返回 null。Item proto, or null when missing.</returns>
    public ItemProto? FindItem(string qualifiedKey)
    {
        return ProtoStableId.TryParseQualified(qualifiedKey, out var targetModGuid, out var stableKey)
            ? FindItem(targetModGuid, stableKey)
            : null;
    }

    /// <summary>
    /// 按模组 GUID 和稳定键查找可见物品原型。
    /// Finds a visible item proto by owner mod GUID and stable key.
    /// </summary>
    /// <param name="targetModGuid">目标原型所属模组的 GUID。GUID of the mod providing the target proto.</param>
    /// <param name="stableKey">稳定键。Stable key.</param>
    /// <returns>物品原型；找不到时返回 null。Item proto, or null when missing.</returns>
    public ItemProto? FindItem(string targetModGuid, string stableKey)
    {
        return FindRegisteredByStableKey<ItemProto>(ProtoKind.Item, targetModGuid, stableKey)
            ?? (StableProtoIdRuntime.TryResolveId(ProtoKind.Item, targetModGuid, stableKey, out var id) ? FindItem(id) : null);
    }

    /// <summary>
    /// 尝试查找可见物品原型。
    /// Tries to find a visible item proto.
    /// </summary>
    /// <param name="itemId">物品 ID。Item ID.</param>
    /// <param name="proto">返回的物品原型。Returned item proto.</param>
    /// <returns>是否找到。Whether it was found.</returns>
    public bool TryGetItem(int itemId, out ItemProto proto)
    {
        proto = FindItem(itemId)!;
        return proto != null;
    }

    /// <summary>
    /// 尝试按跨模组稳定标识符查找可见物品原型。
    /// Tries to find a visible item proto by cross-mod stable identifier.
    /// </summary>
    /// <param name="qualifiedKey">跨模组稳定标识符（modGuid:key）。Cross-mod stable identifier (modGuid:key).</param>
    /// <param name="proto">返回的物品原型。Returned item proto.</param>
    /// <returns>是否找到。Whether it was found.</returns>
    public bool TryGetItem(string qualifiedKey, out ItemProto proto)
    {
        proto = FindItem(qualifiedKey)!;
        return proto != null;
    }

    /// <summary>
    /// 获取当前可见的全部物品原型。
    /// Gets all currently visible item protos.
    /// </summary>
    /// <returns>物品原型集合。Item proto collection.</returns>
    public IReadOnlyList<ItemProto> Items()
    {
        return MergeVisible(Registered<ItemProto>(ProtoKind.Item), LDB.items?.dataArray);
    }

    /// <summary>
    /// 按整数 ID 查找可见配方原型。
    /// Finds a visible recipe proto by integer ID.
    /// </summary>
    /// <param name="recipeId">配方 ID。Recipe ID.</param>
    /// <returns>配方原型；找不到时返回 null。Recipe proto, or null when missing.</returns>
    public RecipeProto? FindRecipe(int recipeId)
    {
        return FindRegistered<RecipeProto>(recipeId, ProtoKind.Recipe) ?? LDB.recipes?.Select(recipeId);
    }

    /// <summary>
    /// 按跨模组稳定标识符（格式：modGuid:key）查找可见配方原型。
    /// Finds a visible recipe proto by its cross-mod stable identifier (format: modGuid:key).
    /// </summary>
    /// <param name="qualifiedKey">跨模组稳定标识符。Cross-mod stable identifier.</param>
    /// <returns>配方原型；找不到时返回 null。Recipe proto, or null when missing.</returns>
    public RecipeProto? FindRecipe(string qualifiedKey)
    {
        return ProtoStableId.TryParseQualified(qualifiedKey, out var targetModGuid, out var stableKey)
            ? FindRecipe(targetModGuid, stableKey)
            : null;
    }

    /// <summary>
    /// 按模组 GUID 和稳定键查找可见配方原型。
    /// Finds a visible recipe proto by owner mod GUID and stable key.
    /// </summary>
    /// <param name="targetModGuid">目标原型所属模组的 GUID。GUID of the mod providing the target proto.</param>
    /// <param name="stableKey">稳定键。Stable key.</param>
    /// <returns>配方原型；找不到时返回 null。Recipe proto, or null when missing.</returns>
    public RecipeProto? FindRecipe(string targetModGuid, string stableKey)
    {
        return FindRegisteredByStableKey<RecipeProto>(ProtoKind.Recipe, targetModGuid, stableKey)
            ?? (StableProtoIdRuntime.TryResolveId(ProtoKind.Recipe, targetModGuid, stableKey, out var id) ? FindRecipe(id) : null);
    }

    /// <summary>
    /// 尝试查找可见配方原型。
    /// Tries to find a visible recipe proto.
    /// </summary>
    /// <param name="recipeId">配方 ID。Recipe ID.</param>
    /// <param name="proto">返回的配方原型。Returned recipe proto.</param>
    /// <returns>是否找到。Whether it was found.</returns>
    public bool TryGetRecipe(int recipeId, out RecipeProto proto)
    {
        proto = FindRecipe(recipeId)!;
        return proto != null;
    }

    /// <summary>
    /// 尝试按跨模组稳定标识符查找可见配方原型。
    /// Tries to find a visible recipe proto by cross-mod stable identifier.
    /// </summary>
    /// <param name="qualifiedKey">跨模组稳定标识符（modGuid:key）。Cross-mod stable identifier (modGuid:key).</param>
    /// <param name="proto">返回的配方原型。Returned recipe proto.</param>
    /// <returns>是否找到。Whether it was found.</returns>
    public bool TryGetRecipe(string qualifiedKey, out RecipeProto proto)
    {
        proto = FindRecipe(qualifiedKey)!;
        return proto != null;
    }

    /// <summary>
    /// 获取当前可见的全部配方原型。
    /// Gets all currently visible recipe protos.
    /// </summary>
    /// <returns>配方原型集合。Recipe proto collection.</returns>
    public IReadOnlyList<RecipeProto> Recipes()
    {
        return MergeVisible(Registered<RecipeProto>(ProtoKind.Recipe), LDB.recipes?.dataArray);
    }

    /// <summary>
    /// 按整数 ID 查找可见科技原型。
    /// Finds a visible tech proto by integer ID.
    /// </summary>
    /// <param name="techId">科技 ID。Tech ID.</param>
    /// <returns>科技原型；找不到时返回 null。Tech proto, or null when missing.</returns>
    public TechProto? FindTech(int techId)
    {
        return FindRegistered<TechProto>(techId, ProtoKind.Tech) ?? LDB.techs?.Select(techId);
    }

    /// <summary>
    /// 按跨模组稳定标识符（格式：modGuid:key）查找可见科技原型。
    /// Finds a visible tech proto by its cross-mod stable identifier (format: modGuid:key).
    /// </summary>
    /// <param name="qualifiedKey">跨模组稳定标识符。Cross-mod stable identifier.</param>
    /// <returns>科技原型；找不到时返回 null。Tech proto, or null when missing.</returns>
    public TechProto? FindTech(string qualifiedKey)
    {
        return ProtoStableId.TryParseQualified(qualifiedKey, out var targetModGuid, out var stableKey)
            ? FindTech(targetModGuid, stableKey)
            : null;
    }

    /// <summary>
    /// 按模组 GUID 和稳定键查找可见科技原型。
    /// Finds a visible tech proto by owner mod GUID and stable key.
    /// </summary>
    /// <param name="targetModGuid">目标原型所属模组的 GUID。GUID of the mod providing the target proto.</param>
    /// <param name="stableKey">稳定键。Stable key.</param>
    /// <returns>科技原型；找不到时返回 null。Tech proto, or null when missing.</returns>
    public TechProto? FindTech(string targetModGuid, string stableKey)
    {
        return FindRegisteredByStableKey<TechProto>(ProtoKind.Tech, targetModGuid, stableKey)
            ?? (StableProtoIdRuntime.TryResolveId(ProtoKind.Tech, targetModGuid, stableKey, out var id) ? FindTech(id) : null);
    }

    /// <summary>
    /// 尝试查找可见科技原型。
    /// Tries to find a visible tech proto.
    /// </summary>
    /// <param name="techId">科技 ID。Tech ID.</param>
    /// <param name="proto">返回的科技原型。Returned tech proto.</param>
    /// <returns>是否找到。Whether it was found.</returns>
    public bool TryGetTech(int techId, out TechProto proto)
    {
        proto = FindTech(techId)!;
        return proto != null;
    }

    /// <summary>
    /// 尝试按跨模组稳定标识符查找可见科技原型。
    /// Tries to find a visible tech proto by cross-mod stable identifier.
    /// </summary>
    /// <param name="qualifiedKey">跨模组稳定标识符（modGuid:key）。Cross-mod stable identifier (modGuid:key).</param>
    /// <param name="proto">返回的科技原型。Returned tech proto.</param>
    /// <returns>是否找到。Whether it was found.</returns>
    public bool TryGetTech(string qualifiedKey, out TechProto proto)
    {
        proto = FindTech(qualifiedKey)!;
        return proto != null;
    }

    /// <summary>
    /// 获取当前可见的全部科技原型。
    /// Gets all currently visible tech protos.
    /// </summary>
    /// <returns>科技原型集合。Tech proto collection.</returns>
    public IReadOnlyList<TechProto> Techs()
    {
        return MergeVisible(Registered<TechProto>(ProtoKind.Tech), LDB.techs?.dataArray);
    }

    /// <summary>
    /// 按整数 ID 查找可见教程原型。
    /// Finds a visible tutorial proto by integer ID.
    /// </summary>
    /// <param name="tutorialId">教程 ID。Tutorial ID.</param>
    /// <returns>教程原型；找不到时返回 null。Tutorial proto, or null when missing.</returns>
    public TutorialProto? FindTutorial(int tutorialId)
    {
        return FindRegistered<TutorialProto>(tutorialId, ProtoKind.Tutorial) ?? LDB.tutorial?.Select(tutorialId);
    }

    /// <summary>
    /// 按跨模组稳定标识符（格式：modGuid:key）查找可见教程原型。
    /// Finds a visible tutorial proto by its cross-mod stable identifier (format: modGuid:key).
    /// </summary>
    /// <param name="qualifiedKey">跨模组稳定标识符。Cross-mod stable identifier.</param>
    /// <returns>教程原型；找不到时返回 null。Tutorial proto, or null when missing.</returns>
    public TutorialProto? FindTutorial(string qualifiedKey)
    {
        return ProtoStableId.TryParseQualified(qualifiedKey, out var targetModGuid, out var stableKey)
            ? FindTutorial(targetModGuid, stableKey)
            : null;
    }

    /// <summary>
    /// 按模组 GUID 和稳定键查找可见教程原型。
    /// Finds a visible tutorial proto by owner mod GUID and stable key.
    /// </summary>
    /// <param name="targetModGuid">目标原型所属模组的 GUID。GUID of the mod providing the target proto.</param>
    /// <param name="stableKey">稳定键。Stable key.</param>
    /// <returns>教程原型；找不到时返回 null。Tutorial proto, or null when missing.</returns>
    public TutorialProto? FindTutorial(string targetModGuid, string stableKey)
    {
        return FindRegisteredByStableKey<TutorialProto>(ProtoKind.Tutorial, targetModGuid, stableKey)
            ?? (StableProtoIdRuntime.TryResolveId(ProtoKind.Tutorial, targetModGuid, stableKey, out var id) ? FindTutorial(id) : null);
    }

    /// <summary>
    /// 尝试查找可见教程原型。
    /// Tries to find a visible tutorial proto.
    /// </summary>
    /// <param name="tutorialId">教程 ID。Tutorial ID.</param>
    /// <param name="proto">返回的教程原型。Returned tutorial proto.</param>
    /// <returns>是否找到。Whether it was found.</returns>
    public bool TryGetTutorial(int tutorialId, out TutorialProto proto)
    {
        proto = FindTutorial(tutorialId)!;
        return proto != null;
    }

    /// <summary>
    /// 尝试按跨模组稳定标识符查找可见教程原型。
    /// Tries to find a visible tutorial proto by cross-mod stable identifier.
    /// </summary>
    /// <param name="qualifiedKey">跨模组稳定标识符（modGuid:key）。Cross-mod stable identifier (modGuid:key).</param>
    /// <param name="proto">返回的教程原型。Returned tutorial proto.</param>
    /// <returns>是否找到。Whether it was found.</returns>
    public bool TryGetTutorial(string qualifiedKey, out TutorialProto proto)
    {
        proto = FindTutorial(qualifiedKey)!;
        return proto != null;
    }

    /// <summary>
    /// 获取当前可见的全部教程原型。
    /// Gets all currently visible tutorial protos.
    /// </summary>
    /// <returns>教程原型集合。Tutorial proto collection.</returns>
    public IReadOnlyList<TutorialProto> Tutorials()
    {
        return MergeVisible(Registered<TutorialProto>(ProtoKind.Tutorial), LDB.tutorial?.dataArray);
    }

    /// <summary>
    /// 尝试把跨模组稳定标识符（modGuid:key）解析为运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier (modGuid:key) into a runtime integer ID.
    /// </summary>
    /// <param name="kind">原型种类。Proto kind.</param>
    /// <param name="qualifiedKey">跨模组稳定标识符。Cross-mod stable identifier.</param>
    /// <param name="runtimeId">解析出的运行时整数 ID。Resolved runtime integer ID.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryResolveId(ProtoKind kind, string qualifiedKey, out int runtimeId)
    {
        if (!ProtoStableId.TryParseQualified(qualifiedKey, out var targetModGuid, out var stableKey))
        {
            runtimeId = 0;
            return false;
        }

        return TryResolveId(kind, targetModGuid, stableKey, out runtimeId);
    }

    /// <summary>
    /// 尝试把模组 GUID 和稳定键解析为运行时整数 ID。
    /// Tries to resolve an owner mod GUID and stable key into a runtime integer ID.
    /// </summary>
    /// <param name="kind">原型种类。Proto kind.</param>
    /// <param name="targetModGuid">目标原型所属模组的 GUID。GUID of the mod providing the target proto.</param>
    /// <param name="stableKey">稳定键。Stable key.</param>
    /// <param name="runtimeId">解析出的运行时整数 ID。Resolved runtime integer ID.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryResolveId(ProtoKind kind, string targetModGuid, string stableKey, out int runtimeId)
    {
        var visible = FindRegisteredByStableKey<Proto>(kind, targetModGuid, stableKey);
        if (visible != null && visible.ID > 0)
        {
            runtimeId = visible.ID;
            return true;
        }

        return StableProtoIdRuntime.TryResolveId(kind, targetModGuid, stableKey, out runtimeId);
    }

    /// <summary>
    /// 尝试从运行时整数 ID 反查跨模组稳定标识符（modGuid:key）。
    /// Tries to look up the cross-mod stable identifier (modGuid:key) from a runtime integer ID.
    /// </summary>
    /// <param name="kind">原型种类。Proto kind.</param>
    /// <param name="runtimeId">运行时整数 ID。Runtime integer ID.</param>
    /// <param name="qualifiedKey">反查到的跨模组稳定标识符。Resolved cross-mod stable identifier.</param>
    /// <returns>存在映射时返回 true。Returns true when a mapping exists.</returns>
    public bool TryGetStableKey(ProtoKind kind, int runtimeId, out string qualifiedKey)
    {
        if (StableProtoIdRuntime.TryGetStableKey(kind, runtimeId, out var targetModGuid, out var stableKey))
        {
            qualifiedKey = ProtoStableId.Qualify(targetModGuid, stableKey);
            return true;
        }

        qualifiedKey = string.Empty;
        return false;
    }

    /// <summary>查找当前阶段可见的模型。Finds a model visible in this phase.</summary>
    public ModelProto? FindModel(int id) => FindRegistered<ModelProto>(id, ProtoKind.Model) ?? LDB.models?.Select(id);

    /// <summary>查找当前阶段可见的信号。Finds a signal visible in this phase.</summary>
    public SignalProto? FindSignal(int id) => FindRegistered<SignalProto>(id, ProtoKind.Signal) ?? LDB.signals?.Select(id);

    private T? FindRegistered<T>(int id, ProtoKind kind)
        where T : Proto
    {
        return Registered<T>(kind)
            .LastOrDefault(proto => proto.ID == id);
    }

    private T? FindRegisteredByStableKey<T>(ProtoKind kind, string targetModGuid, string stableKey)
        where T : Proto
    {
        if (string.IsNullOrWhiteSpace(targetModGuid) || string.IsNullOrWhiteSpace(stableKey))
        {
            return null;
        }

        var normalizedOwner = targetModGuid.Trim();
        var normalizedKey = stableKey.Trim();
        var visible = registry.GetVisibleEntries(Phase);
        for (var i = visible.Count - 1; i >= 0; i--)
        {
            var entry = visible[i];
            if (entry.StableId == null || entry.Proto is not T typedProto)
            {
                continue;
            }

            if (entry.Kind != kind && kind != ProtoKind.Unknown)
            {
                continue;
            }

            if (!string.Equals(entry.OwnerModGuid.Trim(), normalizedOwner, StringComparison.Ordinal))
            {
                continue;
            }

            if (string.Equals(entry.StableId.Key, normalizedKey, StringComparison.Ordinal) ||
                entry.StableId.Aliases.Contains(normalizedKey, StringComparer.Ordinal))
            {
                return typedProto;
            }
        }

        return null;
    }

    private IEnumerable<T> Registered<T>(ProtoKind kind)
        where T : Proto
    {
        return registry.GetVisibleEntries(Phase)
            .Where(entry => entry.Kind == kind || entry.Proto is T)
            .Select(entry => entry.Proto)
            .OfType<T>();
    }

    private static IReadOnlyList<T> MergeVisible<T>(IEnumerable<T> registered, IEnumerable<T>? ldb)
        where T : Proto
    {
        var byId = new Dictionary<int, T>();
        if (ldb != null)
        {
            foreach (var proto in ldb)
            {
                if (proto != null)
                {
                    byId[proto.ID] = proto;
                }
            }
        }

        foreach (var proto in registered)
        {
            byId[proto.ID] = proto;
        }

        return byId.Values.OrderBy(proto => proto.ID).ToArray();
    }
}
