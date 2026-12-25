using System;
using System.Collections.Generic;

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

    internal ProtoAccessView Access { get; }

    /// <summary>当前阶段是否适合修改已有原型。Indicates whether this phase allows editing existing protos.</summary>
    public bool CanMutate => Access.CanMutate;

    /// <summary>获取当前阶段可见的教程快照。Gets a snapshot of tutorials visible in this phase.</summary>
    public IReadOnlyList<TutorialProto> Tutorials => Access.Tutorials();

    /// <summary>获取当前阶段可见的物品快照。Gets a snapshot of items visible in this phase.</summary>
    public IReadOnlyList<ItemProto> Items => Access.Items();

    /// <summary>获取当前阶段可见的配方快照。Gets a snapshot of recipes visible in this phase.</summary>
    public IReadOnlyList<RecipeProto> Recipes => Access.Recipes();

    /// <summary>获取当前阶段可见的科技快照。Gets a snapshot of techs visible in this phase.</summary>
    public IReadOnlyList<TechProto> Techs => Access.Techs();

    /// <summary>
    /// 立即刷新原版与模组间的物品、配方和科技关系。Refreshes item, recipe and tech relationships across vanilla and registered content immediately.
    /// </summary>
    public void RefreshVanillaProtos()
    {
        ProtoRegistrationRuntime.CheckContext(this);
        ProtoRegistrationRuntime.RefreshVanillaProtos();
    }

    /// <summary>
    /// 查找当前阶段可见物品原型。
    /// Finds an item proto visible in the current phase.
    /// </summary>
    /// <param name="itemId">物品 ID。Item ID.</param>
    /// <returns>物品原型；缺失时抛出异常。Item proto, throws if missing.</returns>
    public ItemProto GetItem(int itemId) =>
        TryGetItem(itemId, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Item '{itemId}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 ItemProto。Tries to find a visible ItemProto in this phase.</summary>
    public bool TryGetItem(int itemId, out ItemProto proto)
    {
        proto = (Access.FindItem(itemId))!;
        return proto != null;
    }

    /// <summary>
    /// 按稳定键查找当前阶段可见物品原型；不带冒号时默认查询当前模组，带冒号时按 modGuid:key 跨模组查询。
    /// Finds a visible item proto by stable key; keys without ':' default to the current mod, while 'modGuid:key' queries across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <returns>物品原型；缺失时抛出异常。Item proto, throws if missing.</returns>
    public ItemProto GetItem(string keyOrQualifiedKey) =>
        TryGetItem(keyOrQualifiedKey, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Item '{keyOrQualifiedKey}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 ItemProto。Tries to find a visible ItemProto in this phase.</summary>
    public bool TryGetItem(string keyOrQualifiedKey, out ItemProto proto)
    {
        proto = (ResolveKeyParts(keyOrQualifiedKey, out var owner, out var key)
            ? Access.FindItem(owner, key)
            : null)!;
        return proto != null;
    }

    /// <summary>
    /// 查找当前阶段可见配方原型。
    /// Finds a recipe proto visible in the current phase.
    /// </summary>
    /// <param name="recipeId">配方 ID。Recipe ID.</param>
    /// <returns>配方原型；缺失时抛出异常。Recipe proto, throws if missing.</returns>
    public RecipeProto GetRecipe(int recipeId) =>
        TryGetRecipe(recipeId, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Recipe '{recipeId}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 RecipeProto。Tries to find a visible RecipeProto in this phase.</summary>
    public bool TryGetRecipe(int recipeId, out RecipeProto proto)
    {
        proto = (Access.FindRecipe(recipeId))!;
        return proto != null;
    }

    /// <summary>
    /// 按稳定键查找当前阶段可见配方原型；不带冒号时默认查询当前模组，带冒号时按 modGuid:key 跨模组查询。
    /// Finds a visible recipe proto by stable key; keys without ':' default to the current mod, while 'modGuid:key' queries across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <returns>配方原型；缺失时抛出异常。Recipe proto, throws if missing.</returns>
    public RecipeProto GetRecipe(string keyOrQualifiedKey) =>
        TryGetRecipe(keyOrQualifiedKey, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Recipe '{keyOrQualifiedKey}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 RecipeProto。Tries to find a visible RecipeProto in this phase.</summary>
    public bool TryGetRecipe(string keyOrQualifiedKey, out RecipeProto proto)
    {
        proto = (ResolveKeyParts(keyOrQualifiedKey, out var owner, out var key)
            ? Access.FindRecipe(owner, key)
            : null)!;
        return proto != null;
    }

    /// <summary>
    /// 查找当前阶段可见科技原型。
    /// Finds a tech proto visible in the current phase.
    /// </summary>
    /// <param name="techId">科技 ID。Tech ID.</param>
    /// <returns>科技原型；缺失时抛出异常。Tech proto, throws if missing.</returns>
    public TechProto GetTech(int techId) =>
        TryGetTech(techId, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Tech '{techId}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 TechProto。Tries to find a visible TechProto in this phase.</summary>
    public bool TryGetTech(int techId, out TechProto proto)
    {
        proto = (Access.FindTech(techId))!;
        return proto != null;
    }

    /// <summary>
    /// 按稳定键查找当前阶段可见科技原型；不带冒号时默认查询当前模组，带冒号时按 modGuid:key 跨模组查询。
    /// Finds a visible tech proto by stable key; keys without ':' default to the current mod, while 'modGuid:key' queries across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <returns>科技原型；缺失时抛出异常。Tech proto, throws if missing.</returns>
    public TechProto GetTech(string keyOrQualifiedKey) =>
        TryGetTech(keyOrQualifiedKey, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Tech '{keyOrQualifiedKey}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 TechProto。Tries to find a visible TechProto in this phase.</summary>
    public bool TryGetTech(string keyOrQualifiedKey, out TechProto proto)
    {
        proto = (ResolveKeyParts(keyOrQualifiedKey, out var owner, out var key)
            ? Access.FindTech(owner, key)
            : null)!;
        return proto != null;
    }

    /// <summary>
    /// 查找当前阶段可见教程原型。
    /// Finds a tutorial proto visible in the current phase.
    /// </summary>
    /// <param name="tutorialId">教程 ID。Tutorial ID.</param>
    /// <returns>教程原型；缺失时抛出异常。Tutorial proto, throws if missing.</returns>
    public TutorialProto GetTutorial(int tutorialId) =>
        TryGetTutorial(tutorialId, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Tutorial '{tutorialId}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 TutorialProto。Tries to find a visible TutorialProto in this phase.</summary>
    public bool TryGetTutorial(int tutorialId, out TutorialProto proto)
    {
        proto = (Access.FindTutorial(tutorialId))!;
        return proto != null;
    }

    /// <summary>
    /// 按稳定键查找当前阶段可见教程原型；不带冒号时默认查询当前模组，带冒号时按 modGuid:key 跨模组查询。
    /// Finds a visible tutorial proto by stable key; keys without ':' default to the current mod, while 'modGuid:key' queries across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <returns>教程原型；缺失时抛出异常。Tutorial proto, throws if missing.</returns>
    public TutorialProto GetTutorial(string keyOrQualifiedKey) =>
        TryGetTutorial(keyOrQualifiedKey, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Tutorial '{keyOrQualifiedKey}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 TutorialProto。Tries to find a visible TutorialProto in this phase.</summary>
    public bool TryGetTutorial(string keyOrQualifiedKey, out TutorialProto proto)
    {
        proto = (ResolveKeyParts(keyOrQualifiedKey, out var owner, out var key)
            ? Access.FindTutorial(owner, key)
            : null)!;
        return proto != null;
    }

    /// <summary>
    /// 尝试把稳定键解析为运行时物品 ID；不带冒号默认当前模组，带冒号按 modGuid:key 跨模组解析。
    /// Tries to resolve a stable key into a runtime item ID; keys without ':' default to the current mod, while 'modGuid:key' resolves across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <param name="itemId">解析出的物品 ID。Resolved item ID.</param>
    /// <returns>解析成功返回 true。Returns true when resolved.</returns>
    public bool TryGetItemId(string keyOrQualifiedKey, out int itemId)
    {
        return TryGetId(ProtoKind.Item, keyOrQualifiedKey, out itemId);
    }

    /// <summary>
    /// 尝试把稳定键解析为运行时配方 ID；不带冒号默认当前模组，带冒号按 modGuid:key 跨模组解析。
    /// Tries to resolve a stable key into a runtime recipe ID; keys without ':' default to the current mod, while 'modGuid:key' resolves across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <param name="recipeId">解析出的配方 ID。Resolved recipe ID.</param>
    /// <returns>解析成功返回 true。Returns true when resolved.</returns>
    public bool TryGetRecipeId(string keyOrQualifiedKey, out int recipeId)
    {
        return TryGetId(ProtoKind.Recipe, keyOrQualifiedKey, out recipeId);
    }

    /// <summary>
    /// 尝试把稳定键解析为运行时科技 ID；不带冒号默认当前模组，带冒号按 modGuid:key 跨模组解析。
    /// Tries to resolve a stable key into a runtime tech ID; keys without ':' default to the current mod, while 'modGuid:key' resolves across mods.
    /// </summary>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <param name="techId">解析出的科技 ID。Resolved tech ID.</param>
    /// <returns>解析成功返回 true。Returns true when resolved.</returns>
    public bool TryGetTechId(string keyOrQualifiedKey, out int techId)
    {
        return TryGetId(ProtoKind.Tech, keyOrQualifiedKey, out techId);
    }

    /// <summary>
    /// 尝试把稳定键解析为运行时原型 ID；不带冒号默认当前模组，带冒号按 modGuid:key 跨模组解析。
    /// Tries to resolve a stable key into a runtime proto ID; keys without ':' default to the current mod, while 'modGuid:key' resolves across mods.
    /// </summary>
    /// <param name="kind">原型种类。Proto kind.</param>
    /// <param name="keyOrQualifiedKey">模组内稳定键或跨模组标识符。Local stable key or cross-mod identifier.</param>
    /// <param name="runtimeId">解析出的运行时 ID。Resolved runtime ID.</param>
    /// <returns>解析成功返回 true。Returns true when resolved.</returns>
    public bool TryGetId(ProtoKind kind, string keyOrQualifiedKey, out int runtimeId)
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

    /// <summary>沿用现有编号在当前阶段注册物品。Registers an item with its existing ID in this phase.</summary>
    public ItemProto RegisterItem(ItemProto proto, string? purpose = null)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.RegisterItem(proto, OwnerModGuid, Phase, purpose);
        return proto;
    }

    /// <summary>以本地稳定身份注册物品并立即分配编号。Registers an item with a local stable identity and assigns its ID immediately.</summary>
    public ItemProto RegisterItem(ProtoStableId stableId, ItemProto proto, string? purpose = null)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.RegisterItem(proto, OwnerModGuid, stableId, Phase, purpose);
        return proto;
    }

    /// <summary>沿用现有编号在当前阶段注册配方。Registers a recipe with its existing ID in this phase.</summary>
    public RecipeProto RegisterRecipe(RecipeProto proto, string? purpose = null)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.RegisterRecipe(proto, OwnerModGuid, Phase, purpose);
        return proto;
    }

    /// <summary>以本地稳定身份注册配方并立即分配编号。Registers a recipe with a local stable identity and assigns its ID immediately.</summary>
    public RecipeProto RegisterRecipe(ProtoStableId stableId, RecipeProto proto, string? purpose = null)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.RegisterRecipe(proto, OwnerModGuid, stableId, Phase, purpose);
        return proto;
    }

    /// <summary>沿用现有编号在当前阶段注册科技。Registers a tech with its existing ID in this phase.</summary>
    public TechProto RegisterTech(TechProto proto, string? purpose = null)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.RegisterTech(proto, OwnerModGuid, Phase, purpose);
        return proto;
    }

    /// <summary>以本地稳定身份注册科技并立即分配编号。Registers a tech with a local stable identity and assigns its ID immediately.</summary>
    public TechProto RegisterTech(ProtoStableId stableId, TechProto proto, string? purpose = null)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.RegisterTech(proto, OwnerModGuid, stableId, Phase, purpose);
        return proto;
    }

    /// <summary>创建物品，名称默认为稳定键。Creates an item named after its stable key.</summary>
    internal ItemProtoBuilder CreateItem(ProtoStableId stableId)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        ProtoRegistrationRuntime.CheckContext(this);
        var item = new ItemProto
        {
            Name = stableId.Key,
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
        RegisterItem(stableId, item);
        return new ItemProtoBuilder(OwnerModGuid, stableId.Key, item);
    }

    /// <summary>按编号克隆物品，默认使用新稳定键作为名称。Clones an item using its new key as the default name.</summary>
    public ItemProtoBuilder CloneItem(ProtoStableId stableId, int sourceItemId) =>
        CloneFrom(stableId, GetItem(sourceItemId), null);

    /// <summary>克隆建筑及其模型，模型起始编号默认自动分配。Clones a building and its models with an automatically assigned starting index by default.</summary>
    public ItemProtoBuilder CloneBuilding(ProtoStableId stableId, int sourceItemId, int modelIndex = 0) =>
        CloneFrom(stableId, GetItem(sourceItemId), modelIndex);

    private ItemProtoBuilder CloneFrom(ProtoStableId stableId, ItemProto source, int? modelIndex)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        ProtoRegistrationRuntime.CheckContext(this);
        var clone = ItemProtoBuilder.CloneItemFields(source);
        clone.ID = 0;
        clone.Name = stableId.Key;
        var models = modelIndex.HasValue ? CloneModels(source, stableId.Key, modelIndex.Value) : Array.Empty<ModelProto>();
        if (models.Length != 0)
        {
            clone.ModelIndex = models[0].ID;
            clone.ModelCount = models.Length;
        }
        RegisterItem(stableId, clone);
        var builder = new ItemProtoBuilder(OwnerModGuid, stableId.Key, clone, models);
        if (models.Length > 0 && DspCore.GameEnums.GetAssemblerTypes(source) is { } inherited)
            builder.InheritAssemblerTypes(inherited);
        return builder;
    }

    internal RecipeProtoBuilder CreateRecipe(ProtoStableId stableId, ERecipeType type = ERecipeType.Assemble, int ticks = 60)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        ProtoRegistrationRuntime.CheckContext(this);
        var recipe = new RecipeProto
        {
            Name = stableId.Key,
            Type = type,
            TimeSpend = ticks,
            Handcraft = true,
            NonProductive = false,
            Explicit = true,
            Items = Array.Empty<int>(),
            ItemCounts = Array.Empty<int>(),
            Results = Array.Empty<int>(),
            ResultCounts = Array.Empty<int>(),
            Description = string.Empty,
            IconPath = string.Empty,
            IconTag = string.Empty
        };
        RegisterRecipe(stableId, recipe);
        return new RecipeProtoBuilder(OwnerModGuid, stableId.Key, recipe);
    }

    /// <summary>创建默认需要 3600 哈希的科技，优先编号从 2000 起默认放入升级页。Creates a 3600-hash technology, defaulting to the upgrade page for preferred IDs of 2000 or higher.</summary>
    internal TechProtoBuilder CreateTech(ProtoStableId stableId)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        ProtoRegistrationRuntime.CheckContext(this);
        var tech = new TechProto
        {
            Name = stableId.Key,
            Published = true,
            IsLabTech = true,
            HashNeeded = 3600,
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
        RegisterTech(stableId, tech);
        tech.SetPage(TechPageRuntime.DefaultPage(stableId.PreferredId));
        return new TechProtoBuilder(OwnerModGuid, stableId.Key, tech);
    }
}
