namespace DSPCore;

/// <summary>
/// 下拉浮层迁出前保存的 RectTransform 快照。
/// RectTransform snapshot captured before a dropdown is portalled out of its parent.
/// </summary>
internal readonly struct DropdownRectSnapshot
{
    internal DropdownRectSnapshot(
        int siblingIndex,
        float anchorMinX, float anchorMinY,
        float anchorMaxX, float anchorMaxY,
        float pivotX, float pivotY,
        float anchoredX, float anchoredY,
        float sizeX, float sizeY,
        float offsetMinX, float offsetMinY,
        float offsetMaxX, float offsetMaxY,
        float scaleX, float scaleY, float scaleZ)
    {
        SiblingIndex = siblingIndex;
        AnchorMinX = anchorMinX;
        AnchorMinY = anchorMinY;
        AnchorMaxX = anchorMaxX;
        AnchorMaxY = anchorMaxY;
        PivotX = pivotX;
        PivotY = pivotY;
        AnchoredX = anchoredX;
        AnchoredY = anchoredY;
        SizeX = sizeX;
        SizeY = sizeY;
        OffsetMinX = offsetMinX;
        OffsetMinY = offsetMinY;
        OffsetMaxX = offsetMaxX;
        OffsetMaxY = offsetMaxY;
        ScaleX = scaleX;
        ScaleY = scaleY;
        ScaleZ = scaleZ;
    }

    internal int SiblingIndex { get; }

    internal float AnchorMinX { get; }

    internal float AnchorMinY { get; }

    internal float AnchorMaxX { get; }

    internal float AnchorMaxY { get; }

    internal float PivotX { get; }

    internal float PivotY { get; }

    internal float AnchoredX { get; }

    internal float AnchoredY { get; }

    internal float SizeX { get; }

    internal float SizeY { get; }

    internal float OffsetMinX { get; }

    internal float OffsetMinY { get; }

    internal float OffsetMaxX { get; }

    internal float OffsetMaxY { get; }

    internal float ScaleX { get; }

    internal float ScaleY { get; }

    internal float ScaleZ { get; }
}

/// <summary>
/// 浮层层级决策的无引擎依赖规则。
/// Engine-free rules that decide overlay layer placement and restore values.
/// </summary>
internal static class OverlayPortalPlan
{
    internal const string DropdownLayerName = "dspcore-dropdown-layer";

    internal static int ClampSiblingIndex(int savedIndex, int childCount)
    {
        if (savedIndex < 0)
        {
            return 0;
        }

        var last = childCount > 0 ? childCount - 1 : 0;
        return savedIndex > last ? last : savedIndex;
    }

    internal static bool ShouldRaiseTooltip(int siblingIndex, int childCount)
    {
        return childCount > 0 && siblingIndex != childCount - 1;
    }
}
