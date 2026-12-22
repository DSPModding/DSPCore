namespace DSPCore;

/// <summary>
/// 描述一次建造栏作者默认绑定请求的结构化结果。
/// Describes the structured result of an author build bar default binding request.
/// </summary>
internal sealed record BuildBarBindResult
{
    internal BuildBarBindResult(BuildBarBindStatus status, BuildBarSlot slot, int requestedItemId, int existingItemId, int appliedItemId) =>
        (Status, Slot, RequestedItemId, ExistingItemId, AppliedItemId) = (status, slot, requestedItemId, existingItemId, appliedItemId);

    /// <summary>绑定结果。Binding status.</summary>
    public BuildBarBindStatus Status { get; }
    /// <summary>请求的格子。Requested slot.</summary>
    public BuildBarSlot Slot { get; }
    /// <summary>请求绑定的物品。Requested item.</summary>
    public int RequestedItemId { get; }
    /// <summary>请求前的物品。Previously bound item.</summary>
    public int ExistingItemId { get; }
    /// <summary>请求后的物品。Resulting item.</summary>
    public int AppliedItemId { get; }

    /// <summary>
    /// 本次调用是否把请求的绑定作为当前作者默认绑定保留下来。
    /// Whether this call leaves the requested binding as the current author default binding.
    /// </summary>
    public bool Applied => Status == BuildBarBindStatus.Applied ||
        Status == BuildBarBindStatus.AlreadyBound ||
        Status == BuildBarBindStatus.Replaced;

    /// <summary>
    /// 本次调用是否遇到已有其他作者默认绑定。
    /// Whether this call found another existing author default binding.
    /// </summary>
    public bool HasConflict => Status == BuildBarBindStatus.Occupied ||
        Status == BuildBarBindStatus.Replaced;

    /// <summary>
    /// 创建非法参数结果。
    /// Creates an invalid-argument result.
    /// </summary>
    internal static BuildBarBindResult Invalid(BuildBarSlot slot, int requestedItemId)
    {
        return new BuildBarBindResult(BuildBarBindStatus.Invalid, slot, requestedItemId, 0, 0);
    }
}
