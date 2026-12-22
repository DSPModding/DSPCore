using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>声明归属于一颗恒星的虚拟生产或研究来源。Declares a virtual production or research source owned by a star.</summary>
internal sealed record VirtualStatSourceDescriptor
{
    internal VirtualStatSourceDescriptor(string sourceKey, string ownerModGuid, int starIndex, string displayNameKey)
    {
        SourceKey = sourceKey;
        OwnerModGuid = ownerModGuid;
        StarIndex = starIndex;
        DisplayNameKey = displayNameKey;
    }

    /// <summary>用于跨模组查询的完整来源键。Gets the qualified key for cross-mod queries.</summary>
    public string SourceKey { get; internal init; }
    /// <summary>创建来源的模组标识。Identifies the mod that created the source.</summary>
    public string OwnerModGuid { get; }
    /// <summary>所属恒星从零开始的下标。Gets the zero-based star index.</summary>
    public int StarIndex { get; internal init; }
    /// <summary>来源名称的本地化键。Gets the localization key for the source name.</summary>
    public string DisplayNameKey { get; }

    /// <summary>查询物品库存。Queries stored units by item ID.</summary>
    public Func<int, long>? GetStorageCount { get; internal init; }
    /// <summary>查询每分钟参考产量。Queries reference production per minute.</summary>
    public Func<int, double>? GetReferenceSpeed { get; internal init; }
    /// <summary>查询每分钟参考消耗。Queries reference consumption per minute.</summary>
    public Func<int, double>? GetConsumeReferenceSpeed { get; internal init; }
    /// <summary>额外列出尚未生产但有库存或参考速度的物品。Lists extra items with storage or speed before first production.</summary>
    public IReadOnlyList<int>? ItemIds { get; internal init; }
    /// <summary>为该来源分配运输统计。Allocates traffic statistics for this source.</summary>
    public bool IncludeTraffic { get; internal init; }
    /// <summary>参考速度提示中表示生产设施的物品编号，默认使用产品。Facility item for speed tips, defaulting to the product.</summary>
    public int FacilityItemId { get; internal init; }
}

/// <summary>设置虚拟统计的可选数据来源。Configures optional inputs for virtual statistics.</summary>
public sealed class VirtualStatSourceOptions
{
    internal VirtualStatSourceOptions() { }

    /// <summary>查询物品库存。Queries stored units by item ID.</summary>
    public Func<int, long>? GetStorageCount { get; set; }
    /// <summary>查询每分钟参考产量。Queries reference production per minute.</summary>
    public Func<int, double>? GetReferenceSpeed { get; set; }
    /// <summary>查询每分钟参考消耗。Queries reference consumption per minute.</summary>
    public Func<int, double>? GetConsumeReferenceSpeed { get; set; }
    /// <summary>额外列出尚未生产但有库存或参考速度的物品。Lists extra items with storage or speed before first production.</summary>
    public IReadOnlyList<int>? ItemIds { get; set; }
    /// <summary>为该来源分配运输统计。Allocates traffic statistics for this source.</summary>
    public bool IncludeTraffic { get; set; }
    /// <summary>参考速度提示中表示生产设施的物品编号，默认使用产品。Facility item for speed tips, defaulting to the product.</summary>
    public int FacilityItemId { get; set; }
}
