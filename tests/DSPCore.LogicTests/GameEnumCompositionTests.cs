using System;
using System.Linq;
using System.Collections.Generic;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void GameEnumCompositionTests()
    {
        ItemTypeValuesAndRecords();
        RecipeTypeMatcherComposition();
    }

    private static void ItemTypeValuesAndRecords()
    {
        LDB.items.dataArray = [
            new ItemProto { ID = 7301, Name = "composition-item-12" },
            new ItemProto { ID = 7302, Name = "composition-item-14" },
            new ItemProto { ID = 7303, Name = "composition-item-default" }
        ];

        var legacy = new ItemTypeDescriptor("composition.legacy", "mod.composition", "Legacy", new[] { 7303 });
        Equal<int?>(null, legacy.CustomEnumValue, "item descriptor keeps optional custom enum value unset");

        var mod = DspCore.Bind("mod.composition", ModKind.Standard);
        mod.RegisterItemType("composition.item-12", "Item 12", options =>
        {
            options.ItemIds = [7301];
            options.CustomEnumValue = 12;
        });
        mod.RegisterItemType("composition.item-14", "Item 14", options =>
        {
            options.ItemIds = [7302];
            options.CustomEnumValue = 14;
        });
        DspCore.GameEnums.Register(legacy);
        Equal<int?>(12, GameEnums.GetItemTypes().Single(type => type.Id == "mod.composition:composition.item-12").CustomEnumValue,
            "item custom enum value 12 is kept");
        Equal<int?>(14, GameEnums.GetItemTypes().Single(type => type.Id == "mod.composition:composition.item-14").CustomEnumValue,
            "item custom enum value 14 is kept");

        RejectItemValue(() => mod.RegisterItemType("composition.bad-low", "Bad", options => options.CustomEnumValue = 11));
        RejectItemValue(() => mod.RegisterItemType("composition.bad-zero", "Bad", options => options.CustomEnumValue = 0));
        RejectItemValue(() => mod.RegisterItemType("composition.bad-high", "Bad", options => options.CustomEnumValue = 256));
        RejectItemValue(() => new ItemTypeDescriptor("composition.bad-descriptor", "mod.composition", "Bad", new[] { 7301 }, 11));

        True(GameEnums.TryGetItemType("mod.composition:composition.item-12", out var byId), "item type record lookup by id succeeds");
        Equal(12, byId.CustomEnumValue, "item type record lookup returns custom enum value");
        True(GameEnums.TryGetItemTypeByValue(14, out var byValue), "item type record lookup by value succeeds");
        Equal("mod.composition:composition.item-14", byValue.Id, "item type record lookup by value returns last record");
        False(GameEnums.TryGetItemTypeByValue(13, out _), "unregistered item type value lookup fails");
        False(GameEnums.TryGetItemType("composition.missing", out _), "unregistered item type id lookup fails");
        True(GameEnums.TryGetItemTypeByValue(GameEnums.CustomItemTypeValue, out var defaultRecord),
            "omitted item value falls back to reserved 100");
        Equal("composition.legacy", defaultRecord.Id, "default item value record matches the latest 100 registration");

        True(GameEnums.TryGetItemType("mod.composition:composition.item-12", out _), "item type lookup warmup");
        True(GameEnums.TryGetItemTypeByValue(14, out _), "item type value lookup warmup");
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 256; i++)
        {
            GameEnums.TryGetItemType("mod.composition:composition.item-12", out _);
            GameEnums.TryGetItemTypeByValue(14, out _);
            GameEnums.TryGetItemTypeByValue(13, out _);
        }
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - allocatedBefore, "item type record lookups allocate nothing");

        ItemTypeRuntime.Apply();
        True(LDB.items.Select(7301)!.IsCustomItemType(), "registered value 12 is a custom type");
        Equal((EItemType)12, LDB.items.Select(7301)!.Type, "custom item value 12 is projected");
        Equal((EItemType)14, LDB.items.Select(7302)!.Type, "custom item value 14 is projected");
        Equal((EItemType)GameEnums.CustomItemTypeValue, LDB.items.Select(7303)!.Type, "omitted item value keeps reserved 100");
        True(GameEnums.TryGetItemTypeForItem(7301, out var runtimeRecord), "runtime item type query succeeds");
        Equal(12, runtimeRecord.CustomEnumValue, "runtime item type keeps custom enum value");

        var direct = new ItemProto { ID = 7304, Name = "composition-direct" };
        True(direct.SetCustomItemType(), "direct item marker still succeeds");
        Equal((EItemType)GameEnums.CustomItemTypeValue, direct.Type, "direct item marker keeps reserved 100");

        static void RejectItemValue(Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentOutOfRangeException)
            {
                return;
            }

            throw new InvalidOperationException("Invalid custom item enum value was accepted.");
        }
    }

    private static void RecipeTypeMatcherComposition()
    {
        var order = new List<string>();
        var version = Production.Version;

        var first = DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)12, type =>
        {
            order.Add("first");
            return (int)type == 9;
        });
        Equal(version + 1, Production.Version, "first matcher registration invalidates production cache");

        var failing = DspCore.Bind("mod.broken", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)12, type =>
        {
            order.Add("failing");
            throw new InvalidOperationException("matcher failure");
        });
        Equal(version + 2, Production.Version, "second matcher registration invalidates production cache");

        var last = DspCore.Bind("mod.peer", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)12, type =>
        {
            order.Add("last");
            return (int)type == 10;
        });
        Equal(version + 3, Production.Version, "third matcher registration invalidates production cache");

        True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9),
            "first matcher accepts type 9 while later matchers stay registered");
        SequenceEqual(new[] { "first" }, order, "accepting matcher short-circuits ordered evaluation");

        order.Clear();
        DspCore.Errors.Clear();
        True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)10),
            "last matcher accepts type 10 after the first matcher declines");
        SequenceEqual(new[] { "first", "failing", "last" }, order, "matchers evaluate in registration order");
        Equal(1, DspCore.Errors.Reports.Count, "matcher failure is reported once");
        DspCore.Errors.Clear();

        order.Clear();
        False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, ERecipeType.Assemble),
            "combined matchers reject unlisted recipe types");
        SequenceEqual(new[] { "first", "failing", "last" }, order, "rejected recipe evaluates every matcher");
        Equal(1, DspCore.Errors.Reports.Count, "rejected recipe still reports the failing matcher once");
        DspCore.Errors.Clear();

        False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)14, (ERecipeType)9),
            "matchers stay scoped to their machine type");

        last.Dispose();
        Equal(version + 4, Production.Version, "disposing one matcher invalidates production cache");
        DspCore.Errors.Clear();
        False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)10),
            "disposed matcher stops accepting while others remain");
        Equal(1, DspCore.Errors.Reports.Count, "remaining failing matcher still reports");
        DspCore.Errors.Clear();
        True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9),
            "first matcher stays active after disposing the last one");

        failing.Dispose();
        Equal(version + 5, Production.Version, "disposing the failing matcher invalidates production cache");
        DspCore.Errors.Clear();
        False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)10),
            "no matcher accepts type 10 after the failing and last matchers are gone");
        Equal(0, DspCore.Errors.Reports.Count, "removed failing matcher no longer reports");

        var replacement = DspCore.Bind("mod.peer", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)12, type => (int)type == 10);
        last.Dispose();
        True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)10), "stale peer handle cannot remove the new registration");
        True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9), "peer replacement leaves first owner active");
        Equal(version + 6, Production.Version, "new matcher registration invalidates production cache");
        first.Dispose();
        Equal(version + 7, Production.Version, "disposing the first matcher invalidates production cache");
        False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9),
            "first matcher is removed after disposal");
        True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)10),
            "later matcher keeps accepting after the first matcher is disposed");

        replacement.Dispose();
        Equal(version + 8, Production.Version, "disposing the final matcher invalidates production cache");
        first.Dispose();
        Equal(version + 8, Production.Version, "disposing a stale handle is idempotent");
        False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)10),
            "no matcher remains after every handle is disposed");

        var matcherAllocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        using (DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)12, type => (int)type == 9))
        {
            True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9), "matcher warmup accepts");
            matcherAllocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 256; i++)
            {
                GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9);
                GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, ERecipeType.Assemble);
            }
            Equal(0L, GC.GetAllocatedBytesForCurrentThread() - matcherAllocatedBefore, "composed matcher evaluation allocates nothing");
        }
    }
}
