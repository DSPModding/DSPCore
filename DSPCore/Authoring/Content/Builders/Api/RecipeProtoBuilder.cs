using System;
using System.Collections.Generic;
using System.Reflection;

namespace DSPCore;

/// <summary>
/// 配方原型的流式构建器，原生支持跨模组字符串稳定 ID 引用原料、产物与解锁科技。
/// Fluent builder for recipe protos with native string stable-ID references for inputs, outputs, and unlock techs.
/// </summary>
public sealed class RecipeProtoBuilder
{
    private readonly ProtoPhaseContext? origin = ProtoRegistrationRuntime.Current;
    private readonly string ownerModGuid;
    private readonly string stableKey;
    internal bool ExplicitGrid { get; set; }
    private readonly List<(bool Input, int Index, string Key, int Count)> pending = new();

    internal RecipeProtoBuilder(string ownerModGuid, string stableKey, RecipeProto proto)
    {
        this.ownerModGuid = ownerModGuid;
        this.stableKey = stableKey;
        Proto = proto;
    }

    /// <summary>
    /// 正在构建的配方原型实例。
    /// The underlying recipe proto being built.
    /// </summary>
    public RecipeProto Proto { get; }

    /// <summary>直接取得已登记的配方原型，空构建器返回空值。Returns the registered recipe proto or null for a null builder.</summary>
    public static implicit operator RecipeProto(RecipeProtoBuilder builder) => builder?.Proto!;

    /// <summary>
    /// 跨模组标准稳定标识符（格式：ownerModGuid:stableKey）。
    /// Canonical cross-mod stable identifier (format: ownerModGuid:stableKey).
    /// </summary>
    public string QualifiedKey => ProtoStableId.Qualify(ownerModGuid, stableKey);

    /// <summary>
    /// 配方已分配的运行时整数 ID。
    /// Assigned runtime integer ID of the recipe.
    /// </summary>
    public int Id => Proto.ID;

    /// <summary>覆盖显示名本地化键，空白值保留现名。Overrides the name localization key and keeps the current name for blank input.</summary>
    public RecipeProtoBuilder Name(string nameKey)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        if (!string.IsNullOrWhiteSpace(nameKey)) Proto.Name = nameKey;
        return this;
    }

    /// <summary>
    /// 添加一个整数 ID 原料。
    /// Adds an input ingredient by integer item ID.
    /// </summary>
    public RecipeProtoBuilder Input(int itemId, int count = 1)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        ValidatePositive(itemId, nameof(itemId));
        ValidatePositive(count, nameof(count));
        Insert(true, int.MaxValue, itemId, count);
        return this;
    }

    /// <summary>
    /// 添加一个稳定键原料（不带冒号默认当前模组，带冒号支持 modGuid:key 跨模组引用）。
    /// Adds an input ingredient by stable key (local key or cross-mod 'modGuid:key').
    /// </summary>
    public RecipeProtoBuilder Input(string itemKeyOrQualifiedKey, int count = 1)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        ValidateKey(itemKeyOrQualifiedKey, nameof(itemKeyOrQualifiedKey));
        ValidatePositive(count, nameof(count));
        AddSymbol(true, itemKeyOrQualifiedKey, count);
        return this;
    }

    /// <summary>
    /// 添加一个整数 ID 产物。
    /// Adds an output result by integer item ID.
    /// </summary>
    public RecipeProtoBuilder Output(int itemId, int count = 1)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        ValidatePositive(itemId, nameof(itemId));
        ValidatePositive(count, nameof(count));
        Insert(false, int.MaxValue, itemId, count);
        return this;
    }

    /// <summary>
    /// 添加一个稳定键产物（不带冒号默认当前模组，带冒号支持 modGuid:key 跨模组引用）。
    /// Adds an output result by stable key (local key or cross-mod 'modGuid:key').
    /// </summary>
    public RecipeProtoBuilder Output(string itemKeyOrQualifiedKey, int count = 1)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        ValidateKey(itemKeyOrQualifiedKey, nameof(itemKeyOrQualifiedKey));
        ValidatePositive(count, nameof(count));
        AddSymbol(false, itemKeyOrQualifiedKey, count);
        return this;
    }

    /// <summary>
    /// 设置配方在自定义分页中的 GridIndex。
    /// Sets the recipe's GridIndex on a custom tab.
    /// </summary>
    public RecipeProtoBuilder Grid(TabSlot tab, int row, int index)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        ExplicitGrid = true;
        Proto.GridIndex = TabSlot.GridIndex(tab, row, index);
        return this;
    }

    /// <summary>
    /// 设置配方在原版分类编号中的 GridIndex。
    /// Sets the recipe's GridIndex using a vanilla category number.
    /// </summary>
    internal RecipeProtoBuilder Grid(int tab, int row, int index)
    {
        ExplicitGrid = true;
        Proto.GridIndex = TabSlot.GridIndex(tab, row, index);
        return this;
    }

    /// <summary>
    /// 设置是否允许机甲手搓。
    /// Sets whether the recipe can be handcrafted in the replicator.
    /// </summary>
    public RecipeProtoBuilder Handcraft(bool enabled = true)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        Proto.Handcraft = enabled;
        return this;
    }

    /// <summary>
    /// 设置配方是否允许增产。
    /// Sets whether the recipe supports productivity.
    /// </summary>
    public RecipeProtoBuilder Productive(bool productive = true)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        Proto.SetProductive(productive);
        return this;
    }

    /// <summary>设置原版配方的显式标志。Sets the vanilla recipe's Explicit flag.</summary>
    public RecipeProtoBuilder ShowAsExplicit(bool enabled = true)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        Proto.Explicit = enabled;
        return this;
    }

    /// <summary>按秒设置耗时，四舍五入到最近的帧且至少一帧。Sets duration in seconds, rounded to the nearest tick with a one-tick minimum.</summary>
    public RecipeProtoBuilder TimeSeconds(double seconds) => TimeSpend(ToTicks(seconds));

    // RecipeExecuteData stores the accelerated duration in units of 1/100000 tick.
    internal const int MaxTimeSpend = int.MaxValue / 100000;

    internal static int ToTicks(double seconds)
    {
        double ticks = Math.Round(seconds * 60, MidpointRounding.AwayFromZero);
        if (!(seconds > 0) || ticks > MaxTimeSpend) throw new ArgumentOutOfRangeException(nameof(seconds));
        return Math.Max(1, (int)ticks);
    }

    /// <summary>
    /// 设置配方耗费帧数（60 帧 = 1 秒）。
    /// Sets the recipe craft duration in game ticks (60 ticks = 1 second).
    /// </summary>
    public RecipeProtoBuilder TimeSpend(int ticks)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        if (ticks is <= 0 or > MaxTimeSpend) throw new ArgumentOutOfRangeException(nameof(ticks));
        Proto.TimeSpend = ticks;
        return this;
    }

    /// <summary>按路径绑定配方图标，主路径加载失败时尝试备用路径。Binds the recipe icon by path and tries the fallback path if loading fails.</summary>
    public RecipeProtoBuilder Icon(string assetPath, string? fallbackPath = null)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        if (string.IsNullOrWhiteSpace(assetPath)) throw new ArgumentException("An icon path is required.", nameof(assetPath));
        return BindIcon(DspCore.Resources.ResolvePath(ownerModGuid, assetPath), virtualPath: assetPath, fallbackPath: fallbackPath);
    }

    /// <summary>将 AB 包中的图标绑定到配方。 Binds an AssetBundle icon to the recipe.</summary>
    internal RecipeProtoBuilder IconFromAssetBundle(string bundlePath, string assetName, string? fallbackIconId = null) =>
        BindIcon(IconAssetPaths.AssetBundle(bundlePath, assetName), fallbackIconId);

    /// <summary>从指定程序集读取嵌入图标，默认使用绑定模组的程序集。Loads an embedded icon from the specified assembly or the bound mod assembly by default.</summary>
    internal RecipeProtoBuilder IconFromEmbedded(string resourceName, string? fallbackIconId = null, Assembly? assembly = null) =>
        BindIcon(IconAssetPaths.Embedded(assembly ?? DspCore.Diagnostics.GetBoundAssembly(ownerModGuid), resourceName), fallbackIconId);

    private RecipeProtoBuilder BindIcon(string path, string? fallbackIconId = null, string? virtualPath = null, string? fallbackPath = null)
    {
        VirtualIcons.AssignIconPath(Proto, new IconDescriptor(ownerModGuid + ".icon.recipe." + stableKey, ownerModGuid, path, fallbackIconId, ProtoKind.Recipe, Proto.ID)
        {
            TargetProtoIdResolver = () => Proto.ID,
            VirtualPath = virtualPath
        }, fallbackPath);
        return this;
    }

    /// <summary>
    /// 将该配方挂载到指定整数 ID 科技的解锁配方列表中。
    /// Attaches this recipe to the unlock list of a tech by integer tech ID.
    /// </summary>
    public RecipeProtoBuilder UnlockByTech(int techId)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        ProtoBuilderResolutionRuntime.DeferUnlock(() => AttachToTech(techId));
        return this;
    }

    /// <summary>
    /// 将该配方挂载到指定稳定键科技的解锁配方列表中。
    /// Attaches this recipe to the unlock list of a tech by stable key.
    /// </summary>
    public RecipeProtoBuilder UnlockByTech(string techKeyOrQualifiedKey)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        ProtoBuilderResolutionRuntime.DeferUnlock(() =>
        {
            if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Tech, ownerModGuid, techKeyOrQualifiedKey, out var techId))
            {
                AttachToTech(techId);
            }
            else
            {
                ProtoBuilderResolutionRuntime.Reject(Proto, $"Missing unlock technology '{techKeyOrQualifiedKey}'.");
            }
        });
        return this;
    }

    /// <summary>将配方加入已登记的类型，保留原有定义。Adds the recipe to a registered type while preserving its definition.</summary>
    internal RecipeProtoBuilder RecipeType(string recipeTypeId)
    {
        if (string.IsNullOrWhiteSpace(recipeTypeId)) throw new ArgumentException("A recipe type ID is required.", nameof(recipeTypeId));
        ProtoBuilderResolutionRuntime.Defer(Proto, () => ProtoBuilderResolutionRuntime.BindType(Proto, () =>
        {
            var id = recipeTypeId.Contains(":") ? recipeTypeId.Trim() : LocalTypeId(recipeTypeId);
            if (Proto.ID > 0 && !DspCore.GameEnums.TryBindExistingRecipeType(id, Proto.ID))
            {
                DspCore.Diagnostics.Warn(ownerModGuid, "builder.recipe.type.missing", $"Unknown recipe type '{recipeTypeId}'.", QualifiedKey);
                ProtoBuilderResolutionRuntime.Reject(Proto, $"Unknown recipe type '{recipeTypeId}'.");
            }
        }));
        return this;
    }

    /// <summary>用本地或跨模组建筑物品稳定键声明配方类型。Declares a recipe type with local or qualified machine item keys.</summary>
    internal RecipeProtoBuilder RecipeType(string recipeTypeId, string displayName, string assemblerItemKey, params string[] additionalAssemblerItemKeys)
    {
        if (additionalAssemblerItemKeys == null) throw new ArgumentNullException(nameof(additionalAssemblerItemKeys));
        ValidateKey(assemblerItemKey, nameof(assemblerItemKey));
        var keys = new string[additionalAssemblerItemKeys.Length + 1];
        keys[0] = assemblerItemKey;
        additionalAssemblerItemKeys.CopyTo(keys, 1);
        for (int i = 1; i < keys.Length; i++) ValidateKey(keys[i], nameof(additionalAssemblerItemKeys));
        ProtoBuilderResolutionRuntime.Defer(Proto, () =>
        {
            if (Proto.ID <= 0) return;
            var ids = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, ownerModGuid, keys[i], out ids[i])) continue;
                DspCore.Diagnostics.Warn(ownerModGuid, "builder.recipe.machine.missing", $"Unknown machine '{keys[i]}' for recipe type '{recipeTypeId}'.", QualifiedKey);
                ProtoBuilderResolutionRuntime.Reject(Proto, $"Unknown machine '{keys[i]}' for recipe type '{recipeTypeId}'.");
                return;
            }
            ProtoBuilderResolutionRuntime.BindType(Proto, () => DspCore.GameEnums.BindRecipe(LocalTypeId(recipeTypeId), ownerModGuid, displayName, Proto.ID, ids));
        });
        return this;
    }

    /// <summary>
    /// 将配方绑定到自定义配方类型并指定允许使用的制造机器物品 ID。
    /// Binds this recipe to a custom recipe type and specifies allowed machine item IDs.
    /// </summary>
    internal RecipeProtoBuilder RecipeType(string recipeTypeId, string displayName, params int[] assemblerItemIds)
    {
        ProtoBuilderResolutionRuntime.Defer(Proto, () =>
        {
            if (Proto.ID > 0)
            {
                ProtoBuilderResolutionRuntime.BindType(Proto, () => DspCore.GameEnums.BindRecipe(LocalTypeId(recipeTypeId), ownerModGuid, displayName, Proto.ID, assemblerItemIds));
            }
        });
        return this;
    }

    /// <summary>
    /// 对底层 RecipeProto 执行自定义配置。
    /// Applies custom configuration to the underlying RecipeProto.
    /// </summary>
    public RecipeProtoBuilder Configure(Action<RecipeProto> configure)
    {
        ProtoRegistrationRuntime.CheckBuilder(origin, ownerModGuid);
        configure?.Invoke(Proto);
        return this;
    }

    internal void InheritPresentation(ItemProto product)
    {
        Proto.GridIndex = product.GridIndex;
        Proto.Description = product.Description;
        Proto.IconTag = product.IconTag;
    }

    private string LocalTypeId(string id)
    {
        if (id != null && id.Contains(":")) throw new ArgumentException("Expected a local recipe type key.", nameof(id));
        return ProtoStableId.Qualify(ownerModGuid, id!);
    }

    private void AddSymbol(bool input, string key, int count)
    {
        if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, ownerModGuid, key, out var id))
        {
            Insert(input, int.MaxValue, id, count);
            return;
        }
        if (pending.Count == 0) ProtoBuilderResolutionRuntime.Defer(Proto, ResolvePending);
        pending.Add((input, (input ? Proto.Items : Proto.Results)?.Length ?? 0, key, count));
    }

    private void ResolvePending()
    {
        // Insert backwards so adjacent forward references retain declaration order without replaying later edits.
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            var entry = pending[i];
            if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, ownerModGuid, entry.Key, out var id))
                Insert(entry.Input, entry.Index, id, entry.Count);
            else
                ProtoBuilderResolutionRuntime.Reject(Proto, $"Missing {(entry.Input ? "input" : "output")} '{entry.Key}'.");
        }
        pending.Clear();
    }

    private static void ValidatePositive(int value, string paramName)
    {
        if (value <= 0) throw new ArgumentOutOfRangeException(paramName, "Value must be positive.");
    }

    private static void ValidateKey(string key, string paramName)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A stable item key is required.", paramName);
    }

    private void Insert(bool input, int index, int id, int count)
    {
        if (id <= 0) return;
        var ids = (input ? Proto.Items : Proto.Results) ?? Array.Empty<int>();
        var counts = (input ? Proto.ItemCounts : Proto.ResultCounts) ?? Array.Empty<int>();
        if (ids.Length != counts.Length) throw new InvalidOperationException($"Mismatched item counts in recipe {QualifiedKey}.");
        ids = ProtoBuilderResolutionRuntime.Insert(ids, index, id);
        counts = ProtoBuilderResolutionRuntime.Insert(counts, index, count);
        if (input) { Proto.Items = ids; Proto.ItemCounts = counts; }
        else { Proto.Results = ids; Proto.ResultCounts = counts; }
    }

    private void AttachToTech(int techId)
    {
        if (techId <= 0) ProtoBuilderResolutionRuntime.Reject(Proto, $"Invalid unlock technology {techId}.");
        if (Proto.ID <= 0 || techId <= 0)
        {
            return;
        }

        var tech = new ProtoAccessView(DspCore.ProtoRegistration, CoreDataPhase.DataFinalFixes).FindTech(techId);
        if (tech == null)
        {
            ProtoBuilderResolutionRuntime.Reject(Proto, $"Missing unlock technology {techId}.");
            return;
        }

        if (ProtoBuilderResolutionRuntime.IsStaged(Proto))
        {
            ProtoBuilderResolutionRuntime.Unlocks.Add((Proto, tech));
            return;
        }
        AppendUnlock(tech, Proto.ID);
    }

    internal static void AppendUnlock(TechProto tech, int recipeId)
    {
        var existing = tech.UnlockRecipes ?? Array.Empty<int>();
        if (Array.IndexOf(existing, recipeId) >= 0)
        {
            return;
        }

        var merged = new int[existing.Length + 1];
        Array.Copy(existing, merged, existing.Length);
        merged[existing.Length] = recipeId;
        tech.UnlockRecipes = merged;
    }
}
