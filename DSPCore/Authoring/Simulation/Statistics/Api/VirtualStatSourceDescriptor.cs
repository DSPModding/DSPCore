using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>声明归属于一颗恒星的虚拟生产或研究来源。Declares a virtual production or research source owned by a star.</summary>
public sealed record VirtualStatSourceDescriptor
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
    public int StarIndex { get; init; }
    /// <summary>来源名称的本地化键。Gets the localization key for the source name.</summary>
    public string DisplayNameKey { get; }

    /// <summary>查询物品库存。Queries stored units by item ID.</summary>
    public Func<int, long>? GetStorageCount { get; init; }
    /// <summary>查询每分钟参考产量。Queries reference production per minute.</summary>
    public Func<int, double>? GetReferenceSpeed { get; init; }
    /// <summary>查询每分钟参考消耗。Queries reference consumption per minute.</summary>
    public Func<int, double>? GetConsumeReferenceSpeed { get; init; }
    /// <summary>额外列出尚未生产但有库存或参考速度的物品。Lists extra items with storage or speed before first production.</summary>
    public IReadOnlyList<int>? ItemIds { get; init; }
    /// <summary>为该来源分配运输统计。Allocates traffic statistics for this source.</summary>
    public bool IncludeTraffic { get; init; }
    /// <summary>参考速度提示中表示生产设施的物品编号，默认使用产品。Facility item for speed tips, defaulting to the product.</summary>
    public int FacilityItemId { get; init; }
}
