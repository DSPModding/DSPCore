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
    private readonly string ownerModGuid;
    private readonly string stableKey;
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

    /// <summary>
    /// 添加一个整数 ID 原料。
    /// Adds an input ingredient by integer item ID.
    /// </summary>
    public RecipeProtoBuilder Input(int itemId, int count)
    {
        ValidatePositive(itemId, nameof(itemId));
        ValidatePositive(count, nameof(count));
        Insert(true, int.MaxValue, itemId, count);
        return this;
    }

    /// <summary>
    /// 添加一个稳定键原料（不带冒号默认当前模组，带冒号支持 modGuid:key 跨模组引用）。
    /// Adds an input ingredient by stable key (local key or cross-mod 'modGuid:key').
    /// </summary>
    public RecipeProtoBuilder Input(string itemKeyOrQualifiedKey, int count)
    {
        ValidateKey(itemKeyOrQualifiedKey, nameof(itemKeyOrQualifiedKey));
        ValidatePositive(count, nameof(count));
        AddSymbol(true, itemKeyOrQualifiedKey, count);
        return this;
    }

    /// <summary>
    /// 添加一个整数 ID 产物。
    /// Adds an output result by integer item ID.
    /// </summary>
    public RecipeProtoBuilder Output(int itemId, int count)
    {
        ValidatePositive(itemId, nameof(itemId));
        ValidatePositive(count, nameof(count));
        Insert(false, int.MaxValue, itemId, count);
        return this;
    }

    /// <summary>
    /// 添加一个稳定键产物（不带冒号默认当前模组，带冒号支持 modGuid:key 跨模组引用）。
    /// Adds an output result by stable key (local key or cross-mod 'modGuid:key').
    /// </summary>
    public RecipeProtoBuilder Output(string itemKeyOrQualifiedKey, int count)
    {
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
        Proto.GridIndex = GridIndexes.From(tab, row, index);
        return this;
    }

    /// <summary>
    /// 设置配方在原版分类编号中的 GridIndex。
    /// Sets the recipe's GridIndex using a vanilla category number.
    /// </summary>
    public RecipeProtoBuilder Grid(int tab, int row, int index)
    {
        Proto.GridIndex = GridIndexes.From(tab, row, index);
        return this;
    }

    /// <summary>
    /// 设置是否允许机甲手搓。
    /// Sets whether the recipe can be handcrafted in the replicator.
    /// </summary>
    public RecipeProtoBuilder Handcraft(bool enabled = true)
    {
        Proto.Handcraft = enabled;
        return this;
    }

    /// <summary>
    /// 设置配方是否允许增产。
    /// Sets whether the recipe supports productivity.
    /// </summary>
    public RecipeProtoBuilder Productive(bool productive = true)
    {
        Proto.SetProductive(productive);
        return this;
    }

    /// <summary>设置原版配方的显式标志。Sets the vanilla recipe's Explicit flag.</summary>
    public RecipeProtoBuilder ShowAsExplicit(bool enabled = true)
    {
        Proto.Explicit = enabled;
        return this;
    }

    /// <summary>按秒设置耗时，四舍五入到最近的帧且至少一帧。Sets duration in seconds, rounded to the nearest tick with a one-tick minimum.</summary>
    public RecipeProtoBuilder TimeSeconds(double seconds)
    {
        double ticks = Math.Round(seconds * 60, MidpointRounding.AwayFromZero);
        if (!(seconds > 0) || ticks > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(seconds));
        return TimeSpend((int)ticks);
    }

    /// <summary>
    /// 设置配方耗费帧数（60 帧 = 1 秒）。
    /// Sets the recipe craft duration in game ticks (60 ticks = 1 second).
    /// </summary>
    public RecipeProtoBuilder TimeSpend(int ticks)
    {
        Proto.TimeSpend = Math.Max(1, ticks);
        return this;
    }

    /// <summary>
    /// 为配方绑定自定义图标。
    /// Binds a custom icon to the recipe.
    /// </summary>
    public RecipeProtoBuilder Icon(string assetPath, string? fallbackIconId = null)
    {
        return BindIcon(DspCore.Resources.ResolvePath(ownerModGuid, assetPath), fallbackIconId, assetPath);
    }

    /// <summary>用资源包解析配方图标路径。Resolves the recipe icon path through a resource pack.</summary>
    public RecipeProtoBuilder Icon(ModResourcePack pack, string assetPath, string? fallbackIconId = null)
    {
        if (pack == null) throw new ArgumentNullException(nameof(pack));
        return BindIcon(pack.ResolvePath(assetPath), fallbackIconId, assetPath);
    }

    /// <summary>将 AB 包中的图标绑定到配方。 Binds an AssetBundle icon to the recipe.</summary>
    public RecipeProtoBuilder IconFromAssetBundle(string bundlePath, string assetName, string? fallbackIconId = null) =>
        BindIcon(IconAssetPaths.AssetBundle(bundlePath, assetName), fallbackIconId);

    /// <summary>从绑定模组的程序集读取嵌入图标。Loads an embedded icon from the bound mod assembly.</summary>
    public RecipeProtoBuilder IconFromEmbedded(string resourceName) =>
        IconFromEmbedded(DspCore.Diagnostics.GetBoundAssembly(ownerModGuid), resourceName);

    /// <summary>将程序集中的嵌入 PNG 绑定到配方。 Binds an embedded PNG from an assembly to the recipe.</summary>
    public RecipeProtoBuilder IconFromEmbedded(Assembly assembly, string resourceName, string? fallbackIconId = null) =>
        BindIcon(IconAssetPaths.Embedded(assembly, resourceName), fallbackIconId);

    private RecipeProtoBuilder BindIcon(string path, string? fallbackIconId, string? virtualPath = null)
    {
        VirtualIcons.AssignIconPath(Proto, virtualPath);
        DspCore.Icons.Register(new IconDescriptor(ownerModGuid + ".icon.recipe." + stableKey, ownerModGuid, path, fallbackIconId, ProtoKind.Recipe, Proto.ID)
        {
            TargetProtoIdResolver = () => Proto.ID,
            VirtualPath = virtualPath
        });
        return this;
    }

    /// <summary>
    /// 将该配方挂载到指定整数 ID 科技的解锁配方列表中。
    /// Attaches this recipe to the unlock list of a tech by integer tech ID.
    /// </summary>
    public RecipeProtoBuilder UnlockByTech(int techId)
    {
        ProtoBuilderResolutionRuntime.DeferUnlock(() => AttachToTech(techId));
        return this;
    }

    /// <summary>
    /// 将该配方挂载到指定稳定键科技的解锁配方列表中。
    /// Attaches this recipe to the unlock list of a tech by stable key.
    /// </summary>
    public RecipeProtoBuilder UnlockByTech(string techKeyOrQualifiedKey)
    {
        ProtoBuilderResolutionRuntime.DeferUnlock(() =>
        {
            if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Tech, ownerModGuid, techKeyOrQualifiedKey, out var techId))
            {
                AttachToTech(techId);
            }
            else
            {
                DspCore.Logger?.LogWarning($"Recipe {QualifiedKey} references missing unlock tech '{techKeyOrQualifiedKey}'.");
            }
        });
        return this;
    }

    /// <summary>将配方加入已登记的类型，保留原有定义。Adds the recipe to a registered type while preserving its definition.</summary>
    public RecipeProtoBuilder RecipeType(string recipeTypeId)
    {
        if (string.IsNullOrWhiteSpace(recipeTypeId)) throw new ArgumentException("A recipe type ID is required.", nameof(recipeTypeId));
        ProtoBuilderResolutionRuntime.Defer(() =>
        {
            if (Proto.ID > 0 && !DspCore.GameEnums.TryBindExistingRecipeType(recipeTypeId, Proto.ID))
                DspCore.Diagnostics.Warn(ownerModGuid, "builder.recipe.type.missing", $"Unknown recipe type '{recipeTypeId}'.", QualifiedKey);
        });
        return this;
    }

    /// <summary>用本地或跨模组建筑物品稳定键声明配方类型。Declares a recipe type with local or qualified machine item keys.</summary>
    public RecipeProtoBuilder RecipeType(string recipeTypeId, string displayName, string assemblerItemKey, params string[] additionalAssemblerItemKeys)
    {
        if (additionalAssemblerItemKeys == null) throw new ArgumentNullException(nameof(additionalAssemblerItemKeys));
        ValidateKey(assemblerItemKey, nameof(assemblerItemKey));
        var keys = new string[additionalAssemblerItemKeys.Length + 1];
        keys[0] = assemblerItemKey;
        additionalAssemblerItemKeys.CopyTo(keys, 1);
        for (int i = 1; i < keys.Length; i++) ValidateKey(keys[i], nameof(additionalAssemblerItemKeys));
        ProtoBuilderResolutionRuntime.Defer(() =>
        {
            if (Proto.ID <= 0) return;
            var ids = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, ownerModGuid, keys[i], out ids[i])) continue;
                DspCore.Diagnostics.Warn(ownerModGuid, "builder.recipe.machine.missing", $"Unknown machine '{keys[i]}' for recipe type '{recipeTypeId}'.", QualifiedKey);
                return;
            }
            DspCore.GameEnums.BindRecipe(recipeTypeId, ownerModGuid, displayName, Proto.ID, ids);
        });
        return this;
    }

    /// <summary>
    /// 将配方绑定到自定义配方类型并指定允许使用的制造机器物品 ID。
    /// Binds this recipe to a custom recipe type and specifies allowed machine item IDs.
    /// </summary>
    public RecipeProtoBuilder RecipeType(string recipeTypeId, string displayName, params int[] assemblerItemIds)
    {
        ProtoBuilderResolutionRuntime.Defer(() =>
        {
            if (Proto.ID > 0)
            {
                DspCore.GameEnums.BindRecipe(recipeTypeId, ownerModGuid, displayName, Proto.ID, assemblerItemIds);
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
        configure?.Invoke(Proto);
        return this;
    }

    /// <summary>
    /// 返回已构建的配方原型。
    /// Returns the built RecipeProto.
    /// </summary>
    public RecipeProto Build()
    {
        return Proto;
    }

    /// <summary>
    /// 隐式转换为底层 RecipeProto。
    /// Implicitly converts to the underlying RecipeProto.
    /// </summary>
    public static implicit operator RecipeProto(RecipeProtoBuilder builder)
    {
        return builder?.Proto!;
    }

    private void AddSymbol(bool input, string key, int count)
    {
        if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, ownerModGuid, key, out var id))
        {
            Insert(input, int.MaxValue, id, count);
            return;
        }
        if (pending.Count == 0) ProtoBuilderResolutionRuntime.Defer(ResolvePending);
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
                DspCore.Logger?.LogWarning($"Recipe {QualifiedKey} could not resolve item '{entry.Key}'.");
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
        if (Proto.ID <= 0 || techId <= 0)
        {
            return;
        }

        var tech = new ProtoAccessView(DspCore.ProtoRegistration, CoreDataPhase.DataFinalFixes).FindTech(techId);
        if (tech == null)
        {
            DspCore.Logger?.LogWarning($"Recipe {QualifiedKey} could not find unlock tech {techId}.");
            return;
        }

        var existing = tech.UnlockRecipes ?? Array.Empty<int>();
        if (Array.IndexOf(existing, Proto.ID) >= 0)
        {
            return;
        }

        var merged = new int[existing.Length + 1];
        Array.Copy(existing, merged, existing.Length);
        merged[existing.Length] = Proto.ID;
        tech.UnlockRecipes = merged;
    }
}
