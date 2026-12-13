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
    private readonly List<(int? FixedId, string? SymbolicKey)> preTechs = new();
    private readonly List<(int? FixedId, string? SymbolicKey, int Points)> matrices = new();
    private readonly List<(int? FixedId, string? SymbolicKey)> unlockRecipes = new();
    private bool hasDeferredSymbols;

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

    /// <summary>
    /// 添加一个前置科技（整数 ID）。
    /// Adds a prerequisite tech by integer ID.
    /// </summary>
    public TechProtoBuilder PreTech(int techId)
    {
        preTechs.Add((techId, null));
        SyncResolvedArrays();
        return this;
    }

    /// <summary>
    /// 添加一个前置科技（稳定键）。
    /// Adds a prerequisite tech by stable key.
    /// </summary>
    public TechProtoBuilder PreTech(string techKeyOrQualifiedKey)
    {
        if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Tech, ownerModGuid, techKeyOrQualifiedKey, out var resolved))
        {
            preTechs.Add((resolved, techKeyOrQualifiedKey));
            SyncResolvedArrays();
        }
        else
        {
            preTechs.Add((null, techKeyOrQualifiedKey));
            ScheduleDeferredSync();
        }

        return this;
    }

    /// <summary>
    /// 添加研究消耗的矩阵/物品及单次点数（整数 ID）。
    /// Adds a research matrix/item requirement by integer ID.
    /// </summary>
    public TechProtoBuilder Matrix(int itemId, int points)
    {
        matrices.Add((itemId, null, points));
        SyncResolvedArrays();
        return this;
    }

    /// <summary>
    /// 添加研究消耗的矩阵/物品及单次点数（稳定键）。
    /// Adds a research matrix/item requirement by stable key.
    /// </summary>
    public TechProtoBuilder Matrix(string itemKeyOrQualifiedKey, int points)
    {
        if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, ownerModGuid, itemKeyOrQualifiedKey, out var resolved))
        {
            matrices.Add((resolved, itemKeyOrQualifiedKey, points));
            SyncResolvedArrays();
        }
        else
        {
            matrices.Add((null, itemKeyOrQualifiedKey, points));
            ScheduleDeferredSync();
        }

        return this;
    }

    /// <summary>
    /// 添加该科技解锁的配方（整数 ID）。
    /// Adds a recipe unlocked by this tech using an integer recipe ID.
    /// </summary>
    public TechProtoBuilder UnlockRecipe(int recipeId)
    {
        unlockRecipes.Add((recipeId, null));
        SyncResolvedArrays();
        return this;
    }

    /// <summary>
    /// 添加该科技解锁的配方（稳定键）。
    /// Adds a recipe unlocked by this tech using a stable key.
    /// </summary>
    public TechProtoBuilder UnlockRecipe(string recipeKeyOrQualifiedKey)
    {
        if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Recipe, ownerModGuid, recipeKeyOrQualifiedKey, out var resolved))
        {
            unlockRecipes.Add((resolved, recipeKeyOrQualifiedKey));
            SyncResolvedArrays();
        }
        else
        {
            unlockRecipes.Add((null, recipeKeyOrQualifiedKey));
            ScheduleDeferredSync();
        }

        return this;
    }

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

    private void ScheduleDeferredSync()
    {
        if (hasDeferredSymbols)
        {
            return;
        }

        hasDeferredSymbols = true;
        ProtoBuilderResolutionRuntime.Defer(SyncResolvedArrays);
    }

    private void SyncResolvedArrays()
    {
        var resolvedPre = new List<int>(preTechs.Count);
        foreach (var entry in preTechs)
        {
            var id = entry.FixedId ?? 0;
            if (id <= 0 && !string.IsNullOrWhiteSpace(entry.SymbolicKey))
            {
                if (!ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Tech, ownerModGuid, entry.SymbolicKey!, out id))
                {
                    DspCore.Logger?.LogWarning($"Tech {QualifiedKey} could not resolve pre-tech '{entry.SymbolicKey}'.");
                    continue;
                }
            }

            if (id > 0)
            {
                resolvedPre.Add(id);
            }
        }

        var resolvedItems = new List<int>(matrices.Count);
        var resolvedPoints = new List<int>(matrices.Count);
        foreach (var entry in matrices)
        {
            var id = entry.FixedId ?? 0;
            if (id <= 0 && !string.IsNullOrWhiteSpace(entry.SymbolicKey))
            {
                if (!ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, ownerModGuid, entry.SymbolicKey!, out id))
                {
                    DspCore.Logger?.LogWarning($"Tech {QualifiedKey} could not resolve matrix item '{entry.SymbolicKey}'.");
                    continue;
                }
            }

            if (id > 0)
            {
                resolvedItems.Add(id);
                resolvedPoints.Add(entry.Points);
            }
        }

        var resolvedRecipes = new List<int>(unlockRecipes.Count);
        foreach (var entry in unlockRecipes)
        {
            var id = entry.FixedId ?? 0;
            if (id <= 0 && !string.IsNullOrWhiteSpace(entry.SymbolicKey))
            {
                if (!ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Recipe, ownerModGuid, entry.SymbolicKey!, out id))
                {
                    DspCore.Logger?.LogWarning($"Tech {QualifiedKey} could not resolve unlock recipe '{entry.SymbolicKey}'.");
                    continue;
                }
            }

            if (id > 0)
            {
                resolvedRecipes.Add(id);
            }
        }

        Proto.PreTechs = resolvedPre.ToArray();
        Proto.Items = resolvedItems.ToArray();
        Proto.ItemPoints = resolvedPoints.ToArray();
        Proto.UnlockRecipes = resolvedRecipes.ToArray();
    }
}
