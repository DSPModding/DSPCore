namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void RecipeSlotTests()
    {
        byte[] packet = [246,247,248,249,250,2,1,1,1,255];
        Equal(1, RecipeSlotRuntime.CargoIndex(packet, 10, 4, 2), "valid cargo at rear");
        Equal(-1, RecipeSlotRuntime.CargoIndex(packet, 10, 4, 1), "pool end is exclusive");
        Equal(-1, RecipeSlotRuntime.CargoIndex(packet, 11, 4, 2), "length exceeds buffer");
        Equal(-1, RecipeSlotRuntime.CargoIndex(packet, 9, 4, 2), "truncated cargo");
        packet[5] = 0;
        Equal(-1, RecipeSlotRuntime.CargoIndex(packet, 10, 4, 2), "zero digit is malformed");
        var path = new CargoPath();
        False(path.TryPutAtHead(12000, 1, 0), "reject invalid item");
        True(path.TryPutAtHead(1001, 3, 7), "insert one stack");
        False(path.TryPutAtHead(1001, 3, 7), "occupied head preserves old stack");
        Equal(0, path.TakeAtRear(out byte amount, out byte points, 1002), "filter mismatch");
        Equal(0, (int)amount + points, "no phantom pickup");
        Equal(1001, path.TakeAtRear(out amount, out points), "valid pickup");
        Equal((3,7), ((int)amount,(int)points), "stack and spray points preserved");
        Equal(0, path.TakeAtRear(out _, out _), "cargo removed exactly once");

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
        SequenceEqual(new[] { 1001, 0, 0, 0, 0, 1006, 0, 0, 0 }, needs!, "growth preserves existing needs");

        needs![8] = 2009;
        RecipeSlotRuntime.RestoreNeedsLength(ref needs, 4);
        SequenceEqual(new[] { 1001, 0, 0, 0, 0, 1006 }, needs!, "import removes obsolete needs");
        RecipeSlotRuntime.RestoreNeedsLength(ref needs, 8);
        SequenceEqual(new[] { 1001, 0, 0, 0, 0, 1006, 0, 0 }, needs!, "import grows six-slot saves");

        // 2. ContainsNeed / IndexOfNeed / HasNeedFromSlot5
        needs = new[] { 0, 0, 0, 0, 0, 0, 0, 2008, 0 };
        True(RecipeSlotRuntime.ContainsNeed(needs, 2008), "contains slot 7");
        False(RecipeSlotRuntime.ContainsNeed(needs, 0), "itemId 0 never matches");
        Equal(7, RecipeSlotRuntime.IndexOfNeed(needs, 2008), "index of slot 7");
        Equal(-1, RecipeSlotRuntime.IndexOfNeed(needs, 9999), "missing item returns -1");
        Equal(1, RecipeSlotRuntime.HasNeedFromSlot5(needs), "slot 7 triggers HasNeedFromSlot5 when 0..5 are zero");

        int[] bulletNeeds = { 101, 0, 0, 0, 0, 106, 107, 108 };
        True(RecipeSlotRuntime.MatchesBulletNeedTail(bulletNeeds, 106), "last vanilla bullet slot");
        True(RecipeSlotRuntime.MatchesBulletNeedTail(bulletNeeds, 107), "seventh bullet slot");
        True(RecipeSlotRuntime.MatchesBulletNeedTail(bulletNeeds, 108), "last extended bullet slot");
        False(RecipeSlotRuntime.MatchesBulletNeedTail(bulletNeeds, 109), "unrequested ammo remains in source");
        False(RecipeSlotRuntime.MatchesBulletNeedTail(bulletNeeds[..6], 107), "vanilla six-slot rejection");

        var allZero = new int[10];
        Equal(0, RecipeSlotRuntime.HasNeedFromSlot5(allZero), "all-zero returns 0");
        var onlySlot5 = new[] { 0, 0, 0, 0, 0, 1006 };
        Equal(1, RecipeSlotRuntime.HasNeedFromSlot5(onlySlot5), "slot 5 triggers HasNeedFromSlot5");
        var onlySlot3 = new[] { 0, 0, 0, 1004, 0, 0 };
        Equal(0, RecipeSlotRuntime.HasNeedFromSlot5(onlySlot3), "slot <5 alone does not trigger HasNeedFromSlot5");

        // 3. FillAssemblerNeeds for 8 ingredients + tail zeroing
        int[] req8 = { 101, 102, 103, 104, 105, 106, 107, 108 };
        int[] cnt8 = { 1, 2, 1, 1, 1, 1, 3, 2 };
        int[] served8 = { 2, 3, 5, 5, 5, 5, 5, 4 };
        int[] asmNeeds = new int[10];
        asmNeeds[8] = 999;
        asmNeeds[9] = 999;
        RecipeSlotRuntime.FillAssemblerNeeds(req8, cnt8, served8, asmNeeds, speedOverride: 1, timeSpend: 180);
        SequenceEqual(new[] { 0, 102, 0, 0, 0, 0, 107, 0, 0, 0 }, asmNeeds, "request two batches and clear stale slots");

        var last = RecipeSlotRuntime.LabSlot(11, 12);
        var above = RecipeSlotRuntime.LabSlot(8, 12);
        True(above.Y - last.Y >= 96f * last.Scale, "fourth row clears the third row hit area");

        // 4. FillLabAssembleNeeds for 8 ingredients
        int[] labServed = { 6, 6, 6, 6, 6, 6, 5, 2 };
        int[] labNeeds = new int[8];
        RecipeSlotRuntime.FillLabAssembleNeeds(req8, cnt8, labServed, labNeeds, speedOverride: 10000, timeSpend: 6000000);
        SequenceEqual(new[] { 0, 0, 0, 0, 0, 0, 107, 108 }, labNeeds, "lab requests both extra ingredients");

        cnt8[6] = 8;
        labServed[6] = 6;
        RecipeSlotRuntime.FillLabAssembleNeeds(req8, cnt8, labServed, labNeeds, 10000, 6000000);
        Equal(107, labNeeds[6], "keep requesting until one batch can start");
        labServed[6] = 8;
        RecipeSlotRuntime.FillLabAssembleNeeds(req8, cnt8, labServed, labNeeds, 10000, 6000000);
        Equal(0, labNeeds[6], "stop requesting at one full batch above the normal buffer");

        RecipeSlotRuntime.FillLabAssembleNeeds([101], [8], [9], labNeeds, 10000, 6000000, hasNextLab: true);
        Equal(101, labNeeds[0], "one more item must reach the upper lab above the nine reserved");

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
