using System;
using System.Linq;
using DSPCore;

namespace DSPCore.LogicTests;

internal static class BuilderPhaseAuthoringTests
{
    internal static void Run()
    {
        const string owner = "builder.phase";
        var mod = DspCore.Bind(owner, ModKind.Standard, AppContext.BaseDirectory, typeof(string).Assembly);
        var other = DspCore.Bind("builder.other", ModKind.Standard);
        var data = mod.TestPhase();
        var updates = other.TestPhase(CoreDataPhase.DataUpdates);
        var item = data.CreateItem("part").IconFromEmbedded("part.png");
        var recipe = data.CreateRecipe("part").IconFromEmbedded("part.png");
        var tech = data.CreateTech("part").IconFromEmbedded("part.png");
        foreach (var kind in new[] { "item", "recipe", "tech" })
            Check(DspCore.Icons.TryGet($"{owner}.icon.{kind}.part", out var icon) &&
                icon.AssetPath == IconAssetPaths.Embedded(mod.Assembly, "part.png"), kind + " uses bound assembly");
        recipe.Icon("recipe.png");
        Check(DspCore.Icons.TryGet(owner + ".icon.recipe.part", out var packed) &&
            packed.AssetPath == mod.Resources.ResolvePath("recipe.png"), "pack resolves recipe path");
        recipe.TimeSeconds(0.125).ShowAsExplicit(false).Handcraft().Productive(false);
        Check(recipe.Proto.TimeSpend == 8 && !recipe.Proto.Explicit && recipe.Proto.Handcraft && recipe.Proto.NonProductive, "recipe flags and ticks");
        foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.MaxValue, 0, -1 })
        {
            try { recipe.TimeSeconds(invalid); throw new InvalidOperationException("accepted invalid time"); }
            catch (ArgumentOutOfRangeException) { Check(recipe.Proto.TimeSpend == 8, "invalid time preserves ticks"); }
        }
        Check(recipe.TimeSeconds(0.001).ShowAsExplicit().Proto.TimeSpend == 1 && recipe.Proto.Explicit, "sub-tick minimum");
        var before = updates.Items;
        recipe.RecipeType("phase.machines", "Machines", "machine", "builder.other:machine");
        var local = data.CreateItem("machine");
        var remote = other.TestPhase().CreateItem("machine").IconFromEmbedded("part.png");
        Check(DspCore.Icons.TryGet("builder.other.icon.item.machine", out var otherIcon) &&
            otherIcon.AssetPath == IconAssetPaths.Embedded(other.Assembly, "part.png"), "second assembly is independent");
        Check(!before.Contains(local.Proto) && data.Items.Contains(remote.Proto) && updates.Items.Contains(remote.Proto) &&
            updates.Items.Contains(item.Proto) && updates.Recipes.Contains(recipe.Proto) && updates.Techs.Contains(tech.Proto), "phase snapshots");
        var later = other.TestPhase(CoreDataPhase.DataFinalFixes);
        Check(later.Items.Count(x => x == local.Proto) == 1 && later.Items.Count(x => x == remote.Proto) == 1,
            "same local key from two owners remains distinct in final fixes");
        var foreign = data.CreateRecipe("foreign").RecipeType("builder.other:phase.external");
        other.RegisterRecipeType("phase.external", "External", options =>
        {
            options.RecipeIds = [11];
            options.AssemblerItemIds = [2305];
            options.CustomEnumValue = 41;
        });
        data.CreateRecipe("broken").RecipeType("phase.broken", "Broken", "machine", "missing");
        data.CreateRecipe("unknown").RecipeType("phase.unknown");
        ProtoBuilderResolutionRuntime.ResolvePendingReferences();
        var types = GameEnums.GetRecipeTypes().ToDictionary(type => type.Id);
        var external = types["builder.other:phase.external"];
        Check(external.OwnerModGuid == other.Guid && external.DisplayName == "External" && external.CustomEnumValue == 41 &&
            external.AssemblerItemIds!.Single() == 2305 && external.RecipeIds!.Contains(11) && external.RecipeIds!.Contains(foreign.Id), "existing type preserved");
        var machines = types["builder.phase:phase.machines"].AssemblerItemIds!;
        Check(machines.Count == 2 && machines.Contains(local.Id) && machines.Contains(remote.Id), "forward machine keys");
        Check(!types.ContainsKey("builder.phase:phase.broken") && !types.ContainsKey("builder.phase:phase.unknown"), "missing references never register partial types");

        var issues = DspCore.Diagnostics.GetIssues();
        Check(issues.Count(issue => issue.Code == "builder.recipe.machine.missing" && issue.Subject == owner + ":broken") == 1 &&
            issues.Count(issue => issue.Code == "builder.recipe.type.missing" && issue.Subject == owner + ":unknown") == 1, "missing references diagnosed");

        item.BuildBar(2, 1, 1).BuildBar(2, 1, 1).BuildBar(0, 1, 1);
        local.BuildBar(2, 1, 1);
        var pending = new ItemProto();
        new ItemProtoBuilder(owner, "later", pending).BuildBar(2, 1, 1).BuildBar(0, 1, 1).BuildBar(2, 1, 2);
        pending.ID = remote.Id;
        var slot = new BuildBarSlot(2, 1, 1);
        for (int read = 0; read < 2; read++)
        {
            var bar = DspCore.BuildBar.GetAll();
            Check(bar[slot] == item.Id, "deferred conflict preserves first item");
            Check(bar[new BuildBarSlot(2, 1, 2)] == remote.Id, "failed slot does not discard valid deferred binding");
        }
        var warnings = DspCore.Diagnostics.GetIssues().Where(issue => issue.OwnerModGuid == owner && issue.Code == "builder.buildbar.failed").ToArray();
        Check(warnings.Length == 4 && warnings.Count(issue => issue.Message.Contains("Invalid")) == 2 &&
            warnings.Any(issue => issue.Subject == owner + ":later" && issue.Message.Contains("Occupied")), "one diagnostic per failure");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
