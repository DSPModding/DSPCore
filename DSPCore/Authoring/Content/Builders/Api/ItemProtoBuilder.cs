using System;
using System.Reflection;

namespace DSPCore;

/// <summary>
/// 物品与建筑原型的流式构建器，减少手填底层字段与模板参数。
/// Fluent builder for item and building protos that minimizes boilerplate and low-level field setup.
/// </summary>
public sealed class ItemProtoBuilder
{
    private readonly string ownerModGuid;
    private readonly string stableKey;
    private readonly ModelProto[] models;

    internal ItemProtoBuilder(
        string ownerModGuid,
        string stableKey,
        ItemProto proto,
        params ModelProto[] models)
    {
        this.ownerModGuid = ownerModGuid;
        this.stableKey = stableKey;
        Proto = proto;
        this.models = models;
    }

    /// <summary>
    /// 正在构建的物品原型实例。
    /// The underlying item proto being built.
    /// </summary>
    public ItemProto Proto { get; }

    /// <summary>
    /// 跨模组标准稳定标识符（格式：ownerModGuid:stableKey）。
    /// Canonical cross-mod stable identifier (format: ownerModGuid:stableKey).
    /// </summary>
    public string QualifiedKey => ProtoStableId.Qualify(ownerModGuid, stableKey);

    /// <summary>
    /// 物品已分配的运行时整数 ID。
    /// Assigned runtime integer ID of the item.
    /// </summary>
    public int Id => Proto.ID;

    /// <summary>设置该物品建成的研究站的科研速度倍率，保留矩阵生产速度。Sets research speed for labs built from this item while preserving matrix production speed.</summary>
    public ItemProtoBuilder ResearchSpeedMultiplier(float multiplier)
    {
        MatrixRuntime.DeclareResearchSpeed(Proto, multiplier);
        return this;
    }

    /// <summary>设置传送带货物正面和侧面颜色。Sets the cargo face and side colors.</summary>
    public ItemProtoBuilder CargoColors(UnityEngine.Color face, UnityEngine.Color side)
    {
        Proto.SetCargoColors(face, side);
        return this;
    }

    /// <summary>设置传送带货物的完整材质参数。Sets the full cargo material parameters.</summary>
    public ItemProtoBuilder CargoIconDesc(IconToolNew.IconDesc desc)
    {
        Proto.SetCargoIconDesc(desc);
        return this;
    }

    /// <summary>
    /// 设置物品堆叠上限。
    /// Sets the item's stack size.
    /// </summary>
    public ItemProtoBuilder StackSize(int stackSize)
    {
        if (stackSize <= 0) throw new ArgumentOutOfRangeException(nameof(stackSize), "Stack size must be positive.");
        Proto.StackSize = stackSize;
        return this;
    }

    /// <summary>
    /// 设置物品原生分类类型。
    /// Sets the item's vanilla EItemType.
    /// </summary>
    public ItemProtoBuilder Type(EItemType type)
    {
        Proto.Type = type;
        return this;
    }

    /// <summary>
    /// 将物品标记为 DSPCore 预留自定义物品类型。
    /// Marks the item with DSPCore's reserved custom item type.
    /// </summary>
    public ItemProtoBuilder CustomItemType()
    {
        Proto.SetCustomItemType();
        return this;
    }

    /// <summary>
    /// 设置物品在自定义分页或原版分类中的 GridIndex。
    /// Sets the item's GridIndex on a custom tab or vanilla category.
    /// </summary>
    public ItemProtoBuilder Grid(TabSlot tab, int row, int index)
    {
        Proto.GridIndex = GridIndexes.From(tab, row, index);
        return this;
    }

    /// <summary>
    /// 设置物品在原版分类编号中的 GridIndex。
    /// Sets the item's GridIndex using a vanilla category number.
    /// </summary>
    public ItemProtoBuilder Grid(int tab, int row, int index)
    {
        Proto.GridIndex = GridIndexes.From(tab, row, index);
        return this;
    }

    private void ReportBuildBarFailure(BuildBarBindResult result)
    {
        DspCore.Diagnostics.Warn(ownerModGuid, "builder.buildbar.failed",
            $"Build bar {result.Slot.Category}/{result.Slot.Row}/{result.Slot.Index}: {result.Status} " +
            $"(requested {result.RequestedItemId}, existing {result.ExistingItemId}).", QualifiedKey);
    }

    /// <summary>按模组分组，将物品自动排入指定建造栏分类。Queues the item for grouped placement in the specified build bar category.</summary>
    public ItemProtoBuilder BuildBar(int category)
    {
        DspCore.BuildBar.DeclareItem(ownerModGuid, category, Proto);
        return this;
    }

    /// <summary>
    /// 将物品绑定到建造栏快捷槽位。
    /// Binds the item to a quick build bar slot.
    /// </summary>
    public ItemProtoBuilder BuildBar(int category, int row, int index, BuildBarConflictPolicy conflictPolicy = BuildBarConflictPolicy.KeepExisting)
    {
        var slot = new BuildBarSlot(category, row, index);
        if (Proto.ID > 0)
        {
            var result = DspCore.BuildBar.BindQuickBarWithResult(slot, Proto.ID, conflictPolicy);
            if (!result.Applied) ReportBuildBarFailure(result);
        }
        else
        {
            DspCore.BuildBar.BindQuickBarDeferred(slot, () => Proto.ID, conflictPolicy, ReportBuildBarFailure);
        }

        return this;
    }

    /// <summary>
    /// 为物品绑定说明文本的本地化键。
    /// Binds a localization key for the item's description text.
    /// </summary>
    public ItemProtoBuilder Description(string descriptionKey)
    {
        Proto.Description = descriptionKey ?? string.Empty;
        return this;
    }

    /// <summary>
    /// 通过模组资源根或资源路径为物品绑定图标。
    /// Binds an icon to the item using the mod's resource root or asset path.
    /// </summary>
    public ItemProtoBuilder Icon(string assetPath, string? fallbackIconId = null)
    {
        return BindIcon(ownerModGuid, DspCore.Resources.ResolvePath(ownerModGuid, assetPath), fallbackIconId, assetPath);
    }

    /// <summary>
    /// 通过资源包为物品绑定图标。
    /// Binds an icon to the item through a ModResourcePack.
    /// </summary>
    public ItemProtoBuilder Icon(ModResourcePack pack, string assetPath, string? fallbackIconId = null)
    {
        if (pack == null)
        {
            throw new ArgumentNullException(nameof(pack));
        }

        return BindIcon(pack.OwnerModGuid, pack.ResolvePath(assetPath), fallbackIconId, assetPath);
    }

    /// <summary>将 AB 包中的图标绑定到物品。 Binds an AssetBundle icon to the item.</summary>
    public ItemProtoBuilder IconFromAssetBundle(string bundlePath, string assetName, string? fallbackIconId = null) =>
        BindIcon(ownerModGuid, IconAssetPaths.AssetBundle(bundlePath, assetName), fallbackIconId);

    /// <summary>从绑定模组的程序集读取嵌入图标。Loads an embedded icon from the bound mod assembly.</summary>
    public ItemProtoBuilder IconFromEmbedded(string resourceName) =>
        IconFromEmbedded(DspCore.Diagnostics.GetBoundAssembly(ownerModGuid), resourceName);

    /// <summary>将程序集中的嵌入 PNG 绑定到物品。 Binds an embedded PNG from an assembly to the item.</summary>
    public ItemProtoBuilder IconFromEmbedded(Assembly assembly, string resourceName, string? fallbackIconId = null) =>
        BindIcon(ownerModGuid, IconAssetPaths.Embedded(assembly, resourceName), fallbackIconId);

    private ItemProtoBuilder BindIcon(string owner, string path, string? fallbackIconId, string? virtualPath = null)
    {
        VirtualIcons.AssignIconPath(Proto, virtualPath);
        DspCore.Icons.Register(new IconDescriptor(ownerModGuid + ".icon.item." + stableKey, owner, path, fallbackIconId, ProtoKind.Item, Proto.ID)
        {
            TargetProtoIdResolver = () => Proto.ID,
            VirtualPath = virtualPath
        });
        return this;
    }

    /// <summary>允许战斗机仓位接收该物品。Allows fighter storage slots to accept this item.</summary>
    public ItemProtoBuilder AsStorageFighter()
    {
        Proto.AsStorageFighter();
        return this;
    }

    /// <summary>设置物品通过黑雾掉落解锁。Unlocks the item through enemy drops.</summary>
    public ItemProtoBuilder UnlockByEnemyDrop()
    {
        Proto.UnlockByEnemyDrop();
        return this;
    }

    /// <summary>直接设置原版解锁键。Sets the vanilla unlock key directly.</summary>
    public ItemProtoBuilder UnlockKey(int unlockKey)
    {
        Proto.SetUnlockKey(unlockKey);
        return this;
    }

    /// <summary>指定前置科技编号，传入零清除覆盖。Overrides the prerequisite tech ID or clears the override with zero.</summary>
    public ItemProtoBuilder PreTechOverride(int techId)
    {
        Proto.SetPreTechOverride(techId);
        return this;
    }

    /// <summary>设置物品图标标签。Sets the item's icon tag.</summary>
    public ItemProtoBuilder IconTag(string iconTag)
    {
        Proto.SetIconTag(iconTag);
        return this;
    }

    /// <summary>为物品已有的自定义属性键登记显示名称和值。Registers a label and value for an existing custom item description field.</summary>
    public ItemProtoBuilder PropertyDisplay(int descField, Func<string> name, Func<string> value)
    {
        ContentPresentationRuntime.RegisterItemProperty(Proto, descField, ownerModGuid, name, value);
        return this;
    }

    /// <summary>
    /// 设置物品始终解锁（UnlockKey = -1）。
    /// Makes the item always unlocked (UnlockKey = -1).
    /// </summary>
    public ItemProtoBuilder UnlockAlways()
    {
        Proto.UnlockKey = -1;
        return this;
    }

    /// <summary>
    /// 设置物品跟随另一个物品的解锁状态。
    /// Makes the item follow another item's unlock state.
    /// </summary>
    public ItemProtoBuilder UnlockLike(int sourceItemId)
    {
        Proto.UnlockLike(sourceItemId);
        return this;
    }

    /// <summary>
    /// 设置物品通过配方解锁（UnlockKey = 0）。
    /// Sets the item to unlock through recipes (UnlockKey = 0).
    /// </summary>
    public ItemProtoBuilder UnlockByRecipe()
    {
        Proto.UnlockKey = 0;
        return this;
    }

    /// <summary>
    /// 设置物品是否允许增产。
    /// Sets whether the item supports productivity.
    /// </summary>
    public ItemProtoBuilder Productive(bool productive = true)
    {
        Proto.Productive = productive;
        return this;
    }

    /// <summary>
    /// 对底层 ItemProto 执行自定义配置。
    /// Applies custom configuration to the underlying ItemProto.
    /// </summary>
    public ItemProtoBuilder Configure(Action<ItemProto> configure)
    {
        configure?.Invoke(Proto);
        return this;
    }

    /// <summary>
    /// 为新建或克隆的 ModelProto 追加自定义配置。
    /// Appends custom configuration to each new or cloned ModelProto.
    /// </summary>
    public ItemProtoBuilder ConfigureModel(Action<ModelProto> configure)
    {
        if (configure == null)
        {
            return this;
        }

        if (models.Length == 0) throw new InvalidOperationException("Create or clone a building before configuring its model.");
        foreach (var model in models)
        {
            int id = model.ID;
            try
            {
                configure(model);
                if (model.ID != id) throw new InvalidOperationException($"Cannot change assigned model ID {id}.");
            }
            finally { model.ID = id; }
        }
        return this;
    }

    /// <summary>
    /// 为新建或克隆的 PrefabDesc 追加自定义配置。
    /// Appends custom configuration to each new or cloned PrefabDesc.
    /// </summary>
    public ItemProtoBuilder ConfigurePrefab(Action<PrefabDesc> configure)
    {
        if (configure == null)
        {
            return this;
        }

        if (models.Length == 0) throw new InvalidOperationException("Create or clone a building before configuring its prefab.");
        foreach (var model in models) ModelRuntime.OnPrefab(model, configure);
        return this;
    }

    /// <summary>
    /// 返回已构建的物品原型。
    /// Returns the built ItemProto.
    /// </summary>
    public ItemProto Build()
    {
        return Proto;
    }

    /// <summary>
    /// 隐式转换为底层 ItemProto。
    /// Implicitly converts to the underlying ItemProto.
    /// </summary>
    public static implicit operator ItemProto(ItemProtoBuilder builder)
    {
        return builder?.Proto!;
    }

    internal static ItemProto CloneItemFields(ItemProto source)
    {
        var clone = new ItemProto();
        foreach (var field in typeof(ItemProto).GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            if (IsDerivedItemRuntimeField(field.Name))
            {
                continue;
            }

            var value = field.GetValue(source);
            if (value is Array array)
            {
                value = array.Clone();
            }

            field.SetValue(clone, value);
        }

        clone.Type = source.Type;
        return clone;
    }

    private static bool IsDerivedItemRuntimeField(string fieldName)
    {
        return fieldName is "recipes" or "makes" or "handcrafts" or "rawMats" or "handcraft" or "maincraft" or "preTech" or "prefabDesc";
    }
}
