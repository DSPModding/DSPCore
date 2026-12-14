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
    private readonly References preTechs = new(ProtoKind.Tech, (tech, ids) => tech.PreTechs = ids);
    private readonly References implicitTechs = new(ProtoKind.Tech, (tech, ids) => tech.PreTechsImplicit = ids);
    private readonly References preItems = new(ProtoKind.Item, (tech, ids) => tech.PreItem = ids);
    private readonly References unlockRecipes = new(ProtoKind.Recipe, (tech, ids) => tech.UnlockRecipes = ids);
    private readonly References costs = new(ProtoKind.Item, (tech, ids) => tech.Items = ids, (tech, points) => tech.ItemPoints = points);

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
    /// 设置科技中英文描述与结论文本。
    /// Sets bilingual Chinese/English description and conclusion text for the tech.
    /// </summary>
    public TechProtoBuilder Description(string zhDesc, string enDesc, string? zhConclusion = null, string? enConclusion = null)
    {
        var descKey = ownerModGuid + ".tech." + stableKey + ".desc";
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(descKey, "zhCN", zhDesc, ownerModGuid));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(descKey, "enUS", enDesc, ownerModGuid));
        Proto.Desc = descKey;

        if (zhConclusion != null || enConclusion != null)
        {
            var conclusionKey = ownerModGuid + ".tech." + stableKey + ".conclusion";
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(conclusionKey, "zhCN", zhConclusion ?? zhDesc, ownerModGuid));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(conclusionKey, "enUS", enConclusion ?? enDesc, ownerModGuid));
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
    public TechProtoBuilder PreTech(int techId) => Add(preTechs, techId, null);

    /// <summary>按稳定键追加有连线的前置科技。Adds a linked prerequisite by stable key.</summary>
    public TechProtoBuilder PreTech(string techKeyOrQualifiedKey) => Add(preTechs, 0, techKeyOrQualifiedKey);

    /// <summary>按编号追加无连线的隐式前置科技。Adds an implicit prerequisite without a tree connection by ID.</summary>
    public TechProtoBuilder PreTechImplicit(int techId) => Add(implicitTechs, techId, null);

    /// <summary>按稳定键追加隐式前置科技。Adds an implicit prerequisite by stable key.</summary>
    public TechProtoBuilder PreTechImplicit(string techKeyOrQualifiedKey) => Add(implicitTechs, 0, techKeyOrQualifiedKey);

    /// <summary>按编号追加原版隐藏科技的显示条件物品。Adds an item ID to vanilla hidden-tech visibility requirements.</summary>
    public TechProtoBuilder PreItem(int itemId) => Add(preItems, itemId, null);

    /// <summary>按稳定键追加原版隐藏科技的显示条件物品。Adds a stable item key to vanilla hidden-tech visibility requirements.</summary>
    public TechProtoBuilder PreItem(string itemKeyOrQualifiedKey) => Add(preItems, 0, itemKeyOrQualifiedKey);

    /// <summary>按编号追加消耗，基础数量为 HashNeeded * ItemPoints / 3600。Adds a cost by ID with base quantity HashNeeded * ItemPoints / 3600.</summary>
    public TechProtoBuilder CostItem(int itemId, int itemPoints) => Add(costs, itemId, null, itemPoints);

    /// <summary>按稳定键追加消耗，基础数量为 HashNeeded * ItemPoints / 3600。Adds a cost by stable key with base quantity HashNeeded * ItemPoints / 3600.</summary>
    public TechProtoBuilder CostItem(string itemKeyOrQualifiedKey, int itemPoints) => Add(costs, 0, itemKeyOrQualifiedKey, itemPoints);

    /// <summary>按编号追加矩阵消耗。Adds a matrix cost by ID.</summary>
    public TechProtoBuilder Matrix(int itemId, int points) => CostItem(itemId, points);

    /// <summary>按稳定键追加矩阵消耗。Adds a matrix cost by stable key.</summary>
    public TechProtoBuilder Matrix(string itemKeyOrQualifiedKey, int points) => CostItem(itemKeyOrQualifiedKey, points);

    /// <summary>按编号追加解锁配方。Adds an unlocked recipe by ID.</summary>
    public TechProtoBuilder UnlockRecipe(int recipeId) => Add(unlockRecipes, recipeId, null);

    /// <summary>按稳定键追加解锁配方。Adds an unlocked recipe by stable key.</summary>
    public TechProtoBuilder UnlockRecipe(string recipeKeyOrQualifiedKey) => Add(unlockRecipes, 0, recipeKeyOrQualifiedKey);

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

    /// <summary>将程序集中的嵌入 PNG 绑定到科技。 Binds an embedded PNG from an assembly to the tech.</summary>
    public TechProtoBuilder IconFromEmbedded(Assembly assembly, string resourceName, string? fallbackIconId = null) =>
        BindIcon(IconAssetPaths.Embedded(assembly, resourceName), fallbackIconId);

    private TechProtoBuilder BindIcon(string path, string? fallbackIconId, string? virtualPath = null)
    {
        if (virtualPath != null && VirtualIcons.TryGet(virtualPath, out _)) Proto.IconPath = virtualPath;
        Icons.Register(new IconDescriptor(ownerModGuid + ".icon.tech." + stableKey, ownerModGuid, path, fallbackIconId, ProtoKind.Tech, Proto.ID)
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
        return builder.Proto;
    }

    private TechProtoBuilder Add(References field, int id, string? key, int points = 0)
    {
        if (!string.IsNullOrWhiteSpace(key))
        {
            if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(field.Kind, ownerModGuid, key!, out id)) key = null;
            else if (!field.Pending)
            {
                // 只重算含前向引用的字段，保留后续数据阶段对其他数组的修改。
                field.Pending = true;
                ProtoBuilderResolutionRuntime.Defer(() => field.Resolve(this));
            }
        }
        field.Entries.Add((id, key, points));
        if (id > 0) field.Apply(Proto);
        return this;
    }

    private sealed class References(ProtoKind kind, Action<TechProto, int[]> writeIds, Action<TechProto, int[]>? writePoints = null)
    {
        internal readonly ProtoKind Kind = kind;
        internal readonly List<(int Id, string? Key, int Points)> Entries = new();
        internal bool Pending;

        internal void Resolve(TechProtoBuilder builder)
        {
            Pending = false;
            for (int i = 0; i < Entries.Count; i++)
            {
                var entry = Entries[i];
                if (string.IsNullOrWhiteSpace(entry.Key)) continue;
                if (!ProtoBuilderResolutionRuntime.TryResolveSymbolicId(Kind, builder.ownerModGuid, entry.Key!, out var id))
                    DspCore.Logger?.LogWarning($"Tech {builder.QualifiedKey} could not resolve {Kind} '{entry.Key}'.");
                Entries[i] = (id, null, entry.Points);
            }
            Apply(builder.Proto);
        }

        internal void Apply(TechProto proto)
        {
            var ids = new List<int>(Entries.Count);
            var points = writePoints == null ? null : new List<int>(Entries.Count);
            foreach (var entry in Entries)
            {
                if (entry.Id <= 0) continue;
                ids.Add(entry.Id);
                points?.Add(entry.Points);
            }
            writeIds(proto, ids.ToArray());
            writePoints?.Invoke(proto, points!.ToArray());
        }
    }
}
