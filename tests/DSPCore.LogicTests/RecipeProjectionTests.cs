using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void RecipeProjectionTests()
    {
        RecipeProjectionRuntime.ResetForTests();
        var previousRecipes = LDB.recipes.dataArray;
        var previousZh = Localization.isZHCN;
        var previousLanguage = Localization.CurrentLanguageLCID;
        try
        {
            var plain = new RecipeProto { ID = 2001 };
            var powered = new RecipeProto { ID = 2002 };
            var overflow = new RecipeProto { ID = 2003 };
            LDB.recipes.dataArray = new[] { plain, powered, overflow };

            Equal(1, plain.GetPowerFactor(), "default power factor");
            Equal(0, plain.GetOverflowMask(), "default overflow mask");
            Equal(1, RecipeProjectionRuntime.GetPowerFactor(2001), "default table power factor");
            Equal(0, RecipeProjectionRuntime.GetOverflowMask(2001), "default table overflow mask");
            Equal(1, RecipeProjectionRuntime.GetPowerFactor(9999), "missing id power factor");
            Equal(0, RecipeProjectionRuntime.GetOverflowMask(-5), "negative id overflow mask");

            Reject<ArgumentOutOfRangeException>(() => plain.SetPowerFactor(0));
            Reject<ArgumentOutOfRangeException>(() => plain.SetPowerFactor(-1));
            Reject<ArgumentOutOfRangeException>(() => plain.SetOverflowMask(-1));
            Reject<ArgumentOutOfRangeException>(() => plain.SetOverflowMask(64));
            Reject<ArgumentNullException>(() => ((RecipeProto)null!).SetPowerFactor(2));
            Reject<ArgumentNullException>(() => ((RecipeProto)null!).GetPowerFactor());
            Reject<ArgumentNullException>(() => ((RecipeProto)null!).SetOverflowMask(0));
            Reject<ArgumentNullException>(() => ((RecipeProto)null!).GetOverflowMask());

            powered.SetPowerFactor(3).SetOverflowMask(RecipeOverflowMasks.FirstProduct | RecipeOverflowMasks.ThirdProduct);
            overflow.SetOverflowMask(RecipeOverflowMasks.All);
            Equal(3, powered.GetPowerFactor(), "declared power factor");
            Equal(RecipeOverflowMasks.FirstProduct | RecipeOverflowMasks.ThirdProduct, powered.GetOverflowMask(), "declared overflow mask");
            Equal(1, RecipeProjectionRuntime.GetPowerFactor(2002), "table not built before rebuild");

            RecipeProjectionRuntime.Rebuild();
            Equal(1, RecipeProjectionRuntime.GetPowerFactor(2001), "plain table factor");
            Equal(3, RecipeProjectionRuntime.GetPowerFactor(2002), "final id power factor");
            Equal(RecipeOverflowMasks.FirstProduct | RecipeOverflowMasks.ThirdProduct, RecipeProjectionRuntime.GetOverflowMask(2002), "final id overflow mask");
            Equal(RecipeOverflowMasks.All, RecipeProjectionRuntime.GetOverflowMask(2003), "all overflow mask");

            powered.ID = 2102;
            LDB.recipes.dataArray = [plain, powered, overflow, new RecipeProto { ID = int.MaxValue }];
            DspCore.Bind("logic.recipe-projection", ModKind.Standard).RebuildRecipes();
            Equal(ERecipeType.Smelt, RecipeProjectionRuntime.GetEffectiveRecipeType(1999, ERecipeType.Smelt), "sparse table keeps fallback");
            Equal(1, RecipeProjectionRuntime.GetPowerFactor(2002), "old id resets after remap");
            Equal(3, RecipeProjectionRuntime.GetPowerFactor(2102), "remapped final id power factor");
            Equal(0, RecipeProjectionRuntime.GetOverflowMask(2002), "old ID loses permission to discard products");
            Equal(5, RecipeProjectionRuntime.GetOverflowMask(2102), "only first and third products may overflow after move");
            False(RecipeProjectionRuntime.TryComputeRequiredEnergy(2002, true, 10000, 0, 270000, out _), "old ID returns to vanilla power");
            powered.ID = 2002;
            RecipeProjectionRuntime.Rebuild();

            True(RecipeProjectionRuntime.TryComputeRequiredEnergy(2002, true, 10000, 0, 270000, out var energy), "powered recipe overrides energy");
            Equal(285000L, energy, "270 kJ base plus 15 kJ per tick");
            True(RecipeProjectionRuntime.TryComputeRequiredEnergy(2002, true, 10000, 500, 270000, out var scaled), "powered recipe scales ratio");
            Equal(427500L, scaled, "50 percent bonus scales base and extra draw");
            False(RecipeProjectionRuntime.TryComputeRequiredEnergy(2001, true, 10000, 0, 270000, out _), "plain recipe keeps vanilla");
            False(RecipeProjectionRuntime.TryComputeRequiredEnergy(2002, false, 10000, 0, 270000, out _), "idle keeps vanilla");
            Equal(0L, RecipeProjectionRuntime.ComputeExtraPowerWatts(2001, 10000, 0), "no extra watts for plain recipe");
            Equal(900000L, RecipeProjectionRuntime.ComputeExtraPowerWatts(2002, 10000, 0), "documented 900 kW at factor three");
            Equal((scaled - 405000L) * 60, RecipeProjectionRuntime.ComputeExtraPowerWatts(2002, 10000, 500), "display matches 60 ticks of extra consumption");

            True(RecipeProjectionRuntime.IsProductAllowed(RecipeOverflowMasks.All, 7), "all flag covers any product index");
            True(RecipeProjectionRuntime.IsProductAllowed(RecipeOverflowMasks.FifthProduct, 4), "fifth product bit");
            False(RecipeProjectionRuntime.IsProductAllowed(RecipeOverflowMasks.Products, 5), "only five product slots");

            var products = new[] { 100, 101 };
            var counts = new[] { 1, 2 };
            var produced = new[] { 0, 0 };
            var register = new int[300];
            for (var i = 0; i < 10; i++)
            {
                True(RecipeProjectionRuntime.TryProduceProducts(ERecipeType.Assemble, 0, products, counts, produced, register), "assemble vanilla cycle");
            }

            Equal(10, produced[0], "vanilla assemble first limit");
            Equal(20, produced[1], "vanilla assemble second limit");
            Equal(10, register[100], "vanilla first register");
            Equal(20, register[101], "vanilla second register");
            False(RecipeProjectionRuntime.TryProduceProducts(ERecipeType.Assemble, 0, products, counts, produced, register), "vanilla assemble full stops");
            Equal(10, produced[0], "vanilla stop keeps produced");

            var smeltProducts = new[] { 102 };
            var smeltCounts = new[] { 3 };
            var smeltProduced = new[] { 96 };
            var smeltRegister = new int[300];
            True(RecipeProjectionRuntime.TryProduceProducts(ERecipeType.Smelt, 0, smeltProducts, smeltCounts, smeltProduced, smeltRegister), "smelt vanilla cycle");
            Equal(99, smeltProduced[0], "smelt produced");
            Equal(3, smeltRegister[102], "smelt register");
            False(RecipeProjectionRuntime.TryProduceProducts(ERecipeType.Smelt, 0, smeltProducts, smeltCounts, smeltProduced, smeltRegister), "smelt vanilla full stops");
            Equal(99, smeltProduced[0], "smelt stop keeps produced");

            produced = new[] { 10, 0 };
            register = new int[300];
            True(RecipeProjectionRuntime.TryProduceProducts(ERecipeType.Assemble, RecipeOverflowMasks.FirstProduct, products, counts, produced, register), "first product overflow keeps producing");
            Equal(10, produced[0], "overflow product clamps at limit");
            Equal(0, register[100], "overflow product drops register output");
            Equal(2, produced[1], "other product still produces");
            Equal(2, register[101], "other product still registers");

            produced = [0, 19];
            True(RecipeProjectionRuntime.TryProduceProducts(ERecipeType.Assemble, RecipeOverflowMasks.SecondProduct, products, counts, produced, register), "partial batch overflows");
            Equal(19, produced[1], "overflow after taking one item must not refill the slot");
            Equal(2, register[101], "skipped batch adds no production");

            produced = new[] { 10, 20 };
            register = new int[300];
            False(RecipeProjectionRuntime.TryProduceProducts(ERecipeType.Assemble, RecipeOverflowMasks.All, products, counts, produced, register), "all products full stops");
            Equal(10, produced[0], "all full keeps first produced");
            Equal(20, produced[1], "all full keeps second produced");
            Equal(0, register[100], "all full skips first register");
            Equal(0, register[101], "all full skips second register");

            produced = new[] { 0, 20 };
            register = new int[300];
            False(RecipeProjectionRuntime.TryProduceProducts(ERecipeType.Assemble, RecipeOverflowMasks.FirstProduct, products, counts, produced, register), "blocked product full stops");
            Equal(0, produced[0], "blocked stop keeps first produced");
            Equal(20, produced[1], "blocked stop keeps second produced");
            Equal(0, register[101], "blocked stop keeps register");

            produced = new[] { 15, 0 };
            register = new int[300];
            True(RecipeProjectionRuntime.TryProduceProducts(ERecipeType.Assemble, RecipeOverflowMasks.All, products, counts, produced, register), "all overflow clamps overfilled product");
            Equal(10, produced[0], "overfilled product clamped to limit");
            Equal(2, produced[1], "second product produces while first overflows");
            Equal(0, register[100], "clamped product drops register output");
            Equal(2, register[101], "clamped cycle registers other product");

            Localization.isZHCN = true;
            var zh = RecipeProjectionRuntime.ResolveRecipeDescription(powered, "base");
            Contains(zh, "base", "zh keeps original description");
            Contains(zh, "此配方允许第 1、3 项产物溢出运行", "zh specific overflow hint");
            Contains(zh, "额外功率：900 kW", "zh power hint");
            var zhAll = RecipeProjectionRuntime.ResolveRecipeDescription(overflow, "base");
            Contains(zhAll, "此配方允许所有产物溢出运行", "zh all overflow hint");

            Localization.isZHCN = false;
            Localization.CurrentLanguageLCID = Localization.LCID_FRFR;
            Equal("base", RecipeProjectionRuntime.ResolveRecipeDescription(powered, "base"), "no forced English in French");
            Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
            var en = RecipeProjectionRuntime.ResolveRecipeDescription(powered, "base");
            Contains(en, "This recipe allows products 1, 3 to overflow.", "en specific overflow hint");
            Contains(en, "Extra power: 900 kW", "en power hint");
            Equal("base", RecipeProjectionRuntime.ResolveRecipeDescription(plain, "base"), "plain recipe keeps description");

            powered.SetRecipeHints(false);
            Equal("base", RecipeProjectionRuntime.ResolveRecipeDescription(powered, "base"), "opt out preserves description");
            Equal(900000L, RecipeProjectionRuntime.ComputeExtraPowerWatts(powered.ID, 10000, 0), "hiding hints does not affect production");
            Contains(RecipeProjectionRuntime.ResolveRecipeDescription(overflow, "base"), "overflow", "other mod still has hints");
            powered.SetRecipeHints(true);
            Equal(en, RecipeProjectionRuntime.ResolveRecipeDescription(powered, "base"), "restore hints without a rebuild");
            powered.SetPowerFactor(1).SetOverflowMask(0);
            Equal(1, powered.GetPowerFactor(), "reset declared power factor");
            Equal(0, powered.GetOverflowMask(), "reset declared overflow mask");
            RecipeProjectionRuntime.Rebuild();
            Equal(1, RecipeProjectionRuntime.GetPowerFactor(2002), "reset table power factor");
            Equal(0, RecipeProjectionRuntime.GetOverflowMask(2002), "reset table overflow mask");
        }
        finally
        {
            Localization.isZHCN = previousZh;
            Localization.CurrentLanguageLCID = previousLanguage;
            LDB.recipes.dataArray = previousRecipes;
            RecipeProjectionRuntime.ResetForTests();
        }
    }
}
