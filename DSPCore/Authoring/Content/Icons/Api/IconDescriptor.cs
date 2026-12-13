using System;

namespace DSPCore;

/// <summary>
/// 描述一个图标资源。
/// Describes an icon resource.
/// </summary>
/// <param name="Id">图标 ID。Icon id.</param>
/// <param name="OwnerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
/// <param name="AssetPath">资源路径。Asset path.</param>
/// <param name="FallbackIconId">fallback 图标 ID。Fallback icon id.</param>
/// <param name="TargetKind">目标原型类型。Target proto kind.</param>
/// <param name="TargetProtoId">目标原型 ID。Target proto id.</param>
public sealed record IconDescriptor(
    string Id,
    string OwnerModGuid,
    string AssetPath,
    string? FallbackIconId = null,
    ProtoKind TargetKind = ProtoKind.Unknown,
    int TargetProtoId = 0)
{
    /// <summary>
    /// 可选延迟解析的目标原型 ID 获取器，用于支持在分配稳定 ID 前链式绑定图标。
    /// Optional deferred target proto ID resolver so icons can be bound before stable IDs are assigned.
    /// </summary>
    public Func<int>? TargetProtoIdResolver { get; init; }

    internal string? VirtualPath { get; init; }

    internal int ResolveTargetProtoId()
    {
        return TargetProtoId > 0 ? TargetProtoId : (TargetProtoIdResolver?.Invoke() ?? 0);
    }
}
