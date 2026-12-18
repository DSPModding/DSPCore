using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void RecipeSlotTests()
    {
        // 1. EnsureNeedsLength: preserves vanilla 6 floor, grows cleanly above 6, reuses when already sufficient
        int[]? needs = null;
        RecipeSlotRuntime.EnsureNeedsLength(ref needs, 4);
        Equal(6, needs!.Length, "vanilla minimum 6 slots");
        needs[0] = 1001;
        needs[5] = 1006;
        var prevRef = needs;
        RecipeSlotRuntime.EnsureNeedsLength(ref needs, 6);
        True(ReferenceEquals(prevRef, needs), "reuse when capacity already matches");

        RecipeSlotRuntime.EnsureNeedsLength(ref needs, 9);
        Equal(9, needs!.Length, "expanded to 9 slots");
        Equal(1001, needs[0], "preserved slot 0");
        Equal(1006, needs[5], "preserved slot 5");
        Equal(0, needs[6], "zero-initialized slot 6");
        Equal(0, needs[8], "zero-initialized slot 8");

        needs[8] = 2009;
        RecipeSlotRuntime.RestoreNeedsLength(ref needs, 4);
        Equal(6, needs!.Length, "import trims obsolete slots when a recipe shrinks");
        Equal(1001, needs[0], "import preserves retained slots");
        Equal(-1, RecipeSlotRuntime.IndexOfNeed(needs, 2009), "removed ingredient no longer requested");
        RecipeSlotRuntime.RestoreNeedsLength(ref needs, 8);
        Equal(8, needs!.Length, "import grows old six-slot saves");
        Equal(0, needs[7], "new import slots start empty");

        // 2. ContainsNeed / IndexOfNeed / HasNeedFromSlot5
        needs = new[] { 0, 0, 0, 0, 0, 0, 0, 2008, 0 };
        True(RecipeSlotRuntime.ContainsNeed(needs, 2008), "contains slot 7");
        False(RecipeSlotRuntime.ContainsNeed(needs, 0), "itemId 0 never matches");
        Equal(7, RecipeSlotRuntime.IndexOfNeed(needs, 2008), "index of slot 7");
        Equal(-1, RecipeSlotRuntime.IndexOfNeed(needs, 9999), "missing item returns -1");
        Equal(1, RecipeSlotRuntime.HasNeedFromSlot5(needs), "slot 7 triggers HasNeedFromSlot5 when 0..5 are zero");

        var allZero = new int[10];
        Equal(0, RecipeSlotRuntime.HasNeedFromSlot5(allZero), "all-zero returns 0");
        var onlySlot5 = new[] { 0, 0, 0, 0, 0, 1006 };
        Equal(1, RecipeSlotRuntime.HasNeedFromSlot5(onlySlot5), "slot 5 triggers HasNeedFromSlot5");
        var onlySlot3 = new[] { 0, 0, 0, 1004, 0, 0 };
        Equal(0, RecipeSlotRuntime.HasNeedFromSlot5(onlySlot3), "slot <5 alone does not trigger HasNeedFromSlot5");

        // 3. FillAssemblerNeeds for 8 ingredients + tail zeroing
        int[] req8 = { 101, 102, 103, 104, 105, 106, 107, 108 };
        int[] cnt8 = { 1, 2, 1, 1, 1, 1, 3, 2 };
        // speedOverride=10000, timeSpend=60 -> buffer = 10000*180/60 + 1 = 30001? Wait: in DSP speedOverride=10000 -> buffer=30001? No, speedOverride=10000 is 1.0x? Wait: speedOverride=10000, timeSpend=60 -> 10000*180/60=30000 -> no, in DSP timeSpend=60, speedOverride=10000? Let's test small speedOverride=1, timeSpend=180 -> buffer=2
        int[] served8 = { 2, 3, 5, 5, 5, 5, 5, 4 }; // buffer=2 => needs counts: [2,4,2,2,2,2,6,4] => only slots 1 (3<4) and 6 (5<6) needed!
        int[] asmNeeds = new int[10];
        asmNeeds[8] = 999;
        asmNeeds[9] = 999;
        RecipeSlotRuntime.FillAssemblerNeeds(req8, cnt8, served8, asmNeeds, speedOverride: 1, timeSpend: 180);
        Equal(0, asmNeeds[0], "slot 0 full");
        Equal(102, asmNeeds[1], "slot 1 needs item 102");
        Equal(0, asmNeeds[5], "slot 5 full");
        Equal(107, asmNeeds[6], "slot 6 needs item 107");
        Equal(0, asmNeeds[7], "slot 7 full");
        Equal(0, asmNeeds[8], "tail slot 8 cleared");
        Equal(0, asmNeeds[9], "tail slot 9 cleared");

        // 4. FillLabAssembleNeeds for 8 ingredients
        int[] labServed = { 6, 6, 6, 6, 6, 6, 5, 2 };
        int[] labNeeds = new int[8];
        RecipeSlotRuntime.FillLabAssembleNeeds(req8, cnt8, labServed, labNeeds, speedOverride: 10000, timeSpend: 6000000);
        Equal(0, labNeeds[0], "lab slot 0 full at 6");
        Equal(107, labNeeds[6], "lab slot 6 needs item 107");
        Equal(108, labNeeds[7], "lab slot 7 needs item 108");

        cnt8[6] = 8;
        labServed[6] = 6;
        RecipeSlotRuntime.FillLabAssembleNeeds(req8, cnt8, labServed, labNeeds, 10000, 6000000);
        Equal(107, labNeeds[6], "keep requesting until one batch can start");
        labServed[6] = 8;
        RecipeSlotRuntime.FillLabAssembleNeeds(req8, cnt8, labServed, labNeeds, 10000, 6000000);
        Equal(0, labNeeds[6], "stop requesting at one full batch above the normal buffer");

        // 5. TryInsertIntoServed hits slots >= 6 and preserves inc / remainInc
        int[] insServed = new int[8];
        int[] insInc = new int[8];
        int inserted = RecipeSlotRuntime.TryInsertIntoServed(req8, insServed, insInc, 108, 4, 16, out byte remainInc);
        Equal(4, inserted, "inserted 4 of slot 7 item");
        Equal(0, remainInc, "remainInc consumed");
        Equal(4, insServed[7], "served[7] incremented");
        Equal(16, insInc[7], "incServed[7] incremented");

        int missed = RecipeSlotRuntime.TryInsertIntoServed(req8, insServed, insInc, 999, 2, 8, out byte remainMiss);
        Equal(0, missed, "unmatched item rejected");
        Equal(8, remainMiss, "unmatched remainInc preserved");

        // 6. TryPickFromProduced matches against needs slot 7
        int[] products = { 501, 108, 503 };
        int[] produced = { 3, 2, 1 };
        int picked = RecipeSlotRuntime.TryPickFromProduced(products, produced, filter: 0, new[] { 0, 0, 0, 0, 0, 0, 0, 108 });
        Equal(108, picked, "picked product matching slot 7 need");
        Equal(1, produced[1], "produced count decremented");
        int filteredOut = RecipeSlotRuntime.TryPickFromProduced(products, produced, filter: 501, new[] { 0, 0, 0, 0, 0, 0, 0, 108 });
        Equal(0, filteredOut, "filter excludes unmatched product");

        // 7. SplitInc matches vanilla integer division + remainder distribution
        int n = 4, m = 10;
        int incTaken = RecipeSlotRuntime.SplitInc(ref n, ref m, 1);
        Equal(3, n, "remaining count after split");
        Equal(2, incTaken, "split inc taken for 1/4 of 10");
        Equal(8, m, "remaining inc after split");

        // 8. AssemblerWindowRequiredWidth expands above baseWidth for >6 inputs
        float wVanilla = RecipeSlotRuntime.AssemblerWindowRequiredWidth(500f, 160f, 6);
        True(wVanilla >= 492f && wVanilla <= 500.1f, "6 inputs fit in 500px vanilla window");
        float w8 = RecipeSlotRuntime.AssemblerWindowRequiredWidth(500f, 160f, 8);
        True(w8 >= 590f, "8 inputs widen window cleanly");
    }
}
