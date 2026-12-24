using System;

namespace DSPCore;

/// <summary>
/// 描述一个图标资源。
/// Describes an icon resource.
/// </summary>
internal sealed record IconDescriptor
{
    internal IconDescriptor(
        string Id,
        string OwnerModGuid,
        string AssetPath,
        string? FallbackIconId = null,
        ProtoKind TargetKind = ProtoKind.Unknown,
        int TargetProtoId = 0)
    {
        this.Id = Id;
        this.OwnerModGuid = OwnerModGuid;
        this.AssetPath = AssetPath;
        this.FallbackIconId = FallbackIconId;
        this.TargetKind = TargetKind;
        this.TargetProtoId = TargetProtoId;
    }

    /// <summary>
    /// 图标稳定 ID。
    /// Stable icon id.
    /// </summary>
    public string Id { get; init; }

    /// <summary>
    /// 声明方模组 GUID。
    /// Declaring mod GUID.
    /// </summary>
    public string OwnerModGuid { get; internal init; }

    /// <summary>
    /// 资源路径或内部资源约定路径。
    /// Resource path or internal resource convention path.
    /// </summary>
    public string AssetPath { get; init; }

    /// <summary>
    /// 可选 fallback 图标 ID。
    /// Optional fallback icon id.
    /// </summary>
    public string? FallbackIconId { get; init; }

    /// <summary>
    /// 可选目标原型类型。
    /// Optional target proto kind.
    /// </summary>
    public ProtoKind TargetKind { get; init; }

    /// <summary>
    /// 可选目标原型 ID。
    /// Optional target proto id.
    /// </summary>
    public int TargetProtoId { get; init; }

    /// <summary>
    /// 可选延迟解析的目标原型 ID 获取器，用于支持在分配稳定 ID 前链式绑定图标。
    /// Optional deferred target proto ID resolver so icons can be bound before stable IDs are assigned.
    /// </summary>
    public Func<int>? TargetProtoIdResolver { get; init; }

    internal string? VirtualPath { get; init; }

    internal IconDescriptor? Fallback { get; init; }

    internal int ResolveTargetProtoId()
    {
        return TargetProtoIdResolver?.Invoke() ?? TargetProtoId;
    }
}
