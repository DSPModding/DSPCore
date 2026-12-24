using System;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ContentFileTests()
    {
        var mod = DspCore.Bind("file", ModKind.Standard);
        LDB.items.dataArray = [new ItemProto { ID = Vanilla.Item.铁块, GridIndex = 1101, Name = "Iron" }, new ItemProto { ID = 6001 }];
        LDB.techs.dataArray = [new TechProto { ID = 1001 }];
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
        Reject<InvalidDataException>(() => mod.ImportContent(json.Replace("9102", "0").Replace("press.png", "")));
        const string hidden = """
        {"schemaVersion":1,"format":"dspcore-content",
         "tabs":[{"slot":3,"id":"parts","title":"Parts"}],
         "items":[{"id":8101,"key":"file-part","type":2,"stackSize":9,"gridIndex":0,"iconTag":"fp1","iconPath":"part.png"}]}
        """;
        Reject<InvalidDataException>(() => mod.ImportContent(hidden.Replace("fp1", "invalid!")));
        Reject<InvalidDataException>(() => mod.ImportContent(hidden.Replace("part.png", " ")));
        Reject<InvalidDataException>(() => mod.ImportContent(hidden.Replace("\"stackSize\":9", "\"stackSize\":0")));
        Reject<InvalidDataException>(() => mod.ImportContent(hidden.Replace("\"type\":2", "\"type\":0")));
        var root = Path.Combine(Path.GetTempPath(), "dspcore-content-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            mod.Assets(root);
            Reject<FileNotFoundException>(() => mod.ImportContentFile("content.json"));
            var path = Path.Combine(root, "content.json");
            File.WriteAllText(path, hidden.Replace("gridIndex\":0", "gridIndex\":1101").Replace("fp1", ""));
            Reject<InvalidDataException>(() => mod.ImportContentFile("content.json"));
            False(TabSlot.TryGet("file:parts", out _), "invalid file declarations register no tab");
            File.WriteAllText(path, hidden, new System.Text.UTF8Encoding(true));
            mod.ImportContentFile("content.json");
        }
        finally { Directory.Delete(root, recursive: true); }

        const string resource = "Fixture.EmbeddedContent.json";
        var bound = new ModContext("file.bound", ModKind.Standard, AppContext.BaseDirectory, typeof(Program).Assembly, null);
        var external = new ModContext("file.external", ModKind.Standard, AppContext.BaseDirectory, typeof(string).Assembly, null);
        Reject<FileNotFoundException>(() => bound.ImportEmbeddedContent(resource, typeof(string).Assembly));
        Reject<FileNotFoundException>(() => external.ImportEmbeddedContent(resource));
        var companion = new ModContext("file.companion", ModKind.Standard, AppContext.BaseDirectory, typeof(string).Assembly, null);
        companion.UseResourceAssembly(typeof(Program).Assembly).ImportEmbeddedContent(resource);
        Reject<FileNotFoundException>(() => external.ImportEmbeddedContent(resource));
        bound.ImportEmbeddedContent(resource);
        external.ImportEmbeddedContent(resource, typeof(Program).Assembly);
        False(TabSlot.TryGet("line", out _), "invalid input left no tab");
        DspCore.Bind("other", ModKind.Standard).RegisterTab("line", "Other");
        mod.ImportContent(json);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        Equal(1101, LDB.items.Select(1101)!.GridIndex, "existing content waits for updates");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        True(TabSlot.TryGet("file:line", out var tab), "owner-specific tab");
        var embedded = LDB.items.dataArray.Where(i => i.Name == "embedded-part").ToArray();
        Equal(3, embedded.Length, "plugin, companion and explicit assemblies supply content");
        Equal(3, embedded.Select(i => i.ID).Distinct().Count(), "three mods may import the same local key");
        True(embedded.All(i => i.GridIndex == 0 && i.StackSize == 17 && i.IconTag == "" && i.IconPath == ""),
            "embedded hidden items omit icon and tag safely");
        var part = LDB.items.dataArray.Single(i => i.Name == "file-part");
        Equal(0, part.GridIndex, "file item remains hidden with an explicit icon");
        Equal("fp1", part.IconTag, "file item keeps its optional tag");
        True(Icons.GetAll().Any(i => i.OwnerModGuid == "file" && i.TargetKind == ProtoKind.Item &&
            i.ResolveTargetProtoId() == part.ID && i.VirtualPath == "part.png"), "file icon targets the allocated ID");
        var machine = LDB.items.dataArray.Single(i => i.Name == "press");
        Equal(tab.Value * 1000 + 101, LDB.items.Select(1101)!.GridIndex, "existing item moves to resolved slot");
        Equal(tab.Value * 1000 + 102, machine.GridIndex, "editor slot is not a runtime slot");
        True(mod.GetData(CoreDataPhase.DataFinalFixes).TryGetRecipe("press", out _), "staged recipe visible to later callbacks");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        var recipe = LDB.recipes.dataArray.Single();
        Equal(machine.ID, recipe.Results.Single(), "stable product reference");
        Equal(120, recipe.TimeSpend, "file recipe ticks");
        var tech = LDB.techs.dataArray.Single(t => t.ID != 1001);
        Equal(recipe.ID, tech.UnlockRecipes.Single(), "stable unlock reference");
        Equal(Vanilla.Tech.电磁学, tech.PreTechs.Single(), "vanilla prerequisite");
        Equal(Vanilla.Item.电磁矩阵, tech.Items.Single(), "vanilla research cost");
        Equal(1, Vanilla.Recipe.铁块, "recipe and item ids are independent");
    }
}
