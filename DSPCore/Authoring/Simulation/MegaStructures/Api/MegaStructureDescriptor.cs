using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>分配结果，拒绝时附带原因。Assignment result with a reason on rejection.</summary>
public readonly record struct MegaStructureValidationResult(bool Allowed, string? Reason = null);

/// <summary>接收器产品及每件所需能量，动态编号优先。Receiver product and energy per item, with dynamic IDs taking precedence.</summary>
public sealed record MegaStructureReceiverProduct(int ItemId, long ProductHeat, bool AllowAutoPile = false)
{
    /// <summary>通过动态编号声明接收器产品。Declares a receiver product using a dynamic ID.</summary>
    public MegaStructureReceiverProduct(Func<int> resolveItemId, long productHeat, bool allowAutoPile = false)
        : this(0, productHeat, allowAutoPile) => ResolveItemId = resolveItemId ?? throw new ArgumentNullException(nameof(resolveItemId));

    /// <summary>动态编号解析器优先于固定编号。The dynamic resolver takes precedence over the fixed ID.</summary>
    public Func<int>? ResolveItemId { get; init; }
    internal int Id => ResolveItemId?.Invoke() ?? ItemId;
}

/// <summary>戴森球编辑器功率栏标题可留空以保留原文。Leave power panel labels null to keep the vanilla text.</summary>
public readonly record struct MegaStructurePowerLabels
{
    /// <summary>第一行标题。Label for the first row.</summary>
    public string? Label1 { get; init; }
    /// <summary>第二行标题。Label for the second row.</summary>
    public string? Label2 { get; init; }
    /// <summary>第三行标题。Label for the third row.</summary>
    public string? Label3 { get; init; }
    /// <summary>第四行标题。Label for the fourth row.</summary>
    public string? Label4 { get; init; }
    /// <summary>环形图标题。Label for the circular chart.</summary>
    public string? CircleLabel { get; init; }
    /// <summary>是否显示第四项图例。Controls visibility of the fourth legend entry.</summary>
    public bool? ShowLegend4 { get; init; }
}

/// <summary>功率栏四行数值和供电比例的显示文本，空值保留原版结果。Display text for four power rows and the supply ratio, with null preserving each vanilla value.</summary>
public readonly record struct MegaStructurePowerValues
{
    /// <summary>第一行数值。Value for the first row.</summary>
    public string? Value1 { get; init; }
    /// <summary>第二行数值。Value for the second row.</summary>
    public string? Value2 { get; init; }
    /// <summary>第三行数值。Value for the third row.</summary>
    public string? Value3 { get; init; }
    /// <summary>第四行数值。Value for the fourth row.</summary>
    public string? Value4 { get; init; }
    /// <summary>供电比例文本。Supply ratio text.</summary>
    public string? SupplyRatio { get; init; }
}

/// <summary>以只读快照公开恒星巨构的登记信息。Exposes a read-only snapshot of a registered stellar structure.</summary>
public sealed record MegaStructureDescriptor
{
    internal MegaStructureDescriptor(ModContext mod, string key, string displayNameKey)
    {
        if (string.IsNullOrWhiteSpace(displayNameKey)) throw new ArgumentException("Expected a display name.", nameof(displayNameKey));
        Key = ModContext.QualifySimulationKey(mod.Guid, key);
        OwnerModGuid = mod.Guid;
        DisplayNameKey = displayNameKey.Trim();
    }

    internal MegaStructureDescriptor()
    {
        Key = MegaStructures.VanillaDysonSphereKey;
        OwnerModGuid = "dsp";
        DisplayNameKey = "戴森球";
        LegacyTypeId = 0;
        CountSwarmEnergy = true;
        Order = int.MinValue;
    }

    /// <summary>包含所属模组前缀的稳定键。Stable key qualified by the owning mod.</summary>
    public string Key { get; }

    /// <summary>所属模组 GUID。Owning mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>名称翻译键。Display name translation key.</summary>
    public string DisplayNameKey { get; }

    /// <summary>发射井可装入的有序火箭编号，最多六项。Ordered rocket IDs accepted by an empty silo, up to six.</summary>
    public IReadOnlyList<int> RocketItemIds { get; internal set; } = Array.Empty<int>();

    /// <summary>弹射器可装入的有序太阳帆编号，最多六项。Ordered sail IDs accepted by an empty ejector, up to six.</summary>
    public IReadOnlyList<int> SailItemIds { get; internal set; } = Array.Empty<int>();

    /// <summary>旧存档类型号。Legacy type ID.</summary>
    public int? LegacyTypeId { get; internal set; }

    /// <summary>说明翻译键。Description translation key.</summary>
    public string? DescriptionKey { get; internal set; }

    /// <summary>图标路径。Icon resource path.</summary>
    public string? IconPath { get; internal set; }

    /// <summary>物品图标编号。Item icon ID.</summary>
    public int IconId { get; internal set; }

    /// <summary>选择器顺序。Selector order.</summary>
    public int Order { get; internal set; }

    /// <summary>允许的恒星类型，空引用表示不限。Allowed star types, null for any.</summary>
    public IReadOnlyList<EStarType>? AllowedStarTypes { get; internal set; }

    /// <summary>附加分配条件。Additional assignment rule.</summary>
    public Func<StarData, MegaStructureValidationResult>? CanAssign { get; internal set; }

    /// <summary>每个星系的上限，零表示不限。Galaxy limit, zero for unlimited.</summary>
    public int MaxPerGalaxy { get; internal set; }

    /// <summary>切换前要求球壳没有节点。Require a sphere without nodes before switching.</summary>
    public bool RequireEmptySphere { get; internal set; } = true;

    /// <summary>将帆群发电计入总量。Include swarm generation.</summary>
    public bool CountSwarmEnergy { get; internal set; }

    /// <summary>允许接收器直接发电。Allow direct power generation.</summary>
    public bool AllowPowerMode { get; internal set; } = true;

    /// <summary>接收器可选产品。Selectable receiver products.</summary>
    public IReadOnlyList<MegaStructureReceiverProduct> ReceiverProducts { get; internal set; } = Array.Empty<MegaStructureReceiverProduct>();

    /// <summary>解析发射井物品编号。Resolve silo item ID.</summary>
    public Func<int>? ResolveRocketItemId { get; internal set; }

    /// <summary>解析弹射器物品编号。Resolve ejector item ID.</summary>
    public Func<int>? ResolveSailItemId { get; internal set; }

    /// <summary>单机或主机在新分配前为无节点球体绘制原版建造计划，抛错拒绝分配。Plans vanilla geometry on an empty sphere before a fresh offline or host assignment, throwing to reject it.</summary>
    public Action<DysonSphere>? BuildPreset { get; internal set; }

    /// <summary>原版球体模型绘制后提交自定义渲染。Submits custom rendering after the vanilla sphere model draw.</summary>
    public Action<DysonSphere>? OnDraw { get; internal set; }

    /// <summary>点击可选编辑器入口时打开作者界面。Opens the author's UI when the optional editor entry is clicked.</summary>
    public Action<DysonSphere>? OpenEditor { get; internal set; }

    /// <summary>分配后调用。Called after assignment.</summary>
    public Action<DysonSphere>? OnAssigned { get; internal set; }

    /// <summary>移除时调用。Called on removal.</summary>
    public Action<DysonSphere>? OnRemoved { get; internal set; }

    /// <summary>发电计算前调用。Called before power calculation.</summary>
    public Action<DysonSphere>? OnBeforeGameTick { get; internal set; }

    /// <summary>戴森球更新后调用。Called after the sphere tick.</summary>
    public Action<DysonSphere, long>? OnGameTick { get; internal set; }

    /// <summary>每个星系步长调用一次。Called once per galaxy tick.</summary>
    public Action<long>? OnGalaxyTick { get; internal set; }

    /// <summary>清理指定恒星的状态。Clear state for a star.</summary>
    public Action<int>? OnReset { get; internal set; }

    /// <summary>编辑器概览。Editor overview.</summary>
    public Func<DysonSphere, string>? FormatOverview { get; internal set; }

    /// <summary>球体详情。Sphere details.</summary>
    public Func<DysonSphere, string>? FormatSphereInfo { get; internal set; }

    /// <summary>发电详情。Power details.</summary>
    public Func<DysonSphere, string>? FormatPowerDesc { get; internal set; }

    /// <summary>在原版刷新功率栏后覆写显示值，不改变发电计算。Overrides displayed values after a vanilla power refresh without changing generation.</summary>
    public Func<DysonSphere, MegaStructurePowerValues?>? FormatPowerValues { get; internal set; }

    /// <summary>编辑器功率栏标题覆写，返回 null 时恢复原版标题。Returning null restores the vanilla power panel labels.</summary>
    public Func<DysonSphere, MegaStructurePowerLabels?>? FormatPowerLabels { get; internal set; }

    /// <summary>编辑器目标或面板可见性变化（优先使用全局 mod.OnMegaStructureEditorStarChanged 以避免按描述符重复接收）。Editor target or panel visibility changed (prefer mod.OnMegaStructureEditorStarChanged to receive once).</summary>
    public Action<StarData?, bool>? OnEditorStarChanged { get; internal set; }
}
