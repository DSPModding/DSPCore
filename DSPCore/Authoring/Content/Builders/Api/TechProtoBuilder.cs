using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 科技原型的流式构建器，支持跨模组稳定键声明前置科技、矩阵需求与解锁配方。
/// Fluent builder for tech protos supporting cross-mod stable keys for prerequisites, matrix items, and unlocked recipes.
/// </summary>
public sealed class TechProtoBuilder
{
    private readonly string ownerModGuid;
    private readonly string stableKey;
    private readonly References preTechs = new(ProtoKind.Tech, tech => tech.PreTechs, (tech, ids) => tech.PreTechs = ids);
    private readonly References implicitTechs = new(ProtoKind.Tech, tech => tech.PreTechsImplicit, (tech, ids) => tech.PreTechsImplicit = ids);
    private readonly References preItems = new(ProtoKind.Item, tech => tech.PreItem, (tech, ids) => tech.PreItem = ids);
    private readonly References unlockRecipes = new(ProtoKind.Recipe, tech => tech.UnlockRecipes, (tech, ids) => tech.UnlockRecipes = ids);
    private readonly References costs = new(ProtoKind.Item, tech => tech.Items, (tech, ids) => tech.Items = ids, (tech, points) => tech.ItemPoints = points);

    internal TechProtoBuilder(string ownerModGuid, string stableKey, TechProto proto)
    {
        this.ownerModGuid = ownerModGuid;
        this.stableKey = stableKey;
        Proto = proto;
    }

    /// <summary>
    /// 正在构建的科技原型实例。
    /// The underlying tech proto being built.
    /// </summary>
    public TechProto Proto { get; }

    /// <summary>
    /// 跨模组标准稳定标识符（格式：ownerModGuid:stableKey）。
    /// Canonical cross-mod stable identifier (format: ownerModGuid:stableKey).
    /// </summary>
    public string QualifiedKey => ProtoStableId.Qualify(ownerModGuid, stableKey);

    /// <summary>
    /// 科技已分配的运行时整数 ID。
    /// Assigned runtime integer ID of the tech.
    /// </summary>
    public int Id => Proto.ID;

    /// <summary>
    /// 为科技绑定描述与结论文本的本地化键。
    /// Binds localization keys for the tech's description and optional conclusion text.
    /// </summary>
    public TechProtoBuilder Description(string descriptionKey, string? conclusionKey = null)
    {
        Proto.Desc = descriptionKey ?? string.Empty;
        if (conclusionKey != null)
        {
            Proto.Conclusion = conclusionKey;
        }

        return this;
    }

    /// <summary>指定科技树页面。Selects the tech tree page.</summary>
    public TechProtoBuilder Page(TechPage page)
    {
        Proto.SetPage(page);
        return this;
    }

    /// <summary>将节点放在科技页。Places the node on the technology page.</summary>
    public TechProtoBuilder AsTechnology() => Page(TechPage.Technology);

    /// <summary>将节点放在升级页。Places the node on the upgrade page.</summary>
    public TechProtoBuilder AsUpgrade() => Page(TechPage.Upgrade);

    /// <summary>用当前游戏历史决定节点显隐。Controls node visibility using the current game history.</summary>
    public TechProtoBuilder VisibleWhen(Func<GameHistoryData, bool> predicate)
    {
        Proto.VisibleWhen(predicate);
        return this;
    }

    /// <summary>用当前游戏历史替换节点的前置判定。Overrides the node prerequisite check using current game history.</summary>
    public TechProtoBuilder PrerequisiteWhen(Func<GameHistoryData, bool> predicate)
    {
        Proto.PrerequisiteWhen(predicate);
        return this;
    }

    /// <summary>关闭额外判定并保留科技树前置关系。Disables the extra check while preserving prerequisite links.</summary>
    public TechProtoBuilder WithoutPrerequisite()
    {
        Proto.WithoutPrerequisite();
        return this;
    }

    /// <summary>为此科技登记节点刷新回调。Registers a node refresh callback for this technology.</summary>
    public TechProtoBuilder OnNodeRefresh(Action<UITechNode> callback)
    {
        Proto.OnNodeRefresh(callback);
        return this;
    }

    /// <summary>设置科技完成后发放的物品及数量。Sets the item rewards and counts granted on completion.</summary>
    public TechProtoBuilder GrantItems(int[] itemIds, int[] counts)
    {
        Proto.GrantItems(itemIds, counts);
        return this;
    }

    /// <summary>设置科技元数据计算使用的替代物品和数量。Sets the substitute item costs for tech metadata.</summary>
    public TechProtoBuilder PropertyOverrideItems(int[] itemIds, int[] counts)
    {
        Proto.SetPropertyOverrideItems(itemIds, counts);
        return this;
    }

    /// <summary>设置 IsLabTech，启用时可在研究站研究，关闭时用物品解锁。Sets IsLabTech for lab research when enabled or item unlocks when disabled.</summary>
    public TechProtoBuilder LabTech(bool enabled = true)
    {
        Proto.IsLabTech = enabled;
        return this;
    }

    /// <summary>关闭 IsLabTech，改用物品解锁。Sets IsLabTech to false for item unlocks.</summary>
    public TechProtoBuilder ItemUnlock() => LabTech(false);

    /// <summary>要求前置科技达到最高等级。Requires prerequisites to reach maximum level.</summary>
    public TechProtoBuilder RequirePreTechsMax(bool required = true)
    {
        Proto.PreTechsMax = required;
        return this;
    }

    /// <summary>设置原版发布标记，默认已发布。Sets the vanilla publication flag, which defaults to true.</summary>
    public TechProtoBuilder Published(bool published = true)
    {
        Proto.Published = published;
        return this;
    }

    /// <summary>按编号追加有连线的前置科技。Adds a linked prerequisite by ID.</summary>
    public TechProtoBuilder PreTech(int techId) => Add(preTechs, ValidateId(techId, nameof(techId)), null);

    /// <summary>按稳定键追加有连线的前置科技。Adds a linked prerequisite by stable key.</summary>
    public TechProtoBuilder PreTech(string techKeyOrQualifiedKey) => Add(preTechs, 0, ValidateKey(techKeyOrQualifiedKey, nameof(techKeyOrQualifiedKey)));

    /// <summary>按编号追加无连线的隐式前置科技。Adds an implicit prerequisite without a tree connection by ID.</summary>
    public TechProtoBuilder PreTechImplicit(int techId) => Add(implicitTechs, ValidateId(techId, nameof(techId)), null);

    /// <summary>按稳定键追加隐式前置科技。Adds an implicit prerequisite by stable key.</summary>
    public TechProtoBuilder PreTechImplicit(string techKeyOrQualifiedKey) => Add(implicitTechs, 0, ValidateKey(techKeyOrQualifiedKey, nameof(techKeyOrQualifiedKey)));

    /// <summary>按编号追加原版隐藏科技的显示条件物品。Adds an item ID to vanilla hidden-tech visibility requirements.</summary>
    public TechProtoBuilder PreItem(int itemId) => Add(preItems, ValidateId(itemId, nameof(itemId)), null);

    /// <summary>按稳定键追加原版隐藏科技的显示条件物品。Adds a stable item key to vanilla hidden-tech visibility requirements.</summary>
    public TechProtoBuilder PreItem(string itemKeyOrQualifiedKey) => Add(preItems, 0, ValidateKey(itemKeyOrQualifiedKey, nameof(itemKeyOrQualifiedKey)));

    /// <summary>按编号追加消耗，基础数量为 HashNeeded * ItemPoints / 3600。Adds a cost by ID with base quantity HashNeeded * ItemPoints / 3600.</summary>
    public TechProtoBuilder Matrix(int itemId, int points)
    {
        ValidateId(itemId, nameof(itemId));
        ValidatePositive(points, nameof(points));
        return Add(costs, itemId, null, points);
    }

    /// <summary>按稳定键追加消耗，基础数量为 HashNeeded * ItemPoints / 3600。Adds a cost by stable key with base quantity HashNeeded * ItemPoints / 3600.</summary>
    public TechProtoBuilder Matrix(string itemKeyOrQualifiedKey, int points)
    {
        ValidateKey(itemKeyOrQualifiedKey, nameof(itemKeyOrQualifiedKey));
        ValidatePositive(points, nameof(points));
        return Add(costs, 0, itemKeyOrQualifiedKey, points);
    }

    /// <summary>按编号追加解锁配方。Adds an unlocked recipe by ID.</summary>
    public TechProtoBuilder UnlockRecipe(int recipeId) => Add(unlockRecipes, ValidateId(recipeId, nameof(recipeId)), null);

    /// <summary>按稳定键追加解锁配方。Adds an unlocked recipe by stable key.</summary>
    public TechProtoBuilder UnlockRecipe(string recipeKeyOrQualifiedKey) => Add(unlockRecipes, 0, ValidateKey(recipeKeyOrQualifiedKey, nameof(recipeKeyOrQualifiedKey)));

    /// <summary>
    /// 设置科技树面板坐标位置。
    /// Sets the tech's position on the tech tree canvas.
    /// </summary>
    public TechProtoBuilder Position(float x, float y)
    {
        Proto.Position = new Vector2(x, y);
        return this;
    }

    /// <summary>
    /// 设置科技研发所需哈希总量。
    /// Sets total hash needed to research the tech.
    /// </summary>
    public TechProtoBuilder HashNeeded(long hashNeeded)
    {
        Proto.HashNeeded = Math.Max(1L, hashNeeded);
        return this;
    }

    /// <summary>
    /// 设置科技是否为隐藏科技。
    /// Sets whether the tech is hidden.
    /// </summary>
    public TechProtoBuilder Hidden(bool hidden = true)
    {
        Proto.IsHiddenTech = hidden;
        return this;
    }

    /// <summary>
    /// 为科技绑定自定义图标。
    /// Binds a custom icon to the tech.
    /// </summary>
    public TechProtoBuilder Icon(string assetPath, string? fallbackIconId = null)
    {
        return BindIcon(DspCore.Resources.ResolvePath(ownerModGuid, assetPath), fallbackIconId, assetPath);
    }

    /// <summary>将 AB 包中的图标绑定到科技。 Binds an AssetBundle icon to the tech.</summary>
    public TechProtoBuilder IconFromAssetBundle(string bundlePath, string assetName, string? fallbackIconId = null) =>
        BindIcon(IconAssetPaths.AssetBundle(bundlePath, assetName), fallbackIconId);

    /// <summary>从绑定模组的程序集读取嵌入图标。Loads an embedded icon from the bound mod assembly.</summary>
    public TechProtoBuilder IconFromEmbedded(string resourceName) =>
        IconFromEmbedded(DspCore.Diagnostics.GetBoundAssembly(ownerModGuid), resourceName);

    /// <summary>将程序集中的嵌入 PNG 绑定到科技。 Binds an embedded PNG from an assembly to the tech.</summary>
    public TechProtoBuilder IconFromEmbedded(Assembly assembly, string resourceName, string? fallbackIconId = null) =>
        BindIcon(IconAssetPaths.Embedded(assembly, resourceName), fallbackIconId);

    private TechProtoBuilder BindIcon(string path, string? fallbackIconId, string? virtualPath = null)
    {
        VirtualIcons.AssignIconPath(Proto, virtualPath);
        DspCore.Icons.Register(new IconDescriptor(ownerModGuid + ".icon.tech." + stableKey, ownerModGuid, path, fallbackIconId, ProtoKind.Tech, Proto.ID)
        {
            TargetProtoIdResolver = () => Proto.ID,
            VirtualPath = virtualPath
        });
        return this;
    }

    /// <summary>
    /// 对底层 TechProto 执行自定义配置。
    /// Applies custom configuration to the underlying TechProto.
    /// </summary>
    public TechProtoBuilder Configure(Action<TechProto> configure)
    {
        configure?.Invoke(Proto);
        return this;
    }

    /// <summary>
    /// 返回已构建的科技原型。
    /// Returns the built TechProto.
    /// </summary>
    public TechProto Build()
    {
        return Proto;
    }

    /// <summary>
    /// 隐式转换为底层 TechProto。
    /// Implicitly converts to the underlying TechProto.
    /// </summary>
    public static implicit operator TechProto(TechProtoBuilder builder)
    {
        return builder?.Proto!;
    }

    private static int ValidateId(int id, string paramName)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(paramName, "Technologies, items and recipes require a positive ID.");
        return id;
    }

    private static string ValidateKey(string key, string paramName)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A stable key is required.", paramName);
        return key;
    }

    private static void ValidatePositive(int value, string paramName)
    {
        if (value <= 0) throw new ArgumentOutOfRangeException(paramName, "Value must be positive.");
    }

    private TechProtoBuilder Add(References field, int id, string? key, int points = 0)
    {
        if (!string.IsNullOrWhiteSpace(key) && !ProtoBuilderResolutionRuntime.TryResolveSymbolicId(field.Kind, ownerModGuid, key!, out id))
        {
            field.Defer(this, key!, points);
        }
        else if (id > 0) field.Insert(Proto, int.MaxValue, id, points);
        return this;
    }

    private sealed class References(ProtoKind kind, Func<TechProto, int[]?> readIds, Action<TechProto, int[]> writeIds, Action<TechProto, int[]>? writePoints = null)
    {
        internal readonly ProtoKind Kind = kind;
        private readonly List<(int Index, string Key, int Points)> pending = new();

        internal void Defer(TechProtoBuilder builder, string key, int points)
        {
            if (pending.Count == 0) ProtoBuilderResolutionRuntime.Defer(() => Resolve(builder));
            pending.Add((readIds(builder.Proto)?.Length ?? 0, key, points));
        }

        private void Resolve(TechProtoBuilder builder)
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var entry = pending[i];
                if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(Kind, builder.ownerModGuid, entry.Key, out var id))
                    Insert(builder.Proto, entry.Index, id, entry.Points);
                else
                    DspCore.Logger?.LogWarning($"Tech {builder.QualifiedKey} could not resolve {Kind} '{entry.Key}'.");
            }
            pending.Clear();
        }

        internal void Insert(TechProto proto, int index, int id, int points)
        {
            var ids = readIds(proto);
            if (writePoints != null && (ids?.Length ?? 0) != (proto.ItemPoints?.Length ?? 0))
                throw new InvalidOperationException($"Mismatched item points in tech {proto.ID}.");
            writeIds(proto, ProtoBuilderResolutionRuntime.Insert(ids, index, id));
            writePoints?.Invoke(proto, ProtoBuilderResolutionRuntime.Insert(proto.ItemPoints, index, points));
        }
    }
}
