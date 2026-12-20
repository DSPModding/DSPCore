using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>分配结果，拒绝时附带原因。Assignment result with a reason on rejection.</summary>
public readonly record struct MegaStructureValidationResult(bool Allowed, string? Reason = null);

/// <summary>接收器产品及每件所需能量，动态编号优先。Receiver product and energy per item, with dynamic IDs taking precedence.</summary>
public sealed record MegaStructureReceiverProduct(int ItemId, long ProductHeat, bool AllowAutoPile = false, Func<int>? ResolveItemId = null)
{
    internal int Id => ResolveItemId?.Invoke() ?? ItemId;
}

/// <summary>戴森球编辑器功率详情栏的可选标题覆写；空值保留原版文本。Optional label overrides for the Dyson editor power-desc panel; null preserves vanilla text.</summary>
public readonly record struct MegaStructurePowerLabels(
    string? Label2 = null,
    string? Label3 = null,
    string? Label4 = null,
    string? CircleLabel = null,
    bool? ShowLegend4 = null)
{
    /// <summary>第一行标题，空值保留原文。First row title, or null to retain the original.</summary>
    public string? Label1 { get; init; }
}

/// <summary>功率栏四行数值和供电比例的显示文本，空值保留原版结果。Display text for four power rows and the supply ratio, with null preserving each vanilla value.</summary>
public readonly record struct MegaStructurePowerValues(
    string? Value1 = null,
    string? Value2 = null,
    string? Value3 = null,
    string? Value4 = null,
    string? SupplyRatio = null);

/// <summary>按稳定键声明一种恒星巨构。Declares a stellar structure by stable key.</summary>
public sealed record MegaStructureDescriptor(string Key, string OwnerModGuid, string DisplayNameKey)
{
    /// <summary>用局部键创建由 mod.RegisterMegaStructure 绑定的描述对象。Creates a local descriptor for mod.RegisterMegaStructure to bind.</summary>
    public MegaStructureDescriptor(string key, string displayNameKey) : this(key, string.Empty, displayNameKey) { }

    /// <summary>发射井可装入的有序火箭编号，最多六项。Ordered rocket IDs accepted by an empty silo, up to six.</summary>
    public IReadOnlyList<int> RocketItemIds { get; init; } = Array.Empty<int>();

    /// <summary>弹射器可装入的有序太阳帆编号，最多六项。Ordered sail IDs accepted by an empty ejector, up to six.</summary>
    public IReadOnlyList<int> SailItemIds { get; init; } = Array.Empty<int>();

    /// <summary>旧存档类型号。Legacy type ID.</summary>
    public int? LegacyTypeId { get; init; }

    /// <summary>说明翻译键。Description translation key.</summary>
    public string? DescriptionKey { get; init; }

    /// <summary>图标路径。Icon resource path.</summary>
    public string? IconPath { get; init; }

    /// <summary>物品图标编号。Item icon ID.</summary>
    public int IconId { get; init; }

    /// <summary>选择器顺序。Selector order.</summary>
    public int Order { get; init; }

    /// <summary>允许的恒星类型，空引用表示不限。Allowed star types, null for any.</summary>
    public IReadOnlyList<EStarType>? AllowedStarTypes { get; init; }

    /// <summary>附加分配条件。Additional assignment rule.</summary>
    public Func<StarData, MegaStructureValidationResult>? CanAssign { get; init; }

    /// <summary>每个星系的上限，零表示不限。Galaxy limit, zero for unlimited.</summary>
    public int MaxPerGalaxy { get; init; }

    /// <summary>切换前要求球壳没有节点。Require a sphere without nodes before switching.</summary>
    public bool RequireEmptySphere { get; init; } = true;

    /// <summary>将帆群发电计入总量。Include swarm generation.</summary>
    public bool CountSwarmEnergy { get; init; }

    /// <summary>允许接收器直接发电。Allow direct power generation.</summary>
    public bool AllowPowerMode { get; init; } = true;

    /// <summary>接收器可选产品。Selectable receiver products.</summary>
    public IReadOnlyList<MegaStructureReceiverProduct> ReceiverProducts { get; init; } = Array.Empty<MegaStructureReceiverProduct>();

    /// <summary>解析发射井物品编号。Resolve silo item ID.</summary>
    public Func<int>? ResolveRocketItemId { get; init; }

    /// <summary>解析弹射器物品编号。Resolve ejector item ID.</summary>
    public Func<int>? ResolveSailItemId { get; init; }

    /// <summary>单机或主机在新分配前为无节点球体绘制原版建造计划，抛错拒绝分配。Plans vanilla geometry on an empty sphere before a fresh offline or host assignment, throwing to reject it.</summary>
    public Action<DysonSphere>? BuildPreset { get; init; }

    /// <summary>原版球体模型绘制后提交自定义渲染。Submits custom rendering after the vanilla sphere model draw.</summary>
    public Action<DysonSphere>? OnDraw { get; init; }

    /// <summary>点击可选编辑器入口时打开作者界面。Opens the author's UI when the optional editor entry is clicked.</summary>
    public Action<DysonSphere>? OpenEditor { get; init; }

    /// <summary>分配后调用。Called after assignment.</summary>
    public Action<DysonSphere>? OnAssigned { get; init; }

    /// <summary>移除时调用。Called on removal.</summary>
    public Action<DysonSphere>? OnRemoved { get; init; }

    /// <summary>发电计算前调用。Called before power calculation.</summary>
    public Action<DysonSphere>? OnBeforeGameTick { get; init; }

    /// <summary>戴森球更新后调用。Called after the sphere tick.</summary>
    public Action<DysonSphere, long>? OnGameTick { get; init; }

    /// <summary>每个星系步长调用一次。Called once per galaxy tick.</summary>
    public Action<long>? OnGalaxyTick { get; init; }

    /// <summary>清理指定恒星的状态。Clear state for a star.</summary>
    public Action<int>? OnReset { get; init; }

    /// <summary>编辑器概览。Editor overview.</summary>
    public Func<DysonSphere, string>? FormatOverview { get; init; }

    /// <summary>球体详情。Sphere details.</summary>
    public Func<DysonSphere, string>? FormatSphereInfo { get; init; }

    /// <summary>发电详情。Power details.</summary>
    public Func<DysonSphere, string>? FormatPowerDesc { get; init; }

    /// <summary>在原版刷新功率栏后覆写显示值，不改变发电计算。Overrides displayed values after a vanilla power refresh without changing generation.</summary>
    public Func<DysonSphere, MegaStructurePowerValues?>? FormatPowerValues { get; init; }

    /// <summary>编辑器功率栏标题覆写，返回 null 时恢复原版标题。Optional power panel label overrides; returning null restores vanilla labels.</summary>
    public Func<DysonSphere, MegaStructurePowerLabels?>? FormatPowerLabels { get; init; }

    /// <summary>编辑器目标或面板可见性变化（优先使用全局 MegaStructures.OnEditorStarChanged 以避免按描述符重复接收）。Editor target or panel visibility changed (prefer static MegaStructures.OnEditorStarChanged to receive once).</summary>
    public Action<StarData?, bool>? OnEditorStarChanged { get; init; }
}
