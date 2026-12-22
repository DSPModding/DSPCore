using System;
using UnityEngine;

namespace DSPCore;

/// <summary>指定矿脉在星球和恒星详情中的分区。Selects the vein section in planet and star details.</summary>
public enum VeinCategory
{
    /// <summary>列在原版普通矿之后。Lists the vein after vanilla normal veins.</summary>
    Normal = 1,

    /// <summary>列在原版珍奇矿之后。Lists the vein after vanilla rare veins.</summary>
    Rare = 2
}

/// <summary>
/// 描述一个自定义矿脉原型的注册信息、着色与沙盒显示设置。
/// Describes registration metadata, coloring, and sandbox visibility for a custom vein proto.
/// </summary>
internal sealed class VeinDescriptor
{
    internal VeinDescriptor(ModContext mod, string key, string nameKey, int miningItemId, VeinCategory category, Color32 color)
    {
        if (mod.Guid.IndexOf(':') >= 0) throw new ArgumentException("A vein owner cannot contain a colon.", nameof(mod));
        if (string.IsNullOrWhiteSpace(key) || key.IndexOf(':') >= 0) throw new ArgumentException("Expected a local vein key.", nameof(key));
        if (string.IsNullOrWhiteSpace(nameKey)) throw new ArgumentException("Expected a vein name.", nameof(nameKey));
        if (miningItemId is <= 0 or >= 12000) throw new ArgumentOutOfRangeException(nameof(miningItemId));
        if (category is not (VeinCategory.Normal or VeinCategory.Rare)) throw new ArgumentOutOfRangeException(nameof(category));
        Id = key.Trim();
        OwnerModGuid = mod.Guid;
        Name = nameKey.Trim();
        MiningItemId = miningItemId;
        Category = category;
        Color = color;
    }

    internal VeinDescriptor Snapshot() => (VeinDescriptor)MemberwiseClone();

    /// <summary>矿脉稳定键。Stable vein key.</summary>
    public string Id { get; }

    /// <summary>所属模组 GUID。Owning mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>矿脉名称或本地化键。Vein name or localization key.</summary>
    public string Name { get; internal set; }

    /// <summary>矿脉说明或本地化键。Vein description or localization key.</summary>
    public string Description { get; internal set; } = string.Empty;

    /// <summary>产出物品 ID。Item ID yielded when mining this vein.</summary>
    public int MiningItemId { get; }

    /// <summary>星球和恒星详情中的矿脉分类，不影响主题分布。Vein category in planet and star details, independent of theme distribution.</summary>
    public VeinCategory Category { get; }

    /// <summary>图标路径（支持 DSPCore 虚拟图标路径）。Icon path (supports DSPCore virtual icon paths).</summary>
    public string IconPath { get; internal set; } = string.Empty;

    /// <summary>图标标签。Icon tag.</summary>
    public string IconTag { get; internal set; } = string.Empty;

    /// <summary>单次开采耗时（Tick，默认 60）。Mining duration in ticks (default 60).</summary>
    public int MiningTime { get; internal set; } = 60;

    /// <summary>开采特效编号（默认 1）。Mining visual effect ID (default 1).</summary>
    public int MiningEffect { get; internal set; } = 1;

    /// <summary>矿脉模型索引（默认 1）。Vein rock model index (default 1).</summary>
    public int ModelIndex { get; internal set; } = 1;

    /// <summary>矿脉模型变体数量（默认 1）。Number of vein rock model variants (default 1).</summary>
    public int ModelCount { get; internal set; } = 1;

    /// <summary>开采音效编号（默认 122）。Mining audio ID (default 122).</summary>
    public int MiningAudio { get; internal set; } = 122;

    /// <summary>矿脉判定半径（默认 1）。Vein circle radius (default 1).</summary>
    public float CircleRadius { get; internal set; } = 1f;

    /// <summary>矿机底座模型索引（默认 58）。Miner base model index (default 58).</summary>
    public int MinerBaseModelIndex { get; internal set; } = 58;

    /// <summary>矿机采集圈模型索引（默认 59）。Miner circle model index (default 59).</summary>
    public int MinerCircleModelIndex { get; internal set; } = 59;

    /// <summary>矿脉与大型采矿机着色（按矿脉编号读取色表与 _VeinColorTex）。Vein and Advanced Mining Machine tint color.</summary>
    public Color32 Color { get; }

    /// <summary>是否自动加入沙盒工具矿脉笔刷空位（默认 true）。Whether to add this vein to open sandbox menu slots (default true).</summary>
    public bool ShowInSandbox { get; internal set; } = true;

    /// <summary>可选后置回调，用于在生成 VeinProto 后做细粒度调整。Optional callback invoked after creating the VeinProto for custom tweaks.</summary>
    internal Action<VeinProto>? Configure { get; set; }
}
