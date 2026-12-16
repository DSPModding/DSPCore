using System;

namespace DSPCore;

/// <summary>
/// 提供某个原型数据阶段内的注册上下文。
/// Provides the registration context for one proto data phase.
/// </summary>
public sealed partial class ProtoPhaseContext
{
    internal ProtoPhaseContext(string ownerModGuid, CoreDataPhase phase, ProtoRegistryFacade registry)
    {
        OwnerModGuid = ownerModGuid;
        Phase = phase;
        registryFacade = registry;
        Access = new ProtoAccessView(registry, phase);
    }

    private readonly ProtoRegistryFacade registryFacade;

    /// <summary>
    /// 当前阶段声明所属模组 GUID。
    /// Gets the mod GUID that owns the current phase declaration.
    /// </summary>
    public string OwnerModGuid { get; }

    /// <summary>
    /// 当前执行的数据阶段。
    /// Gets the currently executing data phase.
    /// </summary>
    public CoreDataPhase Phase { get; }

    /// <summary>
    /// 当前阶段可见 Proto 的查询和修改入口。
    /// Gets lookup and mutation access to protos visible in this phase.
    /// </summary>
    public ProtoAccessView Access { get; }

    /// <summary>
    /// 重新预加载未被 DSPCore 注册的原版原型，便于原地修改原版数据后统一刷新派生字段。
    /// Re-preloads vanilla protos not registered through DSPCore so in-place vanilla mutations refresh derived fields cleanly.
    /// </summary>
    public void RefreshVanillaProtos()
    {
        ProtoRegistrationRuntime.RefreshVanillaProtos();
    }

    /// <summary>
    /// 查找当前阶段可见物品原型。
    /// Finds an item proto visible in the current phase.
    /// </summary>
    /// <param name="itemId">物品 ID。Item ID.</param>
    /// <returns>物品原型；找不到时返回 null。Item proto, or null when missing.</returns>
    public ItemProto? FindItem(int itemId)
    {
        return Access.FindItem(itemId);
    }

    /// <summary>
    /// 按稳定键查找当前阶段可见物品原型；不带冒号时默认查询当前模组，带冒号时按 modGuid:key 跨模组查询。
    /// Finds a visible item proto by stable key; keys without ':' default to the current mod, while 'modGuid:key' queries across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <returns>物品原型；找不到时返回 null。Item proto, or null when missing.</returns>
    public ItemProto? FindItem(string keyOrQualifiedKey)
    {
        return ResolveKeyParts(keyOrQualifiedKey, out var owner, out var key)
            ? Access.FindItem(owner, key)
            : null;
    }

    /// <summary>
    /// 查找当前阶段可见配方原型。
    /// Finds a recipe proto visible in the current phase.
    /// </summary>
    /// <param name="recipeId">配方 ID。Recipe ID.</param>
    /// <returns>配方原型；找不到时返回 null。Recipe proto, or null when missing.</returns>
    public RecipeProto? FindRecipe(int recipeId)
    {
        return Access.FindRecipe(recipeId);
    }

    /// <summary>
    /// 按稳定键查找当前阶段可见配方原型；不带冒号时默认查询当前模组，带冒号时按 modGuid:key 跨模组查询。
    /// Finds a visible recipe proto by stable key; keys without ':' default to the current mod, while 'modGuid:key' queries across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <returns>配方原型；找不到时返回 null。Recipe proto, or null when missing.</returns>
    public RecipeProto? FindRecipe(string keyOrQualifiedKey)
    {
        return ResolveKeyParts(keyOrQualifiedKey, out var owner, out var key)
            ? Access.FindRecipe(owner, key)
            : null;
    }

    /// <summary>
    /// 查找当前阶段可见科技原型。
    /// Finds a tech proto visible in the current phase.
    /// </summary>
    /// <param name="techId">科技 ID。Tech ID.</param>
    /// <returns>科技原型；找不到时返回 null。Tech proto, or null when missing.</returns>
    public TechProto? FindTech(int techId)
    {
        return Access.FindTech(techId);
    }

    /// <summary>
    /// 按稳定键查找当前阶段可见科技原型；不带冒号时默认查询当前模组，带冒号时按 modGuid:key 跨模组查询。
    /// Finds a visible tech proto by stable key; keys without ':' default to the current mod, while 'modGuid:key' queries across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <returns>科技原型；找不到时返回 null。Tech proto, or null when missing.</returns>
    public TechProto? FindTech(string keyOrQualifiedKey)
    {
        return ResolveKeyParts(keyOrQualifiedKey, out var owner, out var key)
            ? Access.FindTech(owner, key)
            : null;
    }

    /// <summary>
    /// 查找当前阶段可见教程原型。
    /// Finds a tutorial proto visible in the current phase.
    /// </summary>
    /// <param name="tutorialId">教程 ID。Tutorial ID.</param>
    /// <returns>教程原型；找不到时返回 null。Tutorial proto, or null when missing.</returns>
    public TutorialProto? FindTutorial(int tutorialId)
    {
        return Access.FindTutorial(tutorialId);
    }

    /// <summary>
    /// 按稳定键查找当前阶段可见教程原型；不带冒号时默认查询当前模组，带冒号时按 modGuid:key 跨模组查询。
    /// Finds a visible tutorial proto by stable key; keys without ':' default to the current mod, while 'modGuid:key' queries across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <returns>教程原型；找不到时返回 null。Tutorial proto, or null when missing.</returns>
    public TutorialProto? FindTutorial(string keyOrQualifiedKey)
    {
        return ResolveKeyParts(keyOrQualifiedKey, out var owner, out var key)
            ? Access.FindTutorial(owner, key)
            : null;
    }

    /// <summary>
    /// 尝试把稳定键解析为运行时物品 ID；不带冒号默认当前模组，带冒号按 modGuid:key 跨模组解析。
    /// Tries to resolve a stable key into a runtime item ID; keys without ':' default to the current mod, while 'modGuid:key' resolves across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <param name="itemId">解析出的物品 ID。Resolved item ID.</param>
    /// <returns>解析成功返回 true。Returns true when resolved.</returns>
    public bool TryResolveItemId(string keyOrQualifiedKey, out int itemId)
    {
        return TryResolveId(ProtoKind.Item, keyOrQualifiedKey, out itemId);
    }

    /// <summary>
    /// 尝试把稳定键解析为运行时配方 ID；不带冒号默认当前模组，带冒号按 modGuid:key 跨模组解析。
    /// Tries to resolve a stable key into a runtime recipe ID; keys without ':' default to the current mod, while 'modGuid:key' resolves across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <param name="recipeId">解析出的配方 ID。Resolved recipe ID.</param>
    /// <returns>解析成功返回 true。Returns true when resolved.</returns>
    public bool TryResolveRecipeId(string keyOrQualifiedKey, out int recipeId)
    {
        return TryResolveId(ProtoKind.Recipe, keyOrQualifiedKey, out recipeId);
    }

    /// <summary>
    /// 尝试把稳定键解析为运行时科技 ID；不带冒号默认当前模组，带冒号按 modGuid:key 跨模组解析。
    /// Tries to resolve a stable key into a runtime tech ID; keys without ':' default to the current mod, while 'modGuid:key' resolves across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <param name="techId">解析出的科技 ID。Resolved tech ID.</param>
    /// <returns>解析成功返回 true。Returns true when resolved.</returns>
    public bool TryResolveTechId(string keyOrQualifiedKey, out int techId)
    {
        return TryResolveId(ProtoKind.Tech, keyOrQualifiedKey, out techId);
    }

    /// <summary>
    /// 尝试把稳定键解析为运行时原型 ID；不带冒号默认当前模组，带冒号按 modGuid:key 跨模组解析。
    /// Tries to resolve a stable key into a runtime proto ID; keys without ':' default to the current mod, while 'modGuid:key' resolves across mods.
    /// </summary>
    /// <param name="kind">原型种类。Proto kind.</param>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <param name="runtimeId">解析出的运行时 ID。Resolved runtime ID.</param>
    /// <returns>解析成功返回 true。Returns true when resolved.</returns>
    public bool TryResolveId(ProtoKind kind, string keyOrQualifiedKey, out int runtimeId)
    {
        if (ResolveKeyParts(keyOrQualifiedKey, out var owner, out var key))
        {
            return Access.TryResolveId(kind, owner, key, out runtimeId);
        }

        runtimeId = 0;
        return false;
    }

    private bool ResolveKeyParts(string keyOrQualifiedKey, out string ownerModGuid, out string stableKey)
    {
        if (ProtoStableId.TryParseQualified(keyOrQualifiedKey, out ownerModGuid, out stableKey))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(keyOrQualifiedKey))
        {
            ownerModGuid = OwnerModGuid;
            stableKey = keyOrQualifiedKey.Trim();
            return true;
        }

        ownerModGuid = string.Empty;
        stableKey = string.Empty;
        return false;
    }

    /// <summary>
    /// 在当前阶段注册一个原型对象。
    /// Registers a proto object in the current phase.
    /// </summary>
    public void Register(Type protoType, object proto, ProtoKind kind = ProtoKind.Unknown, string? purpose = null)
    {
        registryFacade.Register(protoType, proto, OwnerModGuid, Phase, kind, purpose);
    }

    /// <summary>
    /// 在当前阶段注册一个物品原型。
    /// Registers an item proto in the current phase.
    /// </summary>
    /// <param name="proto">物品原型。Item proto.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>原物品原型，便于链式调用。The original item proto for chaining.</returns>
    public ItemProto RegisterItem(ItemProto proto, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        RegisterItem((object)proto, purpose);
        return proto;
    }

    /// <summary>
    /// 在当前阶段注册一个带稳定身份的物品原型。
    /// Registers an item proto with a stable identity in the current phase.
    /// </summary>
    /// <param name="proto">物品原型。Item proto.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>原物品原型，便于链式调用。The original item proto for chaining.</returns>
    public ItemProto RegisterItem(ItemProto proto, ProtoStableId stableId, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        registryFacade.RegisterItem(proto, OwnerModGuid, stableId, Phase, purpose);
        return proto;
    }

    /// <summary>
    /// 在当前阶段注册一个物品原型对象。
    /// Registers an item proto object in the current phase.
    /// </summary>
    /// <param name="proto">物品原型对象。Item proto object.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterItem(object proto, string? purpose = null)
    {
        registryFacade.RegisterItem(proto, OwnerModGuid, Phase, purpose);
    }

    /// <summary>
    /// 在当前阶段注册一个配方原型。
    /// Registers a recipe proto in the current phase.
    /// </summary>
    /// <param name="proto">配方原型。Recipe proto.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>原配方原型，便于链式调用。The original recipe proto for chaining.</returns>
    public RecipeProto RegisterRecipe(RecipeProto proto, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        RegisterRecipe((object)proto, purpose);
        return proto;
    }

    /// <summary>
    /// 在当前阶段注册一个带稳定身份的配方原型。
    /// Registers a recipe proto with a stable identity in the current phase.
    /// </summary>
    /// <param name="proto">配方原型。Recipe proto.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>原配方原型，便于链式调用。The original recipe proto for chaining.</returns>
    public RecipeProto RegisterRecipe(RecipeProto proto, ProtoStableId stableId, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        registryFacade.RegisterRecipe(proto, OwnerModGuid, stableId, Phase, purpose);
        return proto;
    }

    /// <summary>
    /// 在当前阶段注册一个配方原型对象。
    /// Registers a recipe proto object in the current phase.
    /// </summary>
    /// <param name="proto">配方原型对象。Recipe proto object.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterRecipe(object proto, string? purpose = null)
    {
        registryFacade.RegisterRecipe(proto, OwnerModGuid, Phase, purpose);
    }

    /// <summary>
    /// 在当前阶段注册一个科技原型。
    /// Registers a tech proto in the current phase.
    /// </summary>
    /// <param name="proto">科技原型。Tech proto.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>原科技原型，便于链式调用。The original tech proto for chaining.</returns>
    public TechProto RegisterTech(TechProto proto, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        RegisterTech((object)proto, purpose);
        return proto;
    }

    /// <summary>
    /// 在当前阶段注册一个带稳定身份的科技原型。
    /// Registers a tech proto with a stable identity in the current phase.
    /// </summary>
    /// <param name="proto">科技原型。Tech proto.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>原科技原型，便于链式调用。The original tech proto for chaining.</returns>
    public TechProto RegisterTech(TechProto proto, ProtoStableId stableId, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        registryFacade.RegisterTech(proto, OwnerModGuid, stableId, Phase, purpose);
        return proto;
    }

    /// <summary>
    /// 在当前阶段注册一个科技原型对象。
    /// Registers a tech proto object in the current phase.
    /// </summary>
    /// <param name="proto">科技原型对象。Tech proto object.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterTech(object proto, string? purpose = null)
    {
        registryFacade.RegisterTech(proto, OwnerModGuid, Phase, purpose);
    }

    /// <summary>
    /// 在当前阶段注册一个指引或教程原型。
    /// Registers a guide or tutorial proto in the current phase.
    /// </summary>
    /// <param name="proto">教程原型。Tutorial proto.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>原教程原型，便于链式调用。The original tutorial proto for chaining.</returns>
    public TutorialProto RegisterTutorial(TutorialProto proto, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        RegisterTutorial((object)proto, purpose);
        return proto;
    }

    /// <summary>
    /// 在当前阶段注册一个带稳定身份的指引或教程原型。
    /// Registers a guide or tutorial proto with a stable identity in the current phase.
    /// </summary>
    /// <param name="proto">教程原型。Tutorial proto.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>原教程原型，便于链式调用。The original tutorial proto for chaining.</returns>
    public TutorialProto RegisterTutorial(TutorialProto proto, ProtoStableId stableId, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        registryFacade.RegisterTutorial(proto, OwnerModGuid, stableId, Phase, purpose);
        return proto;
    }

    /// <summary>
    /// 在当前阶段注册一个指引或教程原型对象。
    /// Registers a guide or tutorial proto object in the current phase.
    /// </summary>
    /// <param name="proto">教程原型对象。Tutorial proto object.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterTutorial(object proto, string? purpose = null)
    {
        registryFacade.RegisterTutorial(proto, OwnerModGuid, Phase, purpose);
    }

    /// <summary>
    /// 创建并注册一个带默认安全字段和稳定字符串 ID 的物品原型，返回流式构建器。
    /// Creates and registers an item proto with safe defaults and a stable string ID, returning a fluent builder.
    /// </summary>
    /// <param name="stableKey">模组内稳定字符串键。Stable string key inside this mod.</param>
    /// <param name="zh">可选中文显示名。Optional Simplified Chinese display name.</param>
    /// <param name="en">可选英文显示名。Optional English display name.</param>
    /// <param name="preferredId">可选优先整数 ID；0 表示自动安全分配。Optional preferred int ID; 0 allocates safely automatically.</param>
    /// <returns>物品流式构建器。Fluent item proto builder.</returns>
    public ItemProtoBuilder CreateItem(string stableKey, string? zh = null, string? en = null, int preferredId = 0)
    {
        var nameKey = RegisterBilingualName("item", stableKey, zh, en);
        var item = new ItemProto
        {
            Name = nameKey,
            name = nameKey,
            StackSize = 100,
            Type = EItemType.Material,
            DescFields = Array.Empty<int>(),
            Upgrades = Array.Empty<int>(),
            Description = string.Empty,
            MiningFrom = string.Empty,
            ProduceFrom = string.Empty,
            IconPath = string.Empty,
            IconTag = string.Empty
        };
        RegisterItem(item, ProtoStableId.Of(stableKey, preferredId));
        return new ItemProtoBuilder(OwnerModGuid, stableKey, item);
    }

    /// <summary>
    /// 克隆一个已有物品原型并以稳定字符串 ID 注册，返回流式构建器。
    /// Clones an existing item proto and registers it with a stable string ID, returning a fluent builder.
    /// </summary>
    /// <param name="stableKey">模组内稳定字符串键。Stable string key inside this mod.</param>
    /// <param name="sourceItemId">来源物品 ID。Source item ID.</param>
    /// <param name="zh">可选中文显示名。Optional Simplified Chinese display name.</param>
    /// <param name="en">可选英文显示名。Optional English display name.</param>
    /// <param name="preferredId">可选优先整数 ID。Optional preferred int ID.</param>
    /// <returns>物品流式构建器。Fluent item proto builder.</returns>
    public ItemProtoBuilder CloneItem(string stableKey, int sourceItemId, string? zh = null, string? en = null, int preferredId = 0)
    {
        var source = FindItem(sourceItemId)
            ?? throw new InvalidOperationException($"Source item {sourceItemId} was not found when cloning '{stableKey}'.");
        var clone = ItemProtoBuilder.CloneItemFields(source);
        if (zh != null || en != null)
        {
            var nameKey = RegisterBilingualName("item", stableKey, zh, en);
            clone.Name = nameKey;
            clone.name = nameKey;
        }

        clone.ID = 0;
        RegisterItem(clone, ProtoStableId.Of(stableKey, preferredId));
        return new ItemProtoBuilder(OwnerModGuid, stableKey, clone);
    }

    /// <summary>
    /// 克隆一个已有建筑物品原型并自动分配独立模型索引克隆 ModelProto 与 PrefabDesc。
    /// Clones an existing building item proto and automatically allocates a free model index to clone its ModelProto and PrefabDesc.
    /// </summary>
    /// <param name="stableKey">模组内稳定字符串键。Stable string key inside this mod.</param>
    /// <param name="sourceItemId">来源建筑物品 ID。Source building item ID.</param>
    /// <param name="zh">可选中文显示名。Optional Simplified Chinese display name.</param>
    /// <param name="en">可选英文显示名。Optional English display name.</param>
    /// <param name="preferredId">可选优先物品整数 ID。Optional preferred item int ID.</param>
    /// <param name="modelIndex">可选目标模型索引；0 表示自动分配空闲模型索引。Optional target model index; 0 auto-allocates a free index.</param>
    /// <returns>建筑流式构建器，可直接调用 ConfigureModel 和 ConfigurePrefab。Fluent building builder supporting ConfigureModel and ConfigurePrefab.</returns>
    public ItemProtoBuilder CloneBuilding(
        string stableKey,
        int sourceItemId,
        string? zh = null,
        string? en = null,
        int preferredId = 0,
        int modelIndex = 0)
    {
        var source = FindItem(sourceItemId)
            ?? throw new InvalidOperationException($"Source building item {sourceItemId} was not found when cloning '{stableKey}'.");
        var clone = ItemProtoBuilder.CloneItemFields(source);
        if (zh != null || en != null)
        {
            var nameKey = RegisterBilingualName("item", stableKey, zh, en);
            clone.Name = nameKey;
            clone.name = nameKey;
        }

        clone.ID = 0;
        var models = CloneModels(source, stableKey, modelIndex);
        if (models.Length != 0)
        {
            clone.ModelIndex = models[0].ID;
            clone.ModelCount = models.Length;
        }
        RegisterItem(clone, ProtoStableId.Of(stableKey, preferredId));
        return new ItemProtoBuilder(OwnerModGuid, stableKey, clone, models);
    }

    /// <summary>
    /// 创建并注册一个带稳定字符串 ID 的配方原型，返回流式构建器。
    /// Creates and registers a recipe proto with a stable string ID, returning a fluent builder.
    /// </summary>
    /// <param name="stableKey">模组内稳定字符串键。Stable string key inside this mod.</param>
    /// <param name="type">配方类型。Recipe type.</param>
    /// <param name="timeSpend">制作耗时（帧，60 帧 = 1 秒）。Craft time in ticks (60 ticks = 1s).</param>
    /// <param name="zh">可选中文显示名。Optional Simplified Chinese display name.</param>
    /// <param name="en">可选英文显示名。Optional English display name.</param>
    /// <param name="preferredId">可选优先整数 ID。Optional preferred int ID.</param>
    /// <returns>配方流式构建器。Fluent recipe proto builder.</returns>
    public RecipeProtoBuilder CreateRecipe(
        string stableKey,
        ERecipeType type = ERecipeType.Assemble,
        int timeSpend = 60,
        string? zh = null,
        string? en = null,
        int preferredId = 0)
    {
        var nameKey = RegisterBilingualName("recipe", stableKey, zh, en);
        var recipe = new RecipeProto
        {
            Name = nameKey,
            name = nameKey,
            Type = type,
            TimeSpend = Math.Max(1, timeSpend),
            Explicit = true,
            Items = Array.Empty<int>(),
            ItemCounts = Array.Empty<int>(),
            Results = Array.Empty<int>(),
            ResultCounts = Array.Empty<int>(),
            Description = string.Empty,
            IconPath = string.Empty,
            IconTag = string.Empty
        };
        RegisterRecipe(recipe, ProtoStableId.Of(stableKey, preferredId));
        return new RecipeProtoBuilder(OwnerModGuid, stableKey, recipe);
    }

    /// <summary>
    /// 创建并注册一个带稳定字符串 ID 的科技原型，返回流式构建器。
    /// Creates and registers a tech proto with a stable string ID, returning a fluent builder.
    /// </summary>
    /// <param name="stableKey">模组内稳定字符串键。Stable string key inside this mod.</param>
    /// <param name="zh">可选中文显示名。Optional Simplified Chinese display name.</param>
    /// <param name="en">可选英文显示名。Optional English display name.</param>
    /// <param name="hashNeeded">研发所需哈希值。Hash needed to research.</param>
    /// <param name="preferredId">优先编号达到 2000 时默认进入升级页，自动编号默认进入科技页。Preferred IDs of 2000 or higher default to upgrades. Automatic IDs default to technology.</param>
    /// <returns>科技流式构建器。Fluent tech proto builder.</returns>
    public TechProtoBuilder CreateTech(
        string stableKey,
        string? zh = null,
        string? en = null,
        long hashNeeded = 3600,
        int preferredId = 0)
    {
        var nameKey = RegisterBilingualName("tech", stableKey, zh, en);
        var tech = new TechProto
        {
            Name = nameKey,
            name = nameKey,
            Published = true,
            IsLabTech = true,
            HashNeeded = Math.Max(1L, hashNeeded),
            Desc = string.Empty,
            Conclusion = string.Empty,
            IconPath = string.Empty,
            IconTag = string.Empty,
            PreTechs = Array.Empty<int>(),
            PreTechsImplicit = Array.Empty<int>(),
            Items = Array.Empty<int>(),
            ItemPoints = Array.Empty<int>(),
            UnlockRecipes = Array.Empty<int>(),
            UnlockFunctions = Array.Empty<int>(),
            UnlockValues = Array.Empty<double>(),
            AddItems = Array.Empty<int>(),
            AddItemCounts = Array.Empty<int>(),
            PropertyOverrideItems = Array.Empty<int>(),
            PropertyItemCounts = Array.Empty<int>(),
            PreItem = Array.Empty<int>()
        };
        RegisterTech(tech, ProtoStableId.Of(stableKey, preferredId));
        tech.SetPage(TechPageRuntime.DefaultPage(preferredId));
        return new TechProtoBuilder(OwnerModGuid, stableKey, tech);
    }

    private string RegisterBilingualName(string category, string stableKey, string? zh, string? en)
    {
        var key = OwnerModGuid + "." + category + "." + stableKey + ".name";
        if (zh != null)
        {
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, "zhCN", zh, OwnerModGuid));
        }

        if (en != null)
        {
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, "enUS", en, OwnerModGuid));
        }

        if (zh != null && en == null)
        {
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, "enUS", zh, OwnerModGuid));
        }
        else if (en != null && zh == null)
        {
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, "zhCN", en, OwnerModGuid));
        }

        return zh != null || en != null ? key : stableKey;
    }
}
