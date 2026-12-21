using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MultiProductTests()
    {
        False(MultiProductLayout.IsMultiProduct(0), "empty recipe is not multi-product");
        False(MultiProductLayout.IsMultiProduct(2), "two results stay on the vanilla path");
        True(MultiProductLayout.IsMultiProduct(3), "three results are multi-product");
        Equal(0, MultiProductLayout.ExtraSlotCount(2), "vanilla two-slot recipe needs no extra slots");
        Equal(1, MultiProductLayout.ExtraSlotCount(3), "three results add one slot");
        Equal(4, MultiProductLayout.ExtraSlotCount(6), "six results add four slots");

        // 3 results: centered replicator tree at 64 px spacing.
        Equal(-64f, MultiProductLayout.ReplicatorSlotX(3, 0), "replicator first slot x for three results");
        Equal(0f, MultiProductLayout.ReplicatorSlotX(3, 1), "replicator second slot x for three results");
        Equal(64f, MultiProductLayout.ReplicatorSlotX(3, 2), "replicator third slot x for three results");
        Equal(-88f, MultiProductLayout.ReplicatorCountX(3, 0), "replicator count x follows icon slot");
        Equal(40f, MultiProductLayout.ReplicatorCountX(3, 2), "replicator last count x for three results");
        Equal(192f, MultiProductLayout.ReplicatorBoxWidth(3), "replicator box width covers three results");
        Equal(384f, MultiProductLayout.ReplicatorBoxWidth(6), "replicator box width covers six results");

        // Vanilla replicator restore values for one or two results.
        Equal(64f, MultiProductLayout.VanillaReplicatorBoxWidth(0), "cleared replicator restores single-slot box");
        Equal(64f, MultiProductLayout.VanillaReplicatorBoxWidth(1), "single result keeps vanilla box width");
        Equal(114f, MultiProductLayout.VanillaReplicatorBoxWidth(2), "two results keep vanilla box width");
        Equal(0f, MultiProductLayout.VanillaReplicatorMainIconX(1), "single result centers icon at zero");
        Equal(-25f, MultiProductLayout.VanillaReplicatorMainIconX(2), "two results shift icon left");
        Equal(-24f, MultiProductLayout.VanillaReplicatorMainCountX(1), "single result count text position");
        Equal(-49f, MultiProductLayout.VanillaReplicatorMainCountX(2), "two results count text position");

        // Assembler container layout matches vanilla for one and two results and grows for six inputs and three outputs.
        Equal(64f, MultiProductLayout.AssemblerProductGroupWidth(1), "one product group width matches vanilla");
        Equal(80f, MultiProductLayout.AssemblerSpeedGroupX(1), "one product speed group x matches vanilla");
        Equal(160f, MultiProductLayout.AssemblerServingGroupX(1), "one product serving group x matches vanilla");
        Equal(128f, MultiProductLayout.AssemblerProductGroupWidth(2), "two product group width matches vanilla");
        Equal(144f, MultiProductLayout.AssemblerSpeedGroupX(2), "two product speed group x matches vanilla");
        Equal(224f, MultiProductLayout.AssemblerServingGroupX(2), "two product serving group x matches vanilla");
        Equal(192f, MultiProductLayout.AssemblerProductGroupWidth(3), "three product group width");
        Equal(208f, MultiProductLayout.AssemblerSpeedGroupX(3), "three product speed group x");
        Equal(288f, MultiProductLayout.AssemblerServingGroupX(3), "three product serving group x");
        Equal(0f, MultiProductLayout.AssemblerSlotOffset(1), "slot 1 sits on the template position");
        Equal(64f, MultiProductLayout.AssemblerSlotOffset(2), "first extra slot shifts one cell right");
        Equal(256f, MultiProductLayout.AssemblerSlotOffset(5), "fifth product slot shifts four cells right");

        // Progress fill matches vanilla clamping.
        Equal(0f, MultiProductLayout.Progress(0, 60), "zero elapsed progress");
        Equal(0.5f, MultiProductLayout.Progress(30, 60), "half elapsed progress");
        Equal(1f, MultiProductLayout.Progress(60, 60), "completed progress");
        Equal(1f, MultiProductLayout.Progress(90, 60), "overflow progress clamps to one");
        Equal(0f, MultiProductLayout.Progress(10, 0), "missing time spend reports zero progress");
        Equal(0f, MultiProductLayout.Progress(-5, 60), "negative elapsed progress clamps to zero");
        True(Math.Abs(MultiProductLayout.Progress(1, 3) - 1f / 3f) < 1e-6f, "fractional progress keeps double division precision");

        // Assembler stack labels and take-out guards.
        Equal("12", MultiProductLayout.ProductCountLabel(12), "produced count text");
        True(MultiProductLayout.ShowStackLabel(2), "stack label shows above one");
        False(MultiProductLayout.ShowStackLabel(1), "stack label hides for a single item");
        Equal("x 5", MultiProductLayout.StackLabel(5), "stack label format matches vanilla spacing");
        Equal(string.Empty, MultiProductLayout.StackLabel(1), "single item has no stack label");

        True(MultiProductLayout.CanTakeProduct(2, 3, 3, 1), "extra product slot with stored items can be taken");
        False(MultiProductLayout.CanTakeProduct(2, 3, 3, 0), "empty product slot cannot be taken");
        False(MultiProductLayout.CanTakeProduct(3, 3, 3, 1), "index beyond products is rejected");
        False(MultiProductLayout.CanTakeProduct(2, 3, 2, 1), "index beyond produced array is rejected");
        False(MultiProductLayout.CanTakeProduct(-1, 3, 3, 1), "negative index is rejected");

        True(MultiProductLayout.CanTakeFromHand(0), "empty hand allows take-out");
        False(MultiProductLayout.CanTakeFromHand(1001), "occupied hand blocks take-out");

        // Take-out clears the whole stack; the package return value only drives the pickup tip.
        var fullTransfer = MultiProductLayout.PlanTakeOut(30, 30);
        Equal(0, fullTransfer.RemainingProduced, "fully stored stack leaves the slot");
        Equal(30, fullTransfer.ItemUpCount, "package tip shows the stored count");
        var overflowTransfer = MultiProductLayout.PlanTakeOut(30, 10);
        Equal(0, overflowTransfer.RemainingProduced, "overflow to delivery or hand still clears the whole slot");
        Equal(10, overflowTransfer.ItemUpCount, "package tip shows only the package return value");
        var handTransfer = MultiProductLayout.PlanTakeOut(30, 0);
        Equal(0, handTransfer.RemainingProduced, "zero package return still clears the slot");
        Equal(0, handTransfer.ItemUpCount, "zero package return shows no pickup tip");

        // Recipe entry rows cover six inputs and three outputs (nine icons) beyond the vanilla seven-icon limit.
        Equal(9, MultiProductLayout.RecipeIconCount(6, 3), "six inputs and three outputs need nine icons");
        Equal(10, MultiProductLayout.RecipeIconCount(6, 4), "six inputs and four outputs need ten icons");
        Equal(0, MultiProductLayout.RecipeIconCount(-1, 0), "negative counts are ignored");
        False(MultiProductLayout.NeedsRecipeEntryExtension(7, 7), "vanilla seven-icon layout is untouched");
        False(MultiProductLayout.NeedsRecipeEntryExtension(7, 5), "vanilla layout covers smaller recipes");
        True(MultiProductLayout.NeedsRecipeEntryExtension(7, 9), "nine icons require array extension");
        True(MultiProductLayout.NeedsRecipeEntryExtension(9, 5), "previously extended rows hide unused icons");
        True(MultiProductLayout.NeedsRecipeEntryExtension(5, 6), "capacity below required icons is extended");

        Equal(0f, MultiProductLayout.RecipeIconX(3, 0), "first result icon x");
        Equal(40f, MultiProductLayout.RecipeIconX(3, 1), "second result icon x");
        Equal(80f, MultiProductLayout.RecipeIconX(3, 2), "third result icon x");
        Equal(120f, MultiProductLayout.RecipeArrowX(3), "arrow follows the third result");
        Equal(160f, MultiProductLayout.RecipeIconX(3, 3), "first input icon leaves one cell for the arrow");
        Equal(200f, MultiProductLayout.RecipeIconX(3, 4), "second input icon x");
        Equal(360f, MultiProductLayout.RecipeIconX(3, 8), "sixth input icon x");
        Equal(160f, MultiProductLayout.RecipeArrowX(4), "arrow follows four results");
        Equal(400f, MultiProductLayout.RecipeIconX(4, 9), "last input icon x for four results and six inputs");

        // The compact icon array omits the arrow. Verify the item shown at every clickable position.
        int[] results = [4101, 4301, 4201];
        int[] inputs = [1001, 1003, 1005, 1002, 1006, 1004];
        int[] display = [4101, 4301, 4201, 0, 1001, 1003, 1005, 1002, 1006, 1004];
        for (int cell = 0; cell < MultiProductLayout.RecipeIconCount(inputs.Length, results.Length); cell++)
        {
            True(MultiProductLayout.TryRecipeEntryCell(3, 6, cell, out var isResult, out var slot), "recipe cell maps to an item");
            int item = (isResult ? results : inputs)[slot];
            int column = Array.IndexOf(display, item);
            Equal(40f * column, MultiProductLayout.RecipeIconX(3, cell), "shown icon agrees with the selected product or ingredient");
            Equal(display[cell < 3 ? cell : cell + 1], item, "array order survives the arrow gap");
        }
        False(MultiProductLayout.TryRecipeEntryCell(1, 2, 3, out _, out _), "shrinking the row invalidates a previously clickable icon");
        False(MultiProductLayout.CanTakeProduct(2, 2, 3, 7), "stale output stock cannot authorize pickup after a recipe change");
        for (int slot = 0; slot < 6; slot++)
        {
            float x = MultiProductLayout.ReplicatorSlotX(6, slot);
            Equal(-x, MultiProductLayout.ReplicatorSlotX(6, 5 - slot), "even output rows center between the middle pair");
            Equal(x - 24, MultiProductLayout.ReplicatorCountX(6, slot), "each count follows its own output");
        }
        False(MultiProductLayout.TryRecipeEntryCell(3, 6, 9, out _, out _), "cell 9 is outside the recipe row");
        False(MultiProductLayout.TryRecipeEntryCell(3, 6, -1, out _, out _), "negative cell is outside the recipe row");
    }
}
