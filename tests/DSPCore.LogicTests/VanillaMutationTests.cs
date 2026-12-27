using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void VanillaMutationTests()
    {
        ExpectMutationConflict<ItemProto>(ProtoKind.Item, 1001, "GridIndex",
            item => item.GridIndex = 1102, item => item.GridIndex = 1103, data => data.GetItem(1001)!);
        ExpectMutationConflict<ItemProto>(ProtoKind.Item, 1001, "StackSize",
            item => item.StackSize = 5, item => item.StackSize = 6, data => data.GetItem(1001)!);
        ExpectMutationConflict<ItemProto>(ProtoKind.Item, 1001, "Type",
            item => item.Type = EItemType.Production, item => item.Type = EItemType.Defense, data => data.GetItem(1001)!);
        ExpectMutationConflict<ItemProto>(ProtoKind.Item, 1001, "FuelType",
            item => item.FuelType = 1, item => item.FuelType = 2, data => data.GetItem(1001)!);
        ExpectMutationConflict<ItemProto>(ProtoKind.Item, 1001, "HeatValue",
            item => item.HeatValue = 10L, item => item.HeatValue = 20L, data => data.GetItem(1001)!);
        ExpectMutationConflict<ItemProto>(ProtoKind.Item, 1001, "SubID",
            item => item.SubID = 2, item => item.SubID = 3, data => data.GetItem(1001)!);
        ExpectMutationConflict<ItemProto>(ProtoKind.Item, 1001, "BuildIndex",
            item => item.BuildIndex = 10, item => item.BuildIndex = 11, data => data.GetItem(1001)!);
        ExpectMutationConflict<ItemProto>(ProtoKind.Item, 1001, "MainCraft",
            item => item.maincraft = new RecipeProto { ID = 2002 },
            item => item.maincraft = new RecipeProto { ID = 2003 },
            data => data.GetItem(1001)!);

        ExpectMutationConflict<RecipeProto>(ProtoKind.Recipe, 2001, "GridIndex",
            recipe => recipe.GridIndex = 2102, recipe => recipe.GridIndex = 2103, data => data.GetRecipe(2001)!);
        ExpectMutationConflict<RecipeProto>(ProtoKind.Recipe, 2001, "Type",
            recipe => recipe.Type = ERecipeType.Assemble, recipe => recipe.Type = ERecipeType.Chemical, data => data.GetRecipe(2001)!);
        ExpectMutationConflict<RecipeProto>(ProtoKind.Recipe, 2001, "TimeSpend",
            recipe => recipe.TimeSpend = 120, recipe => recipe.TimeSpend = 180, data => data.GetRecipe(2001)!);
        ExpectMutationConflict<RecipeProto>(ProtoKind.Recipe, 2001, "Items",
            recipe => recipe.Items = new[] { 1001, 1002 }, recipe => recipe.Items = new[] { 1001, 1003 }, data => data.GetRecipe(2001)!);
        ExpectMutationConflict<RecipeProto>(ProtoKind.Recipe, 2001, "ItemCounts",
            recipe => recipe.ItemCounts = new[] { 2 }, recipe => recipe.ItemCounts = new[] { 3 }, data => data.GetRecipe(2001)!);
        ExpectMutationConflict<RecipeProto>(ProtoKind.Recipe, 2001, "Results",
            recipe => recipe.Results = new[] { 1004 }, recipe => recipe.Results = new[] { 1005 }, data => data.GetRecipe(2001)!);
        ExpectMutationConflict<RecipeProto>(ProtoKind.Recipe, 2001, "ResultCounts",
            recipe => recipe.ResultCounts = new[] { 2 }, recipe => recipe.ResultCounts = new[] { 4 }, data => data.GetRecipe(2001)!);
        ExpectMutationConflict<RecipeProto>(ProtoKind.Recipe, 2001, "Explicit",
            recipe => recipe.Explicit = false, recipe => recipe.Explicit = true, data => data.GetRecipe(2001)!);
        ExpectMutationConflict<RecipeProto>(ProtoKind.Recipe, 2001, "Handcraft",
            recipe => recipe.Handcraft = false, recipe => recipe.Handcraft = true, data => data.GetRecipe(2001)!);

        ExpectMutationConflict<TechProto>(ProtoKind.Tech, 3001, "PreTechs",
            tech => tech.PreTechs = new[] { 3002 }, tech => tech.PreTechs = new[] { 3003 }, data => data.GetTech(3001)!);
        ExpectMutationConflict<TechProto>(ProtoKind.Tech, 3001, "Items",
            tech => tech.Items = new[] { 6001, 6002 }, tech => tech.Items = new[] { 6001, 6003 }, data => data.GetTech(3001)!);
        ExpectMutationConflict<TechProto>(ProtoKind.Tech, 3001, "ItemPoints",
            tech => tech.ItemPoints = new[] { 2 }, tech => tech.ItemPoints = new[] { 3 }, data => data.GetTech(3001)!);
        ExpectMutationConflict<TechProto>(ProtoKind.Tech, 3001, "HashNeeded",
            tech => tech.HashNeeded = 20L, tech => tech.HashNeeded = 30L, data => data.GetTech(3001)!);
        ExpectMutationConflict<TechProto>(ProtoKind.Tech, 3001, "UnlockRecipes",
            tech => tech.UnlockRecipes = new[] { 2001 }, tech => tech.UnlockRecipes = new[] { 2002 }, data => data.GetTech(3001)!);
        ExpectMutationConflict<TechProto>(ProtoKind.Tech, 3001, "Position",
            tech => tech.Position = new UnityEngine.Vector2(3f, 4f),
            tech => tech.Position = new UnityEngine.Vector2(5f, 6f),
            data => data.GetTech(3001)!);
        ExpectMutationConflict<TechProto>(ProtoKind.Tech, 3001, "IsHiddenTech",
            tech => tech.IsHiddenTech = true, tech => tech.IsHiddenTech = false, data => data.GetTech(3001)!);

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.maincraft = new RecipeProto { ID = 2002 });
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1001)!.maincraft = new RecipeProto { ID = 2002 });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(0, Diagnostics.GetVanillaMutationConflicts().Count, "same maincraft recipe ID is not a mutation");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 5);
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 6);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(0, Diagnostics.GetVanillaMutationConflicts().Count, "same mod writes are not conflicts");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 5);
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1001)!.GridIndex = 1199);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(0, Diagnostics.GetVanillaMutationConflicts().Count, "different fields are not conflicts");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 5);
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1001)!.StackSize = 5);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(0, Diagnostics.GetVanillaMutationConflicts().Count, "second mod writing the same value is not a mutation");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.Description = "a");
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1001)!.Description = "b");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(0, Diagnostics.GetVanillaMutationConflicts().Count, "untracked fields are not audited");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.Data("mod.new", data => data.RegisterItem(new ItemProto { ID = 1500, Name = "new-item" }));
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1500)!.StackSize = 5);
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1500)!.StackSize = 6);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(0, Diagnostics.GetVanillaMutationConflicts().Count, "newly registered protos are not vanilla");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.Data("mod.a", data => data.GetItem(1001)!.StackSize = 5);
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1001)!.StackSize = 6);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(1, Diagnostics.GetVanillaMutationConflicts().Count, "Data writes remain visible during Updates");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 5);
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1001)!.StackSize = 6, new[] { "mod.a" });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(1, Diagnostics.GetVanillaMutationConflicts().Count, "direct ordering does not waive conflicts");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 5);
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => { }, new[] { "mod.a" });
        DspCore.ProtoRegistration.DataUpdates("mod.c", data => data.GetItem(1001)!.StackSize = 6, new[] { "mod.b" });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(1, Diagnostics.GetVanillaMutationConflicts().Count, "transitive ordering does not waive conflicts");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 5);
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1001)!.StackSize = 6);
        DspCore.ProtoRegistration.DataUpdates("mod.c", data => data.GetItem(1001)!.StackSize = 7);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        var threeWay = Diagnostics.GetVanillaMutationConflicts();
        False(ConflictAlertRuntime.CheckEntry(), "confirmed competing writes block game entry");
        Equal(3, threeWay.Count, "each later writer conflicts with every incompatible prior writer");
        True(threeWay.Any(conflict => conflict.FirstModGuid == "mod.a" && conflict.SecondModGuid == "mod.b"), "a conflicts with b");
        True(threeWay.Any(conflict => conflict.FirstModGuid == "mod.a" && conflict.SecondModGuid == "mod.c"), "a conflicts with c");
        True(threeWay.Any(conflict => conflict.FirstModGuid == "mod.b" && conflict.SecondModGuid == "mod.c"), "b conflicts with c");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 5);
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1001)!.StackSize = 6);
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 7);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(1, Diagnostics.GetVanillaMutationConflicts().Count, "reversed writer pair is reported once");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize = 5);
        DspCore.ProtoRegistration.DataFinalFixes("mod.b", data => data.GetItem(1001)!.StackSize = 6);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        var crossPhase = Diagnostics.GetVanillaMutationConflicts();
        Equal(1, crossPhase.Count, "cross-phase mutation conflicts");
        Equal(CoreDataPhase.DataUpdates, crossPhase[0].FirstPhase, "first writer phase");
        Equal(CoreDataPhase.DataFinalFixes, crossPhase[0].SecondPhase, "second writer phase");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data =>
        {
            data.GetItem(1001)!.GridIndex = 1102;
            data.GetRecipe(2001)!.GridIndex = 2102;
        });
        DspCore.ProtoRegistration.DataUpdates("mod.b", data =>
        {
            data.GetItem(1001)!.GridIndex = 1103;
            data.GetRecipe(2001)!.GridIndex = 2103;
        });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        var mixedKinds = Diagnostics.GetVanillaMutationConflicts();
        Equal(2, mixedKinds.Count, "item and recipe mutations are tracked separately");
        True(mixedKinds.Any(conflict => conflict.ProtoKind == ProtoKind.Item && conflict.FieldName == "GridIndex"), "item grid conflict");
        True(mixedKinds.Any(conflict => conflict.ProtoKind == ProtoKind.Recipe && conflict.FieldName == "GridIndex"), "recipe grid conflict");

        ResetVanillaMutationScenario();
        True(ConflictAlertRuntime.CheckEntry(), "previous conflicts cannot block a clean profile");
        var supplier = DspCore.Bind("mod.supplier", ModKind.Standard);
        var balance = DspCore.Bind("mod.balance", ModKind.Standard);
        supplier.ModifyProtos(data => data.GetRecipe(2001)!.ItemCounts[0] = 2);
        balance.FinalizeProtos(data => data.GetRecipe(2001)!.ItemCounts[0] = 3);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        True(ConflictAlertRuntime.CheckEntry(), "one in-place writer is allowed");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        var inPlace = Diagnostics.GetVanillaMutationConflicts().Single();
        Equal("ItemCounts", inPlace.FieldName, "array identity alone cannot hide a changed ingredient count");
        Equal("mod.supplier", inPlace.FirstModGuid, "first array writer retained across phases");
        Equal("mod.balance", inPlace.SecondModGuid, "final fixes writer identified");
        Equal(CoreDataPhase.DataFinalFixes, inPlace.SecondPhase, "conflict records actual phase");
        False(ConflictAlertRuntime.CheckEntry(), "in-place conflict blocks entry");

        ResetVanillaMutationScenario();
        DspCore.Diagnostics.DeclareDomainCompatibleWith("MOD.B", ExclusiveDomains.TechTreeOverhaul, "mod.a");
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize++);
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => data.GetItem(1001)!.StackSize++);
        DspCore.ProtoRegistration.DataFinalFixes("mod.c", data => data.GetItem(1001)!.StackSize++, after: ["mod.a", "mod.b"]);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        Equal(3, Diagnostics.GetVanillaMutationConflicts().Count, "unrelated domain compatibility cannot waive field conflicts");

        ResetVanillaMutationScenario();
        LDB.techs.dataArray[0].UnlockRecipes = [2001];
        foreach (string owner in new[] { "mod.a", "mod.b" })
            DspCore.ProtoRegistration.DataUpdates(owner, data =>
            {
                data.GetRecipe(2001)!.Items[0]++;
                data.GetTech(3001)!.UnlockRecipes[0]++;
            });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        Equal(2, Diagnostics.GetIssues().Count(i => i.Code == "proto.vanilla.writeConflict" && i.Severity == DiagnosticSeverity.Error), "in-place array conflicts block entry");
        True(ErrorDiagnosticText.Build("", 1, 0).Contains("Tech 3001.UnlockRecipes"), "mutation details in error report");

        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => data.GetItem(1001)!.StackSize++);
        DspCore.ProtoRegistration.DataFinalFixes("MOD.A", data => data.GetItem(1001)!.StackSize++);
        DspCore.ProtoRegistration.DataFinalFixes("mod.b", _ => { });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        LDB.items.dataArray[0].GridIndex++;
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        Equal(0, Diagnostics.GetVanillaMutationConflicts().Count, "same mod across phases");
    }

    private static void ResetVanillaMutationScenario()
    {
        DspCore.ResetForTests();
        LDB.items.dataArray = new[]
        {
            new ItemProto
            {
                ID = 1001,
                Name = "vanilla-item",
                GridIndex = 1101,
                StackSize = 1,
                Type = EItemType.Material,
                FuelType = 0,
                HeatValue = 0L,
                SubID = 1,
                BuildIndex = 0,
                Description = string.Empty
            }
        };
        LDB.recipes.dataArray = new[]
        {
            new RecipeProto
            {
                ID = 2001,
                Name = "vanilla-recipe",
                GridIndex = 2101,
                Type = ERecipeType.Smelt,
                TimeSpend = 60,
                Items = new[] { 1001 },
                ItemCounts = new[] { 1 },
                Results = new[] { 1001 },
                ResultCounts = new[] { 1 },
                Explicit = true,
                Handcraft = true
            }
        };
        LDB.techs.dataArray = new[]
        {
            new TechProto
            {
                ID = 3001,
                Name = "vanilla-tech",
                PreTechs = Array.Empty<int>(),
                Items = new[] { 6001 },
                ItemPoints = new[] { 1 },
                HashNeeded = 10L,
                UnlockRecipes = Array.Empty<int>(),
                Position = new UnityEngine.Vector2(1f, 2f),
                IsHiddenTech = false
            }
        };
    }

    private static void ExpectMutationConflict<TProto>(
        ProtoKind kind,
        int protoId,
        string fieldName,
        Action<TProto> firstMutation,
        Action<TProto> secondMutation,
        Func<ProtoPhaseContext, TProto> find)
    {
        ResetVanillaMutationScenario();
        DspCore.ProtoRegistration.DataUpdates("mod.a", data => firstMutation(find(data)));
        DspCore.ProtoRegistration.DataUpdates("mod.b", data => secondMutation(find(data)));
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        var conflicts = Diagnostics.GetVanillaMutationConflicts();
        Equal(1, conflicts.Count, $"{kind}.{fieldName} conflict count");
        var conflict = conflicts[0];
        Equal(kind, conflict.ProtoKind, $"{kind}.{fieldName} kind");
        Equal(protoId, conflict.ProtoId, $"{kind}.{fieldName} proto id");
        Equal(fieldName, conflict.FieldName, $"{kind}.{fieldName} field");
        Equal("mod.a", conflict.FirstModGuid, $"{kind}.{fieldName} first mod");
        Equal(CoreDataPhase.DataUpdates, conflict.FirstPhase, $"{kind}.{fieldName} first phase");
        Equal("mod.b", conflict.SecondModGuid, $"{kind}.{fieldName} second mod");
        Equal(CoreDataPhase.DataUpdates, conflict.SecondPhase, $"{kind}.{fieldName} second phase");
    }
}
