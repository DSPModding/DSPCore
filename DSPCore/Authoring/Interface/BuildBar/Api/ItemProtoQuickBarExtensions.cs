namespace DSPCore;

/// <summary>
/// 提供 ItemProto 的快捷建造栏绑定扩展方法。
/// Provides ItemProto extension methods for quick build bar binding.
/// </summary>
internal static class ItemProtoQuickBarExtensions
{
    /// <summary>
    /// 将已分配编号的物品绑定到固定槽位，返回冲突和覆盖详情。
    /// Binds an item with an assigned ID to a fixed slot and returns conflict and replacement details.
    /// </summary>
    public static BuildBarBindResult BindBuildBar(this ItemProto item, BuildBarSlot slot,
        BuildBarConflictPolicy conflictPolicy = BuildBarConflictPolicy.KeepExisting) =>
        item == null
            ? BuildBarBindResult.Invalid(slot, 0)
            : DspCore.BuildBar.BindQuickBarWithResult(slot, item.ID, conflictPolicy);

    /// <summary>
    /// 在物品取得编号后绑定，返回是否已接受请求，排队不代表最终写入成功。
    /// Binds once the item has an ID and reports acceptance. A queued request can still encounter a conflict.
    /// </summary>
    public static bool BindBuildBarWhenReady(this ItemProto item, BuildBarSlot slot)
    {
        if (item == null) return false;
        return item.ID > 0
            ? item.BindBuildBar(slot).Applied
            : DspCore.BuildBar.BindQuickBarDeferred(slot, () => item.ID);
    }
}
