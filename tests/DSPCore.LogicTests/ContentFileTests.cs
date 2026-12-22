using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ContentFileTests()
    {
        var mod = DspCore.Bind("file", ModKind.Standard);
        LDB.items.dataArray = [new ItemProto { ID = Vanilla.Item.铁块, GridIndex = 1101, Name = "Iron" }];
        const string json = """
        {"schemaVersion":1,"format":"dspcore-content",
         "tabs":[{"slot":9,"id":"line","title":"Line"}],
         "items":[{"id":1101,"gridIndex":9101},
                  {"id":8100,"key":"press","prefabPath":"Entities/Prefabs/assembler-mk-1","stackSize":50,"iconPath":"press.png","iconTag":"press","gridIndex":9102}],
         "recipes":[{"id":8200,"key":"press","type":4,"items":[1101],"itemCounts":[2],"results":[8100],"resultCounts":[1],"timeSpend":120}],
         "techs":[{"id":8300,"key":"forming","x":3,"y":4,"hashNeeded":3600,"items":[6001],"itemPoints":[10],"unlockRecipes":[8200],"preTechs":[1001]}]}
        """;
        Reject<InvalidDataException>(() => mod.ImportContent(json.Replace("[2]", "[]")));
        Reject<InvalidDataException>(() => mod.ImportContent(json.Replace("9102", "9000")));
        Reject<InvalidDataException>(() => mod.ImportContent(json.Replace("forming", "another:forming")));
        Reject<InvalidDataException>(() => mod.ImportContent(json.Replace("8300", "12000")));
        False(Tabs.TryGetSlot("line", out _), "invalid input left no tab");
        DspCore.Bind("other", ModKind.Standard).RegisterTab("line", "Other");
        mod.ImportContent(json);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        Equal(1101, LDB.items.Select(1101)!.GridIndex, "existing content waits for updates");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        True(Tabs.TryGetSlot("file:line", out var tab), "owner-specific tab");
        var machine = LDB.items.dataArray.Single(i => i.Name == "press");
        Equal(tab.Value * 1000 + 101, LDB.items.Select(1101)!.GridIndex, "existing item moves to resolved slot");
        Equal(tab.Value * 1000 + 102, machine.GridIndex, "editor slot is not a runtime slot");
        var recipe = LDB.recipes.dataArray.Single();
        Equal(machine.ID, recipe.Results.Single(), "stable product reference");
        Equal(120, recipe.TimeSpend, "file recipe ticks");
        var tech = LDB.techs.dataArray.Single();
        Equal(recipe.ID, tech.UnlockRecipes.Single(), "stable unlock reference");
        Equal(Vanilla.Tech.电磁学, tech.PreTechs.Single(), "vanilla prerequisite");
        Equal(Vanilla.Item.电磁矩阵, tech.Items.Single(), "vanilla research cost");
        Equal(1, Vanilla.Recipe.铁块, "recipe and item ids are independent");
    }
}
