using UnityEngine;

namespace DSPCore;

/// <summary>
/// 多产物配方在装配器、复制器和配方提示条中的纯布局与取出算法。
/// Pure layout and take-out algorithms for multi-product recipes in the assembler window, replicator window, and recipe entry rows.
/// </summary>
internal static class MultiProductLayout
{
    public const int VanillaResultSlots = 2;
    public const int VanillaRecipeEntryIcons = 7;
    public const float SlotSpacing = 64f;
    public const float SlotHeight = 64f;
    public const float CountTextOffsetX = -24f;
    public const float CountTextOffsetY = -11f;
    public const float SpeedGroupPadding = 16f;
    public const float ServingGroupPadding = 96f;
    public const float RecipeIconSpacing = 40f;
    public const float RecipeArrowOffsetY = -27f;

    public static bool IsMultiProduct(int resultCount)
    {
        return resultCount > VanillaResultSlots;
    }

    public static int ExtraSlotCount(int resultCount)
    {
        return resultCount > VanillaResultSlots ? resultCount - VanillaResultSlots : 0;
    }

    internal enum ReplicatorCountOrigin
    {
        Separate,
        IconClone,
        ButtonClone
    }

    // 模板层级必须用原始模板判断，不能拿克隆出的按钮节点与原数量模板比较。
    internal static ReplicatorCountOrigin ResolveReplicatorCountOrigin(
        Transform countTemplate,
        Transform iconTemplate,
        Transform? buttonTemplate,
        bool hasDistinctButtonClone)
    {
        if (IsDescendantOf(countTemplate, iconTemplate)) return ReplicatorCountOrigin.IconClone;
        if (hasDistinctButtonClone && IsDescendantOf(countTemplate, buttonTemplate)) return ReplicatorCountOrigin.ButtonClone;
        return ReplicatorCountOrigin.Separate;
    }

    private static bool IsDescendantOf(Transform? node, Transform? ancestor)
    {
        if (node == null || ancestor == null) return false;
        for (var current = node; current != null; current = current.parent)
        {
            if (ReferenceEquals(current, ancestor)) return true;
        }
        return false;
    }

    // Replicator tree: products spread around zero at 64 px spacing once results exceed two.
    public static float ReplicatorSlotX(int resultCount, int index)
    {
        return -32f * (resultCount - 1) + SlotSpacing * index;
    }

    public static float ReplicatorCountX(int resultCount, int index)
    {
        return ReplicatorSlotX(resultCount, index) + CountTextOffsetX;
    }

    public static float ReplicatorBoxWidth(int resultCount)
    {
        return SlotSpacing * resultCount;
    }

    public static float VanillaReplicatorBoxWidth(int resultCount)
    {
        return resultCount > 1 ? 114f : SlotHeight;
    }

    public static float VanillaReplicatorMainIconX(int resultCount)
    {
        return resultCount > 1 ? -25f : 0f;
    }

    public static float VanillaReplicatorMainCountX(int resultCount)
    {
        return VanillaReplicatorMainIconX(resultCount) + CountTextOffsetX;
    }

    // Assembler: containers follow the product count; extra slots offset from the second product template.
    public static float AssemblerProductGroupWidth(int resultCount)
    {
        return SlotSpacing * resultCount;
    }

    public static float AssemblerSpeedGroupX(int resultCount)
    {
        return SlotSpacing * resultCount + SpeedGroupPadding;
    }

    public static float AssemblerServingGroupX(int resultCount)
    {
        return SlotSpacing * resultCount + ServingGroupPadding;
    }

    public static float AssemblerSlotOffset(int index)
    {
        return SlotSpacing * (index - 1);
    }

    public static float Progress(int value, int total)
    {
        if (total <= 0)
        {
            return 0f;
        }

        var ratio = (float)((double)value / total);
        if (ratio <= 0f)
        {
            return 0f;
        }

        return ratio >= 1f ? 1f : ratio;
    }

    public static string ProductCountLabel(int produced)
    {
        return produced.ToString();
    }

    public static bool ShowStackLabel(int count)
    {
        return count > 1;
    }

    public static string StackLabel(int count)
    {
        return count > 1 ? "x " + count : string.Empty;
    }

    public static bool CanTakeProduct(int index, int productLength, int producedLength, int producedCount)
    {
        return index >= 0 && index < productLength && index < producedLength && producedCount > 0;
    }

    public static bool CanTakeFromHand(int inhandItemId)
    {
        return inhandItemId <= 0;
    }

    /// <summary>
    /// 计算点击取出后的槽位与提示数量：整叠产物全部离开建筑，返回值只决定背包拾取提示。
    /// Plans the slot and tip counts after a take-out click: the whole stack leaves the building and the package return value only drives the pickup tip.
    /// </summary>
    public static MultiProductTakeOut PlanTakeOut(int produced, int packageAdded)
    {
        return new MultiProductTakeOut(0, packageAdded > 0 ? packageAdded : 0);
    }

    // Recipe entry rows: results come first, then the arrow, then inputs at one extra slot offset.
    public static int RecipeIconCount(int inputCount, int resultCount)
    {
        return (inputCount > 0 ? inputCount : 0) + (resultCount > 0 ? resultCount : 0);
    }

    public static bool NeedsRecipeEntryExtension(int iconCapacity, int requiredIcons)
    {
        return requiredIcons > VanillaRecipeEntryIcons || iconCapacity > VanillaRecipeEntryIcons || requiredIcons > iconCapacity;
    }

    public static float RecipeArrowX(int resultCount)
    {
        return RecipeIconSpacing * resultCount;
    }

    public static float RecipeIconX(int resultCount, int iconIndex)
    {
        return iconIndex < resultCount ? RecipeIconSpacing * iconIndex : RecipeIconSpacing * (iconIndex + 1);
    }

    public static bool TryRecipeEntryCell(int resultCount, int inputCount, int iconIndex, out bool isResult, out int slotIndex)
    {
        if (iconIndex < 0)
        {
            isResult = false;
            slotIndex = -1;
            return false;
        }

        if (iconIndex < resultCount)
        {
            isResult = true;
            slotIndex = iconIndex;
            return true;
        }

        if (iconIndex < resultCount + inputCount)
        {
            isResult = false;
            slotIndex = iconIndex - resultCount;
            return true;
        }

        isResult = false;
        slotIndex = -1;
        return false;
    }
}

/// <summary>
/// 点击取出后的槽位结果。
/// Slot result after a take-out click.
/// </summary>
internal readonly struct MultiProductTakeOut
{
    public MultiProductTakeOut(int remainingProduced, int itemUpCount)
    {
        RemainingProduced = remainingProduced;
        ItemUpCount = itemUpCount;
    }

    public int RemainingProduced { get; }

    public int ItemUpCount { get; }
}
