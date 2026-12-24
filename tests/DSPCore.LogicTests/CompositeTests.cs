using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void CompositeTests()
    {
        LDB.items.dataArray = [
            ProductionMachine(101, ERecipeType.Assemble),
            ProductionMachine(112, (ERecipeType)12)
        ];
        LDB.recipes.dataArray = [
            ProductionRecipe(1, ERecipeType.Assemble),
            ProductionRecipe(2, ERecipeType.Assemble),
            ProductionRecipe(3, ERecipeType.Assemble),
            ProductionRecipe(4, ERecipeType.Assemble)
        ];

        var mod = DspCore.Bind("mod.example", ModKind.Standard);
        mod.RegisterRecipeType("example.type-9", "Type 9", options =>
        {
            options.RecipeIds = [1];
            options.AssemblerItemIds = [999];
            options.CustomEnumValue = 9;
        });
        mod.RegisterRecipeType("example.type-10", "Type 10", options =>
        {
            options.CustomEnumValue = 10;
            options.RecipeIds = [2];
        });
        var legacy = new RecipeTypeDescriptor("example.legacy", "mod.example", "Legacy", new[] { 4 }, null);
        Equal<int?>(null, legacy.CustomEnumValue, "legacy descriptor keeps optional custom enum value unset");
        DspCore.GameEnums.Register(legacy);
        mod.RegisterRecipeType("example.type-11", "Type 11", options =>
        {
            options.RecipeIds = [99];
            options.CustomEnumValue = 11;
        });
        Equal<int?>(11, GameEnums.GetRecipeTypes().Single(type => type.Id == "mod.example:example.type-11").CustomEnumValue, "bound entry forwards custom enum value");

        RejectRange(() => mod.RegisterRecipeType("bad.a", "Bad", options => options.CustomEnumValue = 8));
        RejectRange(() => mod.RegisterRecipeType("bad.b", "Bad", options => options.CustomEnumValue = 15));
        RejectRange(() => mod.RegisterRecipeType("bad.c", "Bad", options => options.CustomEnumValue = 256));
        RejectRange(() => new RecipeTypeDescriptor("bad.d", "mod.example", "Bad", new[] { 1 }, null, 15));

        RecipeTypeRuntime.Apply();
        var once = LDB.recipes.dataArray.Select(r => r.Type).ToArray();
        RecipeTypeRuntime.Apply();
        SequenceEqual(once, LDB.recipes.dataArray.Select(r => r.Type), "repeated projection preserves custom and vanilla routing");
        Equal((ERecipeType)9, LDB.recipes.Select(1)!.Type, "custom enum value 9 projected");
        Equal((ERecipeType)10, LDB.recipes.Select(2)!.Type, "custom enum value 10 projected");
        Equal((ERecipeType)GameEnums.CustomRecipeTypeValue, LDB.recipes.Select(4)!.Type, "omitted custom enum value keeps reserved 20");
        Equal(ERecipeType.Assemble, LDB.recipes.Select(3)!.Type, "vanilla recipe type preserved");

        False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, ERecipeType.Assemble), "matcher absent rejects different recipe type");
        True(GameEnums.CanMachineTypeUseRecipeType(ERecipeType.Assemble, ERecipeType.Assemble), "exact machine type matches recipe type");

        var factory = CreateFactory(planetId: 41, entityId: 5, protoId: 112, modelIndex: 0);
        GameMain.localPlanet = factory.planet;
        False(RecipeTypeRuntime.CanAssemblerUseRecipe(5, 1, factory), "restricted custom type rejects unlisted machine before matcher");
        var version = Production.Version;
        using (var first = DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher(
            (ERecipeType)12,
            type => type == ERecipeType.Assemble || (int)type == 9 || (int)type == 10))
        {
            True(Production.Version > version, "matcher registration invalidates production cache");
            True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, ERecipeType.Assemble), "matcher accepts vanilla Assemble");
            True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9), "matcher accepts custom 9");
            True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)10), "matcher accepts custom 10");
            False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)11), "matcher rejects unlisted custom type");
            True(RecipeTypeRuntime.CanAssemblerUseRecipe(5, 1, factory), "matcher allows machine type for restricted custom recipe");

            var factorySystem = new FactorySystem { factory = factory, assemblerPool = new AssemblerComponent[2] };
            factorySystem.assemblerPool[1] = new AssemblerComponent { id = 1, entityId = 5 };
            RecipeTypeRuntime.SetCurrentAssembler(new UIAssemblerWindow { assemblerId = 1, factory = factory, factorySystem = factorySystem });
            True(RecipeTypeRuntime.CanCurrentAssemblerUseRecipe(2), "composite accepts distinct recipe without list");
            True(RecipeTypeRuntime.CanCurrentAssemblerUseRecipe(1), "current assembler context honors matcher");
            RecipeTypeRuntime.ClearCurrentAssembler();

            var processes = Production.GetProcesses();
            var type9 = processes.Single(process => process.Category == "mod.example:example.type-9");
            SequenceEqual(new[] { 112 }, type9.MachineItemIds, "matcher adds type 12 machine to restricted custom process");
            True(Production.EvaluateSafe(type9, 112, default).IsAvailable, "matcher-added custom machine evaluates");
            SequenceEqual(new[] { 112 }, processes.Single(p => p.Category == "mod.example:example.type-10").MachineItemIds, "distinct recipe type does not leak to vanilla assembler");
            var vanilla = processes.Single(process => process.Category == ERecipeType.Assemble.ToString());
            SequenceEqual(new[] { 101, 112 }, vanilla.MachineItemIds, "matcher adds machine to vanilla Assemble process");
            True(Production.EvaluateSafe(vanilla, 112, default).IsAvailable, "matcher-added vanilla machine evaluates");

            var second = DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)12, type => (int)type == 9);
            var replacementVersion = Production.Version;
            first.Dispose();
            True(Production.Version > replacementVersion, "disposing the first matcher invalidates its cached matches");
            True(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9), "replacement matcher remains active");
            False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)10), "only the remaining matcher contributes");
            first.Dispose();
            True(RecipeTypeRuntime.CanAssemblerUseRecipe(5, 1, factory), "replaying old disposal preserves the remaining matcher");
            second.Dispose();
            True(Production.Version > replacementVersion, "disposing active matcher invalidates production cache");
            False(GameEnums.CanMachineTypeUseRecipeType((ERecipeType)12, (ERecipeType)9), "disposed matcher is removed");
        }
        False(RecipeTypeRuntime.CanAssemblerUseRecipe(5, 2, factory), "a disposed matcher cannot leak to another recipe");
        False(RecipeTypeRuntime.CanAssemblerUseRecipe(5, 1, factory), "restricted custom type rejects again after matcher disposal");
        SequenceEqual(new[] { 101 }, Production.GetProcesses()
            .Single(process => process.Category == ERecipeType.Assemble.ToString()).MachineItemIds,
            "vanilla process drops matcher machine after disposal");

        RejectRange(() => DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher(ERecipeType.None, _ => true));
        RejectNull(() => DspCore.Bind("mod.matcher", ModKind.Standard).RegisterRecipeTypeMatcher((ERecipeType)12, null!));

        static void RejectRange(Action action)
        {
            try { action(); }
            catch (ArgumentOutOfRangeException) { return; }
            throw new InvalidOperationException("Invalid custom enum value or machine type was accepted.");
        }

        static void RejectNull(Action action)
        {
            try { action(); }
            catch (ArgumentNullException) { return; }
            throw new InvalidOperationException("Null matcher was accepted.");
        }
    }
}
