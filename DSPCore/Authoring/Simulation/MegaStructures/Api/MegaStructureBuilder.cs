using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>以当前模组身份声明巨构和发射物规则。Declares structures and launcher rules for the bound mod.</summary>
public static class MegaStructureExtensions
{
    /// <summary>用本地键和名称翻译键创建巨构声明。Starts a structure declaration with a local key and display name key.</summary>
    public static MegaStructureBuilder CreateMegaStructure(this ModContext mod, string key, string displayNameKey)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return new MegaStructureBuilder(new MegaStructureDescriptor(mod, key, displayNameKey));
    }

    /// <summary>按球体、星球编号和实体编号选择发射井物品，返回零则跳过。Selects silo ammo by sphere, planet ID and entity ID, returning zero to pass.</summary>
    public static void RegisterSiloAmmoOverride(this ModContext mod, string id, Func<DysonSphere, int, int, int> resolve, int priority = 0)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        MegaStructureRuntime.Silos.Register(ModContext.QualifySimulationKey(mod.Guid, id), resolve ?? throw new ArgumentNullException(nameof(resolve)), priority);
    }

    /// <summary>按球体、星球编号和实体编号选择弹射器物品，返回零则跳过。Selects ejector ammo by sphere, planet ID and entity ID, returning zero to pass.</summary>
    public static void RegisterEjectorAmmoOverride(this ModContext mod, string id, Func<DysonSphere, int, int, int> resolve, int priority = 0)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        MegaStructureRuntime.Ejectors.Register(ModContext.QualifySimulationKey(mod.Guid, id), resolve ?? throw new ArgumentNullException(nameof(resolve)), priority);
    }
}

/// <summary>按需配置恒星巨构，调用 Register 后发布只读快照。Configures a stellar structure and publishes a read-only snapshot on Register.</summary>
public sealed class MegaStructureBuilder
{
    private readonly MegaStructureDescriptor draft;
    private readonly List<MegaStructureReceiverProduct> products = new();

    internal MegaStructureBuilder(MegaStructureDescriptor draft) => this.draft = draft;

    // 展示与迁移 / Presentation and migration

    /// <summary>设置说明翻译键。Sets the description translation key.</summary>
    public MegaStructureBuilder Description(string descriptionKey)
    {
        draft.DescriptionKey = descriptionKey ?? throw new ArgumentNullException(nameof(descriptionKey));
        return this;
    }

    /// <summary>设置优先加载的图标路径。Sets the preferred icon resource path.</summary>
    public MegaStructureBuilder Icon(string path)
    {
        draft.IconPath = path ?? throw new ArgumentNullException(nameof(path));
        return this;
    }

    /// <summary>设置备用物品图标。Sets the fallback item icon.</summary>
    public MegaStructureBuilder Icon(int itemId)
    {
        if (itemId is <= 0 or >= 12000) throw new ArgumentOutOfRangeException(nameof(itemId));
        draft.IconId = itemId;
        return this;
    }

    /// <summary>设置选择器显示顺序。Sets the selector display order.</summary>
    public MegaStructureBuilder Order(int order)
    {
        draft.Order = order;
        return this;
    }

    /// <summary>指定旧存档中的唯一类型编号。Specifies the unique type ID used in legacy saves.</summary>
    public MegaStructureBuilder LegacyTypeId(int id)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        draft.LegacyTypeId = id;
        return this;
    }

    // 分配规则 / Assignment rules

    /// <summary>限制可分配的恒星类型，省略时不限。Restricts allowed star types, with no restriction when omitted.</summary>
    public MegaStructureBuilder AllowedStars(params EStarType[] types)
    {
        if (types == null) throw new ArgumentNullException(nameof(types));
        draft.AllowedStarTypes = Array.AsReadOnly((EStarType[])types.Clone());
        return this;
    }

    /// <summary>设置每个星系的上限，零表示不限。Sets the galaxy limit, with zero for unlimited.</summary>
    public MegaStructureBuilder MaxPerGalaxy(int limit)
    {
        if (limit < 0) throw new ArgumentOutOfRangeException(nameof(limit));
        draft.MaxPerGalaxy = limit;
        return this;
    }

    /// <summary>控制切换前是否要求球壳无节点，默认要求。Controls whether switching requires a node-free sphere, enabled by default.</summary>
    public MegaStructureBuilder RequireEmptySphere(bool required = true)
    {
        draft.RequireEmptySphere = required;
        return this;
    }

    /// <summary>附加分配条件。Additional assignment rule.</summary>
    public MegaStructureBuilder CanAssign(Func<StarData, MegaStructureValidationResult> callback)
    {
        draft.CanAssign = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    // 弹药与建造预设 / Ammunition and construction presets

    /// <summary>按优先顺序设置至多六种火箭。Sets up to six rocket IDs in preference order.</summary>
    public MegaStructureBuilder Rockets(params int[] itemIds)
    {
        draft.RocketItemIds = SnapshotAmmo(itemIds);
        return this;
    }

    /// <summary>按优先顺序设置至多六种太阳帆。Sets up to six sail IDs in preference order.</summary>
    public MegaStructureBuilder Sails(params int[] itemIds)
    {
        draft.SailItemIds = SnapshotAmmo(itemIds);
        return this;
    }

    /// <summary>解析发射井物品编号。Resolve silo item ID.</summary>
    public MegaStructureBuilder ResolveRocket(Func<int> callback)
    {
        draft.ResolveRocketItemId = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>解析弹射器物品编号。Resolve ejector item ID.</summary>
    public MegaStructureBuilder ResolveSail(Func<int> callback)
    {
        draft.ResolveSailItemId = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>单机或主机在新分配前为无节点球体绘制原版建造计划，抛错拒绝分配。Plans vanilla geometry on an empty sphere before a fresh offline or host assignment, throwing to reject it.</summary>
    public MegaStructureBuilder BuildPreset(Action<DysonSphere> callback)
    {
        draft.BuildPreset = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    // 接收器与发电 / Receivers and generation

    /// <summary>允许接收器直接发电，默认开启。Allows direct receiver power generation, enabled by default.</summary>
    public MegaStructureBuilder AllowPowerMode(bool allow = true)
    {
        draft.AllowPowerMode = allow;
        return this;
    }

    /// <summary>控制是否计入帆群发电，默认关闭。Controls whether to include swarm energy, disabled by default.</summary>
    public MegaStructureBuilder CountSwarmEnergy(bool count = true)
    {
        draft.CountSwarmEnergy = count;
        return this;
    }

    /// <summary>按固定物品编号追加接收器产品。Adds a receiver product with a fixed item ID.</summary>
    public MegaStructureBuilder AddReceiverProduct(int itemId, long productHeat, bool allowAutoPile = false)
    {
        if (productHeat <= 0) throw new ArgumentOutOfRangeException(nameof(productHeat));
        if (itemId is <= 0 or >= 12000) throw new ArgumentOutOfRangeException(nameof(itemId));
        products.Add(new MegaStructureReceiverProduct(itemId, productHeat, allowAutoPile));
        return this;
    }

    /// <summary>按动态物品编号追加接收器产品。Adds a receiver product with a dynamic item ID.</summary>
    public MegaStructureBuilder AddReceiverProduct(Func<int> resolveItemId, long productHeat, bool allowAutoPile = false)
    {
        if (productHeat <= 0) throw new ArgumentOutOfRangeException(nameof(productHeat));
        products.Add(new MegaStructureReceiverProduct(resolveItemId, productHeat, allowAutoPile));
        return this;
    }

    // 渲染与生命周期 / Rendering and lifecycle

    /// <summary>原版球体模型绘制后提交自定义渲染。Submits custom rendering after the vanilla sphere model draw.</summary>
    public MegaStructureBuilder OnDraw(Action<DysonSphere> callback)
    {
        draft.OnDraw = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>分配后调用。Called after assignment.</summary>
    public MegaStructureBuilder OnAssigned(Action<DysonSphere> callback)
    {
        draft.OnAssigned = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>移除时调用。Called on removal.</summary>
    public MegaStructureBuilder OnRemoved(Action<DysonSphere> callback)
    {
        draft.OnRemoved = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>发电计算前调用。Called before power calculation.</summary>
    public MegaStructureBuilder OnBeforeGameTick(Action<DysonSphere> callback)
    {
        draft.OnBeforeGameTick = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>戴森球更新后调用。Called after the sphere tick.</summary>
    public MegaStructureBuilder OnGameTick(Action<DysonSphere, long> callback)
    {
        draft.OnGameTick = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>每个星系步长调用一次。Called once per galaxy tick.</summary>
    public MegaStructureBuilder OnGalaxyTick(Action<long> callback)
    {
        draft.OnGalaxyTick = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>清理指定恒星的状态。Clear state for a star.</summary>
    public MegaStructureBuilder OnReset(Action<int> callback)
    {
        draft.OnReset = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    // 编辑器与面板 / Editor and panels

    /// <summary>点击可选编辑器入口时打开作者界面。Opens the author's UI when the optional editor entry is clicked.</summary>
    public MegaStructureBuilder OpenEditor(Action<DysonSphere> callback)
    {
        draft.OpenEditor = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>编辑器目标或面板可见性变化（优先使用全局 mod.OnMegaStructureEditorStarChanged 以避免按描述符重复接收）。Editor target or panel visibility changed (prefer mod.OnMegaStructureEditorStarChanged to receive once).</summary>
    public MegaStructureBuilder OnEditorStarChanged(Action<StarData?, bool> callback)
    {
        draft.OnEditorStarChanged = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>编辑器概览。Editor overview.</summary>
    public MegaStructureBuilder FormatOverview(Func<DysonSphere, string> callback)
    {
        draft.FormatOverview = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>球体详情。Sphere details.</summary>
    public MegaStructureBuilder FormatSphereInfo(Func<DysonSphere, string> callback)
    {
        draft.FormatSphereInfo = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>发电详情。Power details.</summary>
    public MegaStructureBuilder FormatPowerDesc(Func<DysonSphere, string> callback)
    {
        draft.FormatPowerDesc = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>在原版刷新功率栏后覆写显示值，不改变发电计算。Overrides displayed values after a vanilla power refresh without changing generation.</summary>
    public MegaStructureBuilder FormatPowerValues(Func<DysonSphere, MegaStructurePowerValues?> callback)
    {
        draft.FormatPowerValues = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>编辑器功率栏标题覆写，返回 null 时恢复原版标题。Returning null restores the vanilla power panel labels.</summary>
    public MegaStructureBuilder FormatPowerLabels(Func<DysonSphere, MegaStructurePowerLabels?> callback)
    {
        draft.FormatPowerLabels = callback ?? throw new ArgumentNullException(nameof(callback));
        return this;
    }

    /// <summary>登记巨构并返回只读快照，稳定键和旧编号必须唯一。Registers a structure and returns its read-only snapshot, requiring a unique key and legacy ID.</summary>
    public MegaStructureDescriptor Register()
    {
        var descriptor = draft with { ReceiverProducts = Array.AsReadOnly(products.ToArray()) };
        MegaStructures.Register(descriptor);
        return descriptor;
    }

    private static IReadOnlyList<int> SnapshotAmmo(int[] itemIds)
    {
        if (itemIds == null) throw new ArgumentNullException(nameof(itemIds));
        if (itemIds.Length > 6) throw new ArgumentException("A launcher accepts at most six ammunition IDs.", nameof(itemIds));
        var snapshot = (int[])itemIds.Clone();
        for (int i = 0; i < snapshot.Length; i++)
        {
            int item = snapshot[i];
            if (item is <= 0 or >= 12000 || Array.IndexOf(snapshot, item, 0, i) >= 0)
                throw new ArgumentException("Ammunition IDs must be distinct and between 1 and 11999.", nameof(itemIds));
        }
        return Array.AsReadOnly(snapshot);
    }
}
