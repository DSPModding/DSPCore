using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static RecipeProto ProductionRecipe(int id, ERecipeType type, bool productive = true) => new()
    {
        ID = id, Type = type, Name = "recipe." + id, IconPath = "icon." + id, TimeSpend = 120, productive = productive,
        Items = [1], ItemCounts = [2], Results = [2], ResultCounts = [1]
    };

    private static ItemProto ProductionMachine(int id, ERecipeType type, int speed = 10000) => new()
    {
        ID = id,
        prefabDesc = new PrefabDesc
        {
            isAssembler = type != ERecipeType.Research && type != ERecipeType.Fractionate,
            assemblerRecipeType = type, assemblerSpeed = speed,
            isLab = type == ERecipeType.Research, labAssembleSpeed = 20000,
            isFractionator = type == ERecipeType.Fractionate, workEnergyPerTick = 1001, idleEnergyPerTick = 10
        }
    };

    private static void ProductionRecipes()
    {
        ERecipeType[] types = [ERecipeType.Assemble, ERecipeType.Smelt, ERecipeType.Refine, ERecipeType.Chemical,
            ERecipeType.Particle, ERecipeType.Research];
        LDB.items.dataArray = types.Select((type, i) => ProductionMachine(100 + i, type, 7500))
            .Append(new ItemProto { ID = 106 }).ToArray();
        LDB.recipes.dataArray = types.Select((type, i) => ProductionRecipe(i + 1, type, i != 2)).ToArray();
        var history = GameMain.history;
        GameMain.history = null!;
        try
        {
            var all = Production.GetProcesses();
            Equal(types.Length, all.Count, "all recipe types");
            Equal(0, Production.GetProcesses(false).Count, "exclude LDB");
            var extra = new ProductionEvalContext(4, ProliferatorMode.ExtraProducts);
            for (var i = 0; i < types.Length; i++)
            {
                var process = all[i];
                Equal(100 + i, process.MachineItemIds.Single(), "typed machine");
                Equal("recipe." + (i + 1), process.DisplayNameKey, "localization key");
                Equal("icon." + (i + 1), process.IconPath, "icon path");
                False(process.Evaluate(106, extra).IsAvailable, "unmatched machine");
                var normal = process.EvaluateSafe(100 + i, default);
                var cycles = i == 5 ? 60.0 : 22.5;
                Equal(new ItemRate(1, cycles * 2), normal.Inputs.Single(), "base inputs");
                Equal(new ItemRate(2, cycles), normal.Outputs.Single(), "base outputs");
                var sprayed = process.Evaluate(100 + i, extra);
                Equal(i != 2, process.Mechanisms.HasFlag(ProductionMechanisms.ProliferatorExtra), "productive flag");
                Equal(cycles * (i == 2 ? 4 : 2), sprayed.Inputs.Single().PerMinute, "nonproductive consumes at accelerated rate");
                Equal(cycles * (i == 2 ? 2 : 1.25), sprayed.Outputs.Single().PerMinute, "nonproductive accelerates instead of yielding extra");
                Equal(2502 * 60.0, sprayed.WorkEnergyWatts, "truncate energy per tick");
                Equal(600.0, sprayed.IdleEnergyWatts, "unchanged idle");
            }
            var locked = new GameHistoryData();
            False(all[0].Evaluate(100, extra with { History = locked }).IsAvailable, "locked recipe");
            locked.recipeUnlocked.Add(1);
            True(all[0].Evaluate(100, extra with { History = locked }).IsAvailable, "unlocked recipe");
            locked.recipeUnlocked.Clear();
            False(all[0].Evaluate(100, extra with { History = locked }).IsAvailable, "same process respects a subsequent locked history");
            True(all[0].Evaluate(100, extra).IsAvailable, "a caller without history still gets an offline estimate");
            var fast = extra with { ProliferatorMode = ProliferatorMode.Accelerate, FactorySpeedMultiplier = 2 };
            Equal(90.0, all[0].Evaluate(100, fast).Outputs.Single().PerMinute, "speed multipliers");
            var saturatedNormal = all[0].Evaluate(100, new ProductionEvalContext(4, ProliferatorMode.Accelerate) { FactorySpeedMultiplier = 200000 });
            Equal(new ItemRate(1, 7200), saturatedNormal.Inputs.Single(), "saturated normal clock keeps inputs");
            Equal(new ItemRate(2, 3600), saturatedNormal.Outputs.Single(), "saturated normal clock keeps outputs");
            var saturatedExtra = all[0].Evaluate(100, extra with { FactorySpeedMultiplier = 200000 });
            Equal(new ItemRate(1, 7200), saturatedExtra.Inputs.Single(), "saturated extra clock keeps inputs");
            True(Math.Abs(saturatedExtra.Outputs.Single().PerMinute - 3600.0 * (1 + (double)int.MaxValue / 15_000_000_000.0)) < 1e-6,
                "saturated extra clock keeps outputs");
            var saturatedSpeed = all[0].Evaluate(100, new ProductionEvalContext { FactorySpeedMultiplier = 1_000_000 });
            Equal(new ItemRate(1, 7200), saturatedSpeed.Inputs.Single(), "overflowing speed multiplier keeps inputs");
            Equal(new ItemRate(2, 3600), saturatedSpeed.Outputs.Single(), "overflowing speed multiplier keeps outputs");
            False(all[0].Evaluate(100, new ProductionEvalContext { FactorySpeedMultiplier = double.NaN }).IsAvailable, "non-finite speed multiplier unavailable");

            var loop = LDB.recipes.dataArray[0];
            loop.Items = [1, 1, 3];
            loop.ItemCounts = [1, 2, 1];
            loop.Results = [1, 2, 3];
            loop.ResultCounts = [1, 4, 1];
            var updated = Production.GetProcesses()[0];
            True(updated.Mechanisms.HasFlag(ProductionMechanisms.SelfLooping), "self loop flag");
            var net = updated.Evaluate(100, default);
            Equal(new ItemRate(1, 45), net.Inputs.Single(), "merge duplicates and subtract returns");
            Equal(new ItemRate(2, 90), net.Outputs.Single(), "omit zero balance");
            Equal(22.5, all[0].Evaluate(100, default).Outputs.Single().PerMinute, "earlier snapshot remains usable");
        }
        finally { GameMain.history = history; }

        LDB.items.dataArray = [
            new ItemProto { ID = 7, prefabDesc = new PrefabDesc { isPowerExchanger = true, maxExcEnergy = 6000,
                exchangeEnergyPerTick = 100, emptyId = 1, fullId = 2 } },
            new ItemProto { ID = 8, prefabDesc = new PrefabDesc { gammaRayReceiver = true, genEnergyPerTick = 10,
                powerProductId = 2, powerProductHeat = 12000 } }
        ];
        LDB.recipes.dataArray = [ProductionRecipe(7, ERecipeType.Exchange), ProductionRecipe(8, ERecipeType.PhotonStore)];
        var power = Production.GetProcesses();
        var charge = power[0].Evaluate(7, new ProductionEvalContext(4, ProliferatorMode.Accelerate));
        Equal(120.0, charge.Outputs.Single().PerMinute, "charged batteries");
        Equal(12000.0, charge.WorkEnergyWatts, "charging power");
        Equal(60.0, power[1].Evaluate(8, default).Outputs.Single().PerMinute, "full receiver without a lens");
    }

    private static void ProductionRecipeTypes()
    {
        LDB.items.dataArray = [ProductionMachine(91, ERecipeType.Assemble), ProductionMachine(92, ERecipeType.Smelt),
            ProductionMachine(93, ERecipeType.Research)];
        LDB.recipes.dataArray = [ProductionRecipe(9, ERecipeType.Assemble), ProductionRecipe(10, ERecipeType.Assemble)];
        var owner = DspCore.Bind("owner", ModKind.Standard);
        owner.RegisterRecipeType("a", "A", o => { o.RecipeIds = [9, 10]; o.AssemblerItemIds = [92, 93, 94]; });
        owner.RegisterRecipeType("b", "B", o => { o.RecipeIds = [10]; o.AssemblerItemIds = [91]; });
        LDB.recipes.dataArray[0].SetPowerFactor(2);
        var version = Production.Version;
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(version + 1, Production.Version, "rebuild invalidates calculators");
        Equal((ERecipeType)GameEnums.CustomRecipeTypeValue, LDB.recipes.dataArray[0].Type, "projected type");
        var all = Production.GetProcesses();
        Equal("owner:a", all[0].Category, "custom type key");
        Equal(92, all[0].MachineItemIds.Single(), "allowed assemblers only");
        Equal(30.0, all[0].Evaluate(92, default).Outputs.Single().PerMinute, "custom machine speed");
        Equal((1001 + 10000) * 60.0, all[0].Evaluate(92, default).WorkEnergyWatts, "recipe power surcharge");
        SequenceEqual(new[] { 91, 92 }, all[1].MachineItemIds, "union across declarations");
        owner.RegisterRecipeType("c", "C", o => o.RecipeIds = [9]);
        SequenceEqual(new[] { 92 }, Production.GetProcesses()[0].MachineItemIds, "an empty declaration cannot grant unrelated machines access");
        LDB.items.dataArray = [ProductionMachine(101, ERecipeType.Assemble), ProductionMachine(102, ERecipeType.Smelt)];
        LDB.recipes.dataArray = [ProductionRecipe(11, ERecipeType.Assemble)];
        owner.RegisterRecipeType("d.restricted", "D1", o =>
        {
            o.RecipeIds = [11];
            o.AssemblerItemIds = [101];
            o.CustomEnumValue = 9;
        });
        owner.RegisterRecipeType("d.unrestricted", "D2", o => { o.RecipeIds = [11]; o.CustomEnumValue = 10; });
        RecipeTypeRuntime.Apply();
        Equal((ERecipeType)10, LDB.recipes.dataArray[0].Type, "last declaration projects its enum value");
        var mixed = Production.GetProcesses().Single();
        Equal("owner:d.unrestricted", mixed.Category, "last declaration names the process");
        SequenceEqual(new[] { 101 }, mixed.MachineItemIds, "restricted machine survives an unrestricted declaration");
        True(mixed.Evaluate(101, default).IsAvailable, "listed machine has a usable estimate");
        False(mixed.Evaluate(102, default).IsAvailable, "direct evaluation cannot bypass the machine list");
        var mixedFactory = CreateFactory(planetId: 43, entityId: 6, protoId: 101, modelIndex: 0);
        True(RecipeTypeRuntime.CanAssemblerUseRecipe(6, 11, mixedFactory), "runtime restriction admits the listed machine");
        var unlistedFactory = CreateFactory(planetId: 43, entityId: 6, protoId: 102, modelIndex: 0);
        False(RecipeTypeRuntime.CanAssemblerUseRecipe(6, 11, unlistedFactory), "runtime restriction rejects an unlisted machine");
    }

    private static void ProductionModifiers()
    {
        LDB.items.dataArray = [ProductionMachine(12, ERecipeType.Assemble, 10001)];
        LDB.recipes.dataArray = [ProductionRecipe(1, ERecipeType.Assemble)];
        var process = Production.GetProcesses().Single();
        var extra = new ProductionEvalContext(4, ProliferatorMode.ExtraProducts);
        var fast = extra with { ProliferatorMode = ProliferatorMode.Accelerate };
        Equal((1.0, 1.25, 2.5), extra.ApplyStandardProliferator(), "active extra table");
        Equal((2.0, 1.0, 2.5), extra.ApplyStandardProliferator(false), "forced acceleration");
        Equal((3.5, 1.0, 4.9), (fast with { ProliferatorLevel = 500 }).ApplyStandardProliferator(), "maximum level");
        Equal((1.0, 1.0, 1.0), (fast with { ProliferatorLevel = -1 }).ApplyStandardProliferator(), "negative level");
        var mod = DspCore.Bind("mod", ModKind.Standard);
        mod.RegisterProliferatorModifier("yield", (ProliferatorMetric.ExtraProduct, 4), (ProliferatorModifierKind.SetLevelBase, .5));
        mod.RegisterProliferatorModifier("speed", (ProliferatorMetric.SpeedUp, 4), (ProliferatorModifierKind.SetLevelBase, .55));
        mod.RegisterProliferatorModifier("power", (ProliferatorMetric.PowerUsage, 4), (ProliferatorModifierKind.SetLevelBase, .75));
        var version = Production.Version;
        mod.RefreshProliferators();
        Equal(version + 1, Production.Version, "table publication invalidates calculators");
        var rate = process.Evaluate(12, extra);
        True(Math.Abs(rate.Outputs.Single().PerMinute - 45.0045) < 1e-10, "live extra product clock");
        Equal(1751 * 60.0, rate.WorkEnergyWatts, "live power");
        True(Math.Abs(process.Evaluate(12, fast).Outputs.Single().PerMinute - 46.503) < 1e-10, "integer speed override");
        True(Math.Abs(rate.Inputs.Single().PerMinute - 60.006) < 1e-10, "extra yield consumes only the base ingredients");
        True(Math.Abs(process.Evaluate(12, fast).Inputs.Single().PerMinute - 93.006) < 1e-10, "acceleration consumes two ingredients for every finished item");
        Cargo.powerTableRatio[4] = 1.25;
        Equal(1.25, extra.ApplyStandardProliferator().PowerMultiplier, "public helper uses ratio table");
        Equal(1751 * 60.0, process.Evaluate(12, extra).WorkEnergyWatts, "assembler reads the integer power table");
        Cargo.incTableMilli = null!;
        Cargo.accTableMilli = [];
        Cargo.powerTableRatio = null!;
        version = Production.Version;
        mod.RefreshProliferators();
        Equal(version, Production.Version, "failed table publication");
        Equal((1.0, 1.0, 1.0), extra.ApplyStandardProliferator(), "missing arrays");
        Equal((1.0, 1.0, 1.0), fast.ApplyStandardProliferator(), "empty arrays");
    }

    private static void ProductionFractionation()
    {
        var recipe = ProductionRecipe(115, ERecipeType.Fractionate, false);
        recipe.ItemCounts = [100];
        recipe.TimeSpend = 0;
        LDB.items.dataArray = [ProductionMachine(2314, ERecipeType.Fractionate)];
        LDB.recipes.dataArray = [recipe];
        var process = Production.GetProcesses().Single();
        var plain = process.Evaluate(2314, new ProductionEvalContext());
        Equal(1800.0, plain.MaxThroughputPerMinute, "single layer belt");
        Equal(1800.0 * (double).01f, plain.Inputs.Single().PerMinute, "net input only counts successes");
        Equal(plain.Inputs.Single().PerMinute, plain.Outputs.Single().PerMinute, "one product per success");
        Equal(1001 * 60.0, plain.WorkEnergyWatts, "base fractionation power");
        foreach (var mode in Enum.GetValues<ProliferatorMode>())
        {
            var rate = process.Evaluate(2314, new ProductionEvalContext(4, mode) { BeltItemsPerMinute = 7200 });
            Equal(7200.0 * (double).01f * (mode == ProliferatorMode.None ? 1 : 2), rate.Outputs.Single().PerMinute, "points raise conversion probability");
            Equal(rate.Outputs.Single().PerMinute, rate.Inputs.Single().PerMinute, "unsuccessful items recirculate on the stacked belt");
            Equal((mode == ProliferatorMode.None ? 5505 : 13763) * 60.0, rate.WorkEnergyWatts, "stack and spray power per tick");
            Equal(600.0, rate.IdleEnergyWatts, "idle power");
        }
        Equal(0, process.Evaluate(2314, new ProductionEvalContext { BeltItemsPerMinute = 0 }).Inputs.Count, "empty belt");
        var slow = new ProductionEvalContext(1, ProliferatorMode.Accelerate) { BeltItemsPerMinute = 360 };
        Equal(360.0 * (double).01f * 1.25, process.Evaluate(2314, slow).Outputs.Single().PerMinute, "slow belt");
        var owner = DspCore.Bind("owner", ModKind.Standard);
        owner.RegisterProliferatorModifier("tower", (ProliferatorMetric.SpeedUp, 1), (ProliferatorModifierKind.SetLevelBase, .75));
        owner.RefreshProliferators();
        Equal(360.0 * (double).01f * 1.75, process.Evaluate(2314, slow).Outputs.Single().PerMinute, "tower reads refreshed speed table");
        recipe.ItemCounts = [4];
        recipe.ResultCounts = [3];
        var saturated = Production.GetProcesses().Single().Evaluate(2314, new ProductionEvalContext(4, ProliferatorMode.Accelerate) { BeltItemsPerMinute = 9000 });
        Equal(7200.0, saturated.Outputs.Single().PerMinute, "probability and vanilla belt cap");

        LDB.items.dataArray = [ProductionMachine(2314, ERecipeType.Fractionate), ProductionMachine(8123, ERecipeType.Fractionate)];
        SequenceEqual(new[] { 2314, 8123 }, Production.GetProcesses().Single().MachineItemIds, "both fractionators before exclusion");
        var vBefore = Production.Version;
        var fe = DspCore.Bind("fe", ModKind.Standard);
        using (var excluded = fe.ExcludeVanillaProductionMachine(8123, ERecipeType.Fractionate))
        {
            Equal(vBefore + 1, Production.Version, "exclusion invalidates calculators");
            SequenceEqual(new[] { 2314 }, Production.GetProcesses().Single().MachineItemIds, "excluded custom tower omitted from vanilla fractionation");
        }
        Equal(vBefore + 2, Production.Version, "disposing exclusion restores version");
        SequenceEqual(new[] { 2314, 8123 }, Production.GetProcesses().Single().MachineItemIds, "restored after dispose");
        var trimmedExclusionVersion = Production.Version;
        var paddedExclusion = DspCore.Bind(" fe ", ModKind.Standard).ExcludeVanillaProductionMachine(8123, ERecipeType.Fractionate);
        var exactExclusion = fe.ExcludeVanillaProductionMachine(8123, ERecipeType.Fractionate);
        Equal(trimmedExclusionVersion + 2, Production.Version, "padded exclusion replaces the same key");
        paddedExclusion.Dispose();
        Equal(trimmedExclusionVersion + 2, Production.Version, "disposing padded superseded exclusion keeps replacement");
        SequenceEqual(new[] { 2314 }, Production.GetProcesses().Single().MachineItemIds, "trimmed exclusion remains active");
        exactExclusion.Dispose();
        Equal(trimmedExclusionVersion + 3, Production.Version, "trimmed exclusion removal restores version");
        SequenceEqual(new[] { 2314, 8123 }, Production.GetProcesses().Single().MachineItemIds, "trimmed exclusion removal restores machine");
    }

    private static void TowerCalculatorRoutes()
    {
        var recipe = ProductionRecipe(115, ERecipeType.Fractionate, false);
        recipe.ItemCounts = [100];
        LDB.recipes.dataArray = [recipe];
        LDB.items.dataArray = [ProductionMachine(2314, ERecipeType.Fractionate), ProductionMachine(8123, ERecipeType.Fractionate)];
        var tower = DspCore.Bind("tower", ModKind.Standard);
        var calculator = DspCore.Bind("calculator", ModKind.Standard);
        var routes = new List<(int Machine, double Rate)>();
        calculator.OnProtosLoaded(_ =>
        {
            foreach (var process in Production.GetProcesses())
            foreach (var machine in process.MachineItemIds)
            {
                var result = process.EvaluateSafe(machine, new ProductionEvalContext());
                if (!result.IsAvailable) continue;
                foreach (var output in result.Outputs)
                    if (output.ItemId == 2 && output.PerMinute > 0) routes.Add((machine, output.PerMinute));
            }
        });
        var custom = new TestProductionProcess(tower, "cultivation", [
            ProductionParameterSpec.CreateIntRange("stages", "Stages", (1, 4), 2),
            ProductionParameterSpec.CreateIntRange("yield", "Yield", (1, 100), 36)], 8123);
        using (tower.ExcludeVanillaProductionMachine(8123, ERecipeType.Fractionate))
        using (tower.RegisterProductionProcess(custom))
        {
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.PostLoad);
            Equal(2, routes.Count, "no duplicate LDB route for the custom tower");
            Equal(72.0, routes.Single(r => r.Machine == 8123).Rate, "custom process requires no recipe proto");
            Equal(1800.0 * (double).01f, routes.Single(r => r.Machine == 2314).Rate, "vanilla tower unchanged");
        }
        SequenceEqual(new[] { 2314, 8123 }, Production.GetProcesses().Single().MachineItemIds, "unload restores vanilla matching");
    }

    private static void ProductionParameters()
    {
        var calls = 0;
        var count = ProductionParameterSpec.CreateIntRange("count", "count.name", (1, 8), 2,
            history => { calls++; return history?.currentTech ?? 2; });
        var options = new[] { new ProductionEnumOption(2, "low"), new ProductionEnumOption(5, "high") };
        var mode = ProductionParameterSpec.CreateEnum("mode", "mode.name", options, 2);
        options[0] = new ProductionEnumOption(3, "changed");
        var owner = DspCore.Bind("owner", ModKind.Standard);
        var process = new TestProductionProcess(owner, "knobs", [count, mode]);
        using var registration = owner.RegisterProductionProcess(process);
        var saved = new ProductionEvalContext { History = new GameHistoryData { currentTech = 3 } };
        var custom = saved with { Parameters = new Dictionary<string, int> { ["count"] = 10, ["mode"] = 5 } };
        Equal(40.0, process.EvaluateSafe(1, custom).Outputs.Single().PerMinute, "override and clamp");
        Equal(0, calls, "override bypasses reader");
        Equal(6.0, process.EvaluateSafe(1, saved).Outputs.Single().PerMinute, "history and default");
        var modeOnly = saved with { Parameters = new Dictionary<string, int> { ["mode"] = 5 } };
        Equal(15.0, process.EvaluateSafe(1, modeOnly).Outputs.Single().PerMinute, "one overridden field leaves the other history-backed");
        Equal(2, calls, "exactly one history lookup per evaluation missing a count");
        Equal(4.0, process.EvaluateSafe(1, default).Outputs.Single().PerMinute, "offline defaults");
        Equal(2, mode.Resolve(new ProductionEvalContext { Parameters = new Dictionary<string, int> { ["mode"] = 3 } }), "unknown enum");
        Equal(2, mode.Options![0].Value, "option snapshot");
        Equal(10, custom.GetParam("count", 0), "raw override");
        Equal(7, saved.GetParam("count", 7), "raw fallback");
        Equal(7, custom.GetParam(null!, 7), "null key falls back with parameters");
        Equal(7, saved.GetParam(null!, 7), "null key falls back without parameters");
        var blank = saved with { Parameters = new Dictionary<string, int> { [""] = 5, [" "] = 6 } };
        Equal(7, blank.GetParam("", 7), "empty key falls back");
        Equal(7, blank.GetParam(" ", 7), "whitespace key falls back");
        var flag = ProductionParameterSpec.CreateBool("count", "switch", false);
        Equal(1, flag.Resolve(custom), "boolean clamp");
        Reject(() => ProductionParameterSpec.CreateBool(" ", "name", false));
        Reject(() => ProductionParameterSpec.CreateIntRange("x", "name", (3, 1), 1));
        Reject(() => ProductionParameterSpec.CreateEnum("x", "name", null!, 0));
        Reject(() => ProductionParameterSpec.CreateEnum("x", "name", [options[0], options[0]], 3));
        Reject(() => ProductionParameterSpec.CreateEnum("x", "name", options, 1));

        static void Reject(Action action)
        {
            try { action(); }
            catch (ArgumentException) { return; }
            throw new InvalidOperationException("Invalid production parameter was accepted.");
        }
    }

    private static void ProductionProviders()
    {
        var owner = DspCore.Bind("owner", ModKind.Standard);
        var other = DspCore.Bind("other", ModKind.Standard);
        var first = new TestProductionProcess(owner, "first", []);
        var second = new TestProductionProcess(owner, "second", []);
        var version = Production.Version;
        var old = owner.RegisterProductionProvider(new TestProvider(() => [first]), "same");
        var snapshot = Production.GetProcesses(false);
        var replacement = owner.RegisterProductionProvider(new TestProvider(() => [second]), "same");
        old.Dispose();
        Equal(version + 2, Production.Version, "superseded handle");
        Equal(first, snapshot.Single(), "stable snapshot");
        Equal(second, Production.GetProcesses(false).Single(), "replacement");
        replacement.Dispose();
        replacement.Dispose();
        Equal(version + 3, Production.Version, "idempotent unregister");
        using var failed = owner.RegisterProductionProvider(new TestProvider(() => throw new InvalidOperationException("early")));
        using var partial = other.RegisterProductionProvider(new TestProvider(Broken), "same");
        Reject<ArgumentException>(() => other.RegisterProductionProcess(second));
        var stale = owner.RegisterProductionProcess(new TestProductionProcess(owner, "second", []));
        var single = owner.RegisterProductionProcess(second);
        stale.Dispose();
        Equal(second, Production.GetProcesses().Single(), "discard partial enumeration and continue");
        Equal(2, DspCore.Errors.Reports.Count, "reported providers");
        var result = second.EvaluateSafe(1, default);
        False(result.IsAvailable, "failed evaluation");
        Equal(0, result.Inputs.Count + result.Outputs.Count, "empty flows");
        Equal(0.0, result.WorkEnergyWatts, "empty power");
        Equal("evaluation", DspCore.Errors.Reports.Last().Message, "reported evaluator");
        version = Production.Version;
        single.Dispose();
        Equal(version + 1, Production.Version, "single removal");
        Parallel.For(0, 100, _ => owner.NotifyProductionChanged());
        Equal(version + 101, Production.Version, "atomic change notification");

        failed.Dispose();
        partial.Dispose();
        using (var mismatch = other.RegisterProductionProvider(new TestProvider(() => [first])))
        using (var valid = owner.RegisterProductionProcess(second))
            Equal(second, Production.GetProcesses(false).Single(), "a mismatched provider leaves other sources available");

        var peer = new TestProductionProcess(other, "second", []);
        using (var peerHandle = other.RegisterProductionProvider(new TestProvider(() => [peer]), "same"))
        {
            using (owner.RegisterProductionProvider(new TestProvider(() => [second]), "same"))
            {
                var both = Production.GetProcesses(false);
                True(both.Count == 2 && both.Contains(peer) && both.Contains(second), "both owners contribute matching local provider and process IDs");
            }
            Equal(peer, Production.GetProcesses(false).Single(), "unloading one provider keeps the other owner's process");
        }
        var padded = DspCore.Bind(" mod ", ModKind.Standard);
        var mod = DspCore.Bind("mod", ModKind.Standard);
        first = new TestProductionProcess(padded, "first", []);
        second = new TestProductionProcess(mod, "second", []);
        var trimmedVersion = Production.Version;
        var paddedOld = padded.RegisterProductionProvider(new TestProvider(() => [first]), " provider ");
        var paddedNew = mod.RegisterProductionProvider(new TestProvider(() => [second]), "provider");
        Equal(trimmedVersion + 2, Production.Version, "padded provider replaces the same slot");
        Equal(second, Production.GetProcesses(false).Single(), "padded owner and provider ID use the same slot");
        paddedOld.Dispose();
        Equal(second, Production.GetProcesses(false).Single(), "disposing padded superseded handle keeps replacement");
        paddedNew.Dispose();
        Equal(0, Production.GetProcesses(false).Count, "trimmed provider removal");
        var paddedDefaultOld = padded.RegisterProductionProvider(new TestProvider(() => [first]));
        var paddedDefaultNew = mod.RegisterProductionProvider(new TestProvider(() => [second]));
        Equal(second, Production.GetProcesses(false).Single(), "padded default provider ID uses the trimmed owner");
        paddedDefaultOld.Dispose();
        paddedDefaultNew.Dispose();
        var paddedProcessInstance = new TestProductionProcess(padded, " padded ", []);
        var trimmedProcessInstance = new TestProductionProcess(mod, "padded", []);
        var paddedProcess = padded.RegisterProductionProcess(paddedProcessInstance);
        var trimmedProcess = mod.RegisterProductionProcess(trimmedProcessInstance);
        Equal(trimmedProcessInstance, Production.GetProcesses(false).Single(), "padded process ID replaces the same slot");
        paddedProcess.Dispose();
        Equal(trimmedProcessInstance, Production.GetProcesses(false).Single(), "disposing padded process handle keeps replacement");
        trimmedProcess.Dispose();
        Equal(0, Production.GetProcesses(false).Count, "trimmed process removal");

        IEnumerable<IProductionProcess> Broken()
        {
            yield return new TestProductionProcess(other, "partial", []);
            throw new InvalidOperationException("late");
        }
    }

    private sealed class TestProvider(Func<IEnumerable<IProductionProcess>> get) : IProductionProcessProvider
    {
        public IEnumerable<IProductionProcess> GetProcesses() => get();
    }

    private sealed class TestProductionProcess(ModContext mod, string id, IReadOnlyList<ProductionParameterSpec> parameters, int machine = 1)
        : ModProductionProcess(mod), IProductionProcess
    {
        public string ProcessId => id;
        public string Category => "test";
        public string DisplayNameKey => id;
        public string? IconPath => null;
        public IReadOnlyList<int> MachineItemIds { get; } = [machine];
        public ProductionMechanisms Mechanisms => ProductionMechanisms.None;
        public IReadOnlyList<ProductionParameterSpec> Parameters => parameters;
        public ProductionRateResult Evaluate(int machineItemId, in ProductionEvalContext context)
        {
            if (Parameters.Count == 0) throw new InvalidOperationException("evaluation");
            return new ProductionRateResult([], [new ItemRate(2, Parameters[0].Resolve(context) * Parameters[1].Resolve(context))], 100, 1);
        }
    }
}
