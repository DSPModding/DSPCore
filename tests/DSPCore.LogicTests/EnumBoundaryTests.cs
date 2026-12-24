using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static class EnumBoundaryTests
{
    internal static void Run()
    {
        DspCore.ResetForTests();
        DescriptorValidationAndFailureAtomicity();
        CrossModOwnershipAndValueConflicts();
        BindRecipeOrderingAndOwnership();
        RuntimeIdConcurrency();

        DspCore.ResetForTests();
        MatcherRangeAndSlotIntegrity();
        BuilderDeferredOrderingAndReplacement();
        DspCore.ResetForTests();
    }

    private static void DescriptorValidationAndFailureAtomicity()
    {
        var registry = new GameEnumRegistry();
        registry.Register(new RecipeTypeDescriptor("alpha.forge", "mod.alpha", "Alpha", new[] { 101, 102 }, new[] { 201 }, 9));

        Throws<ArgumentException>(
            () => registry.Register(new RecipeTypeDescriptor(null!, "mod.alpha", "Bad")),
            "null recipe type id is rejected");
        Throws<ArgumentException>(
            () => registry.Register(new RecipeTypeDescriptor(" ", "mod.alpha", "Bad")),
            "blank recipe type id is rejected");
        Throws<ArgumentException>(
            () => registry.Register(new RecipeTypeDescriptor("alpha.bad", null!, "Bad")),
            "null recipe owner is rejected");
        Throws<ArgumentException>(
            () => registry.Register(new RecipeTypeDescriptor("alpha.bad", "   ", "Bad")),
            "blank recipe owner is rejected");
        Throws<ArgumentException>(
            () => registry.Register(new ItemTypeDescriptor(null!, "mod.alpha", "Bad")),
            "null item type id is rejected");
        Throws<ArgumentException>(
            () => registry.Register(new ItemTypeDescriptor("alpha.bad", "", "Bad")),
            "blank item owner is rejected");
        var invalidRecipe = new RecipeTypeDescriptor("alpha.forge", "mod.alpha", "Bad", new[] { 999 }, null, 9)
        {
            CustomEnumValue = 8
        };
        Throws<ArgumentOutOfRangeException>(
            () => registry.Register(invalidRecipe),
            "invalid recipe value is rejected before replacement");
        var invalidItem = new ItemTypeDescriptor("alpha.items", "mod.alpha", "Bad", new[] { 301 }, 12)
        {
            CustomEnumValue = 11
        };
        Throws<ArgumentOutOfRangeException>(
            () => registry.Register(invalidItem),
            "invalid item value is rejected before registration");

        var recipe = registry.GetRecipeTypes().Single();
        Equal("alpha.forge", recipe.Id, "failed recipe declarations keep the original id");
        Equal("mod.alpha", recipe.OwnerModGuid, "failed recipe declarations keep the original owner");
        Equal("Alpha", recipe.DisplayName, "failed recipe declarations keep the original display name");
        Equal<int?>(9, recipe.CustomEnumValue, "failed recipe declarations keep the original enum value");
        SequenceEqual(new[] { 101, 102 }, recipe.RecipeIds!, "failed recipe declarations keep the original recipe ids");
        SequenceEqual(new[] { 201 }, recipe.AssemblerItemIds!, "failed recipe declarations keep the original machine list");
        Equal(0, registry.GetItemTypes().Count, "failed item declarations leave the registry empty");

        var runtimeRegistry = new GameEnumRegistry();
        Throws<ArgumentException>(() => runtimeRegistry.GetOrAssignRecipeTypeRuntimeId(null!), "null recipe runtime id is rejected");
        Throws<ArgumentException>(() => runtimeRegistry.GetOrAssignRecipeTypeRuntimeId(" "), "blank recipe runtime id is rejected");
        Throws<ArgumentException>(() => runtimeRegistry.GetOrAssignItemTypeRuntimeId(""), "empty item runtime id is rejected");
        Equal(1, runtimeRegistry.GetOrAssignRecipeTypeRuntimeId("alpha.first"), "first valid recipe runtime id starts at one");
        Equal(1, runtimeRegistry.GetOrAssignRecipeTypeRuntimeId("alpha.first"), "recipe runtime id is stable");
        Equal(2, runtimeRegistry.GetOrAssignRecipeTypeRuntimeId("alpha.second"), "second recipe runtime id is contiguous");
        Equal(1, runtimeRegistry.GetOrAssignItemTypeRuntimeId("alpha.item"), "item runtime ids are independent");
    }

    private static void CrossModOwnershipAndValueConflicts()
    {
        var registry = new GameEnumRegistry();
        registry.Register(new RecipeTypeDescriptor("alpha.forge", "mod.alpha", "Alpha Forge", new[] { 101, 102 }, new[] { 201 }, 9));

        Throws<InvalidOperationException>(
            () => registry.Register(new RecipeTypeDescriptor("alpha.forge", "mod.beta", "Hijack", new[] { 103 }, new[] { 202 }, 10)),
            "foreign recipe id is rejected");
        var recipe = registry.GetRecipeTypes().Single();
        Equal("mod.alpha", recipe.OwnerModGuid, "foreign recipe registration keeps the owner");
        Equal("Alpha Forge", recipe.DisplayName, "foreign recipe registration keeps the display name");
        Equal<int?>(9, recipe.CustomEnumValue, "foreign recipe registration keeps the enum value");
        SequenceEqual(new[] { 101, 102 }, recipe.RecipeIds!, "foreign recipe registration keeps recipe ids");
        SequenceEqual(new[] { 201 }, recipe.AssemblerItemIds!, "foreign recipe registration keeps machine ids");

        Throws<InvalidOperationException>(
            () => registry.Register(new RecipeTypeDescriptor("beta.forge", "mod.beta", "Beta Forge", new[] { 103 }, null, 9)),
            "duplicate distinct recipe enum value is rejected");
        Equal(1, registry.GetRecipeTypes().Count, "rejected recipe value conflict adds no declaration");

        registry.Register(new RecipeTypeDescriptor("beta.default", "mod.beta", "Beta Default", new[] { 103 }, null));
        registry.Register(new RecipeTypeDescriptor("gamma.default", "mod.gamma", "Gamma Default", new[] { 104 }, null, 20));
        Equal(3, registry.GetRecipeTypes().Count, "shared default recipe value 20 is allowed across mods");

        registry.Register(new RecipeTypeDescriptor("alpha.forge", "mod.alpha", "Alpha Replaced", new[] { 105 }, new[] { 205 }, 14));
        var replacedRecipe = registry.GetRecipeTypes().Single(type => type.Id == "alpha.forge");
        Equal("Alpha Replaced", replacedRecipe.DisplayName, "same-owner replacement keeps the new display name");
        Equal<int?>(14, replacedRecipe.CustomEnumValue, "same-owner replacement moves to the new enum value");
        SequenceEqual(new[] { 105 }, replacedRecipe.RecipeIds!, "same-owner replacement replaces recipe ids");
        SequenceEqual(new[] { 205 }, replacedRecipe.AssemblerItemIds!, "same-owner replacement replaces machine ids");

        registry.Register(new RecipeTypeDescriptor("beta.freed", "mod.beta", "Beta Freed", new[] { 106 }, null, 9));
        True(
            registry.GetRecipeTypes().Any(type => type.Id == "beta.freed" && type.CustomEnumValue == 9),
            "released recipe enum value can be claimed after same-owner replacement");

        registry.Register(new ItemTypeDescriptor("alpha.items", "mod.alpha", "Alpha Items", new[] { 301 }, 12));
        Throws<InvalidOperationException>(
            () => registry.Register(new ItemTypeDescriptor("alpha.items", "mod.beta", "Hijack", new[] { 302 }, 14)),
            "foreign item id is rejected");
        True(
            registry.TryGetItemType("alpha.items", out var itemRecord)
            && itemRecord.OwnerModGuid == "mod.alpha"
            && itemRecord.DisplayName == "Alpha Items"
            && itemRecord.CustomEnumValue == 12,
            "foreign item registration keeps the original descriptor");
        True(
            registry.TryGetItemTypeByValue(12, out var byValue) && byValue.Id == "alpha.items",
            "foreign item registration keeps the original value mapping");

        Throws<InvalidOperationException>(
            () => registry.Register(new ItemTypeDescriptor("beta.items", "mod.beta", "Beta Items", new[] { 303 }, 12)),
            "duplicate distinct item enum value is rejected");
        Throws<InvalidOperationException>(
            () => registry.Register(new ItemTypeDescriptor("alpha.other", "mod.alpha", "Alpha Other", new[] { 304 }, 12)),
            "another record from the same owner cannot reuse a distinct item enum value");
        Equal(1, registry.GetItemTypes().Count, "rejected item conflicts add no declaration");

        registry.Register(new ItemTypeDescriptor("alpha.default", "mod.alpha", "Alpha Default", new[] { 401 }));
        registry.Register(new ItemTypeDescriptor("beta.default", "mod.beta", "Beta Default", new[] { 402 }));
        True(
            registry.TryGetItemTypeByValue(100, out var defaultRecord) && defaultRecord.Id == "beta.default",
            "shared default item value 100 lookup returns the last registered record");
        registry.Register(new ItemTypeDescriptor("beta.default", "mod.beta", "Beta Replaced", new[] { 403 }, 15));
        True(
            registry.TryGetItemTypeByValue(100, out var restoredDefault) && restoredDefault.Id == "alpha.default",
            "replacing the current default record restores the earlier shared default record");
        True(
            registry.TryGetItemTypeByValue(15, out var movedRecord) && movedRecord.Id == "beta.default",
            "same-owner replacement moves the record to its new distinct value");
        Throws<InvalidOperationException>(
            () => registry.Register(new ItemTypeDescriptor("gamma.items", "mod.gamma", "Gamma Items", new[] { 404 }, 15)),
            "moved distinct item value remains exclusive");
        True(
            registry.TryGetItemTypeByValue(15, out var stillMoved) && stillMoved.Id == "beta.default",
            "failed item conflict keeps the moved value mapping");

        registry.Register(new ItemTypeDescriptor("alpha.items", "mod.alpha", "Alpha Items 14", new[] { 305 }, 14));
        registry.Register(new ItemTypeDescriptor("gamma.items", "mod.gamma", "Gamma Items", new[] { 306 }, 12));
        True(
            registry.TryGetItemTypeByValue(12, out var reusedValue) && reusedValue.Id == "gamma.items",
            "released item enum value can be claimed after same-owner replacement");
    }

    private static void BindRecipeOrderingAndOwnership()
    {
        var registry = new GameEnumRegistry();
        registry.BindRecipe("alpha.forge", "mod.alpha", "First", 101, new[] { 201 });
        registry.BindRecipe("alpha.forge", "mod.alpha", "Second", 102, new[] { 202 });
        registry.BindRecipe("alpha.forge", "mod.alpha", "Third", 101, new[] { 202, 203 });

        var type = registry.GetRecipeTypes().Single();
        Equal("mod.alpha", type.OwnerModGuid, "builder recipe type keeps the owner");
        Equal("Third", type.DisplayName, "last builder display name wins");
        SequenceEqual(new[] { 101, 102 }, type.RecipeIds!.OrderBy(id => id), "builder recipe ids merge and deduplicate");
        SequenceEqual(new[] { 201, 202, 203 }, type.AssemblerItemIds!.OrderBy(id => id), "builder machine ids merge and deduplicate");

        registry.BindRecipe("alpha.forge", "mod.alpha", "Fourth", 103, Array.Empty<int>());
        var afterOmittedMachines = registry.GetRecipeTypes().Single();
        Equal("Fourth", afterOmittedMachines.DisplayName, "builder display name still follows the last call");
        SequenceEqual(new[] { 101, 102, 103 }, afterOmittedMachines.RecipeIds!.OrderBy(id => id), "builder recipe ids append after an omitted machine list");
        SequenceEqual(new[] { 201, 202, 203 }, afterOmittedMachines.AssemblerItemIds!.OrderBy(id => id), "omitted machine list keeps previously listed machines");

        Throws<InvalidOperationException>(
            () => registry.BindRecipe("alpha.forge", "mod.beta", "Hijack", 999, new[] { 999 }),
            "foreign builder append is rejected");
        var afterConflict = registry.GetRecipeTypes().Single();
        Equal("Fourth", afterConflict.DisplayName, "foreign builder append keeps the display name");
        True(!afterConflict.RecipeIds!.Contains(999), "foreign builder append does not add a recipe id");
        True(!afterConflict.AssemblerItemIds!.Contains(999), "foreign builder append does not add a machine id");

        registry.BindRecipe("alpha.forge", "mod.alpha", "Recovered", 104, new[] { 204 });
        var recovered = registry.GetRecipeTypes().Single();
        Equal("Recovered", recovered.DisplayName, "builder continues after a rejected foreign append");
        SequenceEqual(new[] { 101, 102, 103, 104 }, recovered.RecipeIds!.OrderBy(id => id), "rejected foreign append preserves accumulated recipe ids");
        SequenceEqual(new[] { 201, 202, 203, 204 }, recovered.AssemblerItemIds!.OrderBy(id => id), "rejected foreign append preserves accumulated machine ids");

        Throws<ArgumentException>(
            () => registry.BindRecipe(" ", "mod.alpha", "Bad", 999, new[] { 999 }),
            "blank builder recipe type id is rejected");
        Throws<ArgumentException>(
            () => registry.BindRecipe("alpha.forge", " ", "Bad", 999, new[] { 999 }),
            "blank builder owner is rejected");

        registry.BindRecipe("alpha.empty", "mod.alpha", "Empty", 201, Array.Empty<int>());
        registry.BindRecipe("alpha.empty", "mod.alpha", "Empty", 202, new[] { 401 });
        var emptyMerged = registry.GetRecipeTypes().Single(item => item.Id == "alpha.empty");
        SequenceEqual(new[] { 401 }, emptyMerged.AssemblerItemIds!, "first explicit machine list is kept after an unrestricted builder call");

        var snapshot = registry.GetRecipeTypes();
        registry.Register(new RecipeTypeDescriptor("alpha.forge", "mod.alpha", "Direct", new[] { 300 }, new[] { 300 }));
        Equal(4, snapshot.Single(item => item.Id == "alpha.forge").RecipeIds!.Count, "previous declaration snapshot is preserved");
        var direct = registry.GetRecipeTypes().Single(item => item.Id == "alpha.forge");
        Equal("Direct", direct.DisplayName, "direct same-owner registration replaces the whole declaration");
        SequenceEqual(new[] { 300 }, direct.RecipeIds!, "direct registration replaces builder recipe ids");
        SequenceEqual(new[] { 300 }, direct.AssemblerItemIds!, "direct registration replaces builder machine ids");

        registry.BindRecipe("alpha.forge", "mod.alpha", "Append", 301, new[] { 301 });
        var appended = registry.GetRecipeTypes().Single(item => item.Id == "alpha.forge");
        Equal("Append", appended.DisplayName, "builder after direct registration keeps the new display name");
        SequenceEqual(new[] { 300, 301 }, appended.RecipeIds!.OrderBy(id => id), "builder after direct registration appends from direct recipe ids");
        SequenceEqual(new[] { 300, 301 }, appended.AssemblerItemIds!.OrderBy(id => id), "builder after direct registration merges the direct machine list");

        Throws<InvalidOperationException>(
            () => registry.Register(new RecipeTypeDescriptor("alpha.forge", "mod.beta", "Hijack", new[] { 400 }, new[] { 400 })),
            "foreign direct replacement after builder append is rejected");
        var final = registry.GetRecipeTypes().Single(item => item.Id == "alpha.forge");
        Equal("Append", final.DisplayName, "foreign direct replacement keeps the display name");
        True(!final.RecipeIds!.Contains(400), "foreign direct replacement does not add recipe ids");
        True(!final.AssemblerItemIds!.Contains(400), "foreign direct replacement does not add machine ids");

        var conflictRegistry = new GameEnumRegistry();
        conflictRegistry.Register(new RecipeTypeDescriptor("beta.forge", "mod.beta", "Beta", new[] { 200 }, null, 10));
        conflictRegistry.BindRecipe("alpha.forge", "mod.alpha", "Alpha", 101, new[] { 201 });
        Throws<InvalidOperationException>(
            () => conflictRegistry.BindRecipe("alpha.forge", "mod.alpha", "Bad", 999, new[] { 999 }, 10),
            "builder explicit enum value conflict is rejected");
        var unchanged = conflictRegistry.GetRecipeTypes().Single(item => item.Id == "alpha.forge");
        Equal("Alpha", unchanged.DisplayName, "failed builder enum conflict keeps the display name");
        SequenceEqual(new[] { 101 }, unchanged.RecipeIds!, "failed builder enum conflict keeps recipe ids");
        SequenceEqual(new[] { 201 }, unchanged.AssemblerItemIds!, "failed builder enum conflict keeps machine ids");
    }

    private static void RuntimeIdConcurrency()
    {
        var registry = new GameEnumRegistry();
        var shared = new int[128];
        Parallel.For(0, shared.Length, index => shared[index] = registry.GetOrAssignRecipeTypeRuntimeId("shared"));
        True(shared.All(id => id == 1), "concurrent shared recipe runtime id stays stable");

        var unique = new int[128];
        Parallel.For(0, unique.Length, index => unique[index] = registry.GetOrAssignItemTypeRuntimeId("item-" + index));
        Equal(unique.Length, unique.Distinct().Count(), "concurrent item runtime ids are unique");
        Equal(1, unique.Min(), "concurrent item runtime ids start at one");
        Equal(unique.Length, unique.Max(), "concurrent item runtime ids stay contiguous");
    }

    private static void MatcherRangeAndSlotIntegrity()
    {
        var version = Production.Version;
        Throws<ArgumentOutOfRangeException>(
            () => DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher(ERecipeType.None, _ => true),
            "None machine type is rejected");
        Throws<ArgumentOutOfRangeException>(
            () => DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)(-1), _ => true),
            "negative machine type is rejected");
        Throws<ArgumentOutOfRangeException>(
            () => DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)256, _ => true),
            "out-of-range machine type is rejected");
        Equal(version, Production.Version, "invalid matcher registrations do not invalidate the production cache");
        False(
            GameEnums.CanMachineTypeUseRecipeType((ERecipeType)256, (ERecipeType)9),
            "out-of-range machine type never matches a wrapped slot");
        False(
            GameEnums.CanMachineTypeUseRecipeType((ERecipeType)(-1), (ERecipeType)9),
            "negative machine type never matches a wrapped slot");
        False(
            GameEnums.CanMachineTypeUseRecipeType(ERecipeType.None, (ERecipeType)9),
            "invalid registrations do not populate the None slot");

        using (DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)12, type => (int)type == 9))
        {
            Equal(version + 1, Production.Version, "valid matcher registration invalidates the production cache");
            True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9), "valid matcher accepts its recipe type");
            False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)256, (ERecipeType)9), "out-of-range machine type does not reuse a valid slot");
            var afterValid = Production.Version;
            Throws<ArgumentOutOfRangeException>(
                () => DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)256, _ => true),
                "out-of-range machine type is rejected after a valid registration");
            Equal(afterValid, Production.Version, "failed matcher registration leaves the production version unchanged");
            True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9), "valid matcher remains after a failed registration");
            False(GameEnums.CanMachineTypeUseRecipeType(ERecipeType.None, (ERecipeType)9), "failed 256 registration does not wrap into the None slot");
        }

        using (DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)255, type => (int)type == 10))
        {
            True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)255, (ERecipeType)10), "maximum byte machine type works");
            False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)255, (ERecipeType)9), "maximum byte machine type stays scoped to its matcher");
        }
    }

    private static void BuilderDeferredOrderingAndReplacement()
    {
        var first = new RecipeProto { ID = 32 };
        var second = new RecipeProto { ID = 31 };
        LDB.recipes.dataArray = new[] { first, second };

        new RecipeProtoBuilder("owner", "first", first).RecipeType("forge", "Forge", 2305);
        new RecipeProtoBuilder("owner", "second", second)
            .RecipeType("forge", "Forge", 2305)
            .RecipeType("forge", "Forge", 2306);
        ProtoBuilderResolutionRuntime.ResolvePendingReferences();

        var types = GameEnums.GetRecipeTypes();
        var forge = types.Single(type => type.Id == "owner:forge");
        Equal("owner", forge.OwnerModGuid, "deferred builder recipe type keeps the owner");
        Equal("Forge", forge.DisplayName, "deferred builder recipe type keeps the display name");
        SequenceEqual(new[] { 31, 32 }, forge.RecipeIds!.OrderBy(id => id), "deferred builders merge recipe ids out of registration order");
        SequenceEqual(new[] { 2305, 2306 }, forge.AssemblerItemIds!.OrderBy(id => id), "deferred builders merge machine ids");

        DspCore.Bind("owner", ModKind.Standard).RegisterRecipeType("forge", "Replacement", options =>
        {
            options.RecipeIds = [32];
            options.AssemblerItemIds = [2303];
        });
        ProtoBuilderResolutionRuntime.ResolvePendingReferences();
        Throws<ArgumentException>(() => DspCore.Bind("peer", ModKind.Standard).RegisterRecipeType("owner:forge", "Hijack", options =>
        {
            options.RecipeIds = [31];
            options.AssemblerItemIds = [2306];
        }), "different owner cannot reclaim a replaced type");
        ProtoBuilderResolutionRuntime.ResolvePendingReferences();
        var replaced = GameEnums.GetRecipeTypes().Single(type => type.Id == "owner:forge");
        Equal("Replacement", replaced.DisplayName, "direct declaration replaces the deferred type");
        SequenceEqual(new[] { 32 }, replaced.RecipeIds!, "direct declaration replaces deferred recipe ids");
        SequenceEqual(new[] { 2303 }, replaced.AssemblerItemIds!, "direct declaration replaces deferred machine ids");
        Equal("owner", replaced.OwnerModGuid, "failed takeover leaves replacement with the author");
        SequenceEqual(new[] { 31, 32 }, forge.RecipeIds!.OrderBy(id => id), "old snapshot still lists original recipes");
        SequenceEqual(new[] { 2305, 2306 }, forge.AssemblerItemIds!.OrderBy(id => id), "old snapshot stays isolated from new machines");
    }

    private static void True(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void False(bool value, string message)
    {
        True(!value, message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
        }
    }

    private static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
    {
        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidOperationException($"{message}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]");
        }
    }

    private static void Throws<TException>(Action action, string message) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
        }

        throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, no exception thrown");
    }
}
