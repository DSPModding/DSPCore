using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void RecipeExampleRegistration()
    {
        LDB.items.dataArray = [new ItemProto { ID = 1101 }, new ItemProto { ID = 1102 }];
        var recipe = new RecipeProto { ID = 9514, Type = ERecipeType.Assemble, TimeSpend = 60,
            Items = [1101], ItemCounts = [2], Results = [1102], ResultCounts = [1] };
        var root = System.IO.Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(root, "icons"));
        try
        {
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(root, "icons", "example-recipe.png"),
                Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
            var mod = DspCore.Bind("example.recipe", ModKind.Standard);
            mod.Resources.SetRootDirectory(root);
            ExampleMod.RecipeAuthoringChainExample.Register(mod, recipe, TabSlot.Vanilla(1));
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        }
        finally { System.IO.Directory.Delete(root, true); }
        True(ReferenceEquals(recipe, LDB.recipes.Select(9514)), "prepared recipe visible before updates");
        Equal(1106, recipe.GridIndex, "first tab, first row, sixth cell");
        True(recipe.NonProductive && recipe.IconTag == "exrcp", "example settings survive publication");
    }

    private static void TutorialExampleRegistration()
    {
        var tutorial = new TutorialProto { ID = 9515 };
        ExampleMod.TutorialAuthoringExample.Register(DspCore.Bind("example.tutorial", ModKind.Standard), tutorial);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        True(ReferenceEquals(tutorial, LDB.tutorial.Select(9515)), "guide visible before updates");
    }

    private static void TechExampleRegistration()
    {
        LDB.techs.dataArray = [new TechProto { ID = 1001 }];
        LDB.items.dataArray = [new ItemProto { ID = 1101 }, new ItemProto { ID = 6001 }];
        var mod = DspCore.Bind("example.tech.author", ModKind.Standard);
        var tech = new TechProto { ID = 9501 };
        using var subscription = ExampleMod.TechAuthoringExample.Register(mod, tech);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        var published = LDB.techs.Select(9501)!;
        Equal("extech", published.IconTag, "technology text icon");
        SequenceEqual(new[] { 1101 }, published.AddItems, "unlock grants iron");
        SequenceEqual(new[] { 1001 }, published.PreTechs, "prerequisite");
    }

    private static void ProtoPipelinePhaseTests()
    {
        var owner = DspCore.Bind("phase.producer", ModKind.Standard);
        var reader = DspCore.Bind("phase.consumer", ModKind.Standard);
        var vanilla = new ItemProto { ID = 1001 };
        LDB.items.dataArray = [vanilla];
        var product = new ItemProto { ID = 9512 };
        var recipe = new RecipeProto { ID = 9513, Type = ERecipeType.Assemble, TimeSpend = 60,
            Items = [1001], ItemCounts = [1], Results = [9512], ResultCounts = [1] };
        var rejected = new ItemProto();
        ItemProtoBuilder? builder = null;
        ProtoPhaseContext? previous = null;
        var log = new List<string>();
        owner.CreateProtos(data =>
        {
            builder = data.CreateHiddenItem("hidden", EItemType.Material, 20);
            data.RegisterItem("plate", product);
            data.RegisterRecipe("press", recipe);
            previous = data;
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
            log.Add("declared");
        });
        owner.CreateProtos(_ =>
        {
            Reject<InvalidOperationException>(() => builder!.StackSize(99));
            previous!.RegisterItem("escaped", rejected);
        });
        reader.ModifyProtos(data =>
        {
            if (data.CanMutate && vanilla.PreloadCalls > 0 && product.PreloadCalls > 0 &&
                RecipeProto.recipeExecuteData.ContainsKey(recipe.ID) && ReferenceEquals(recipe, data.GetRecipe("phase.producer:press")))
                log.Add("initialized");
            recipe.TimeSpend = 120;
            previous = data;
        });
        owner.FinalizeProtos(data =>
        {
            if (data.CanMutate && !previous!.CanMutate && recipe.TimeSpend == 120) log.Add("fixed");
            data.RegisterItem("late", rejected);
        });
        reader.OnProtosLoaded(data =>
        {
            if (!data.CanMutate && product.PreloadCalls >= 2 && RecipeProto.InitRecipeItemsCalls >= 2) log.Add("read");
            data.RegisterItem("closed", rejected);
        });
        owner.OnProtosLoaded(_ => log.Add("finished"));
        foreach (var phase in new[] { CoreDataPhase.Data, CoreDataPhase.DataUpdates, CoreDataPhase.DataFinalFixes, CoreDataPhase.PostLoad })
            ProtoRegistrationRuntime.ApplyPhase(phase);
        SequenceEqual(new[] { "declared", "initialized", "fixed", "read", "finished" }, log, "only live callbacks may write, in dependency order");
        Reject<InvalidOperationException>(() => owner.RegisterRecipeType("late"));
        Reject<InvalidOperationException>(() => owner.RegisterItemType("late", "Late"));
        Equal(0, rejected.ID, "no ID assigned to a stale context, late declaration or read-only callback");
        Reject<InvalidOperationException>(() => builder!.StackSize(99));
        Equal(20, builder!.Proto.StackSize, "expired builder cannot mutate after callback");
        Equal(3, LDB.items.dataArray.Length, "no leaked registrations");
        False(DspCore.ProtoRegistration.TryResolveId(ProtoKind.Item, "phase.producer:escaped", out _), "stale key must not resolve");
    }

    private static void ProtoPipelineRejectedRangeTests()
    {
        var registry = DspCore.ProtoRegistration;
        var model = new ModelProto();
        registry.Data("range.owner", _ => registry.Register(typeof(ModelProto), model, "range.owner", CoreDataPhase.Data,
            ProtoKind.Model, null, new ProtoStableId("missing-variant", 1120, ["old"]) { RangeLength = 3 }));
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        False(registry.TryResolveId(ProtoKind.Model, "range.owner:old", out _), "failed range alias removed");
        False(registry.TryResolveId(ProtoKind.Unknown, "range.owner:missing-variant", out _), "failed range key removed");
        for (int id = model.ID; id < model.ID + 3; id++)
            False(registry.TryGetStableKey(ProtoKind.Model, id, out _), "every failed range slot released");
        False(LDB.models.dataArray.Any(p => p.ID == model.ID), "no partial range in LDB");
        False(System.IO.File.ReadAllText(MappingPath).Contains("missing-variant"), "no failed range persisted");
    }

    private static void ProtoPipelineInvalidUnlockTests()
    {
        var mod = DspCore.Bind("phase.unlock", ModKind.Standard);
        var valid = new TechProto { ID = 9501, UnlockRecipes = [9601] };
        var invalid = new TechProto { ID = 9502, UnlockRecipes = [9601, 11998] };
        var item = new ItemProto();
        var signal = new SignalProto();
        LDB.recipes.dataArray = [new RecipeProto { ID = 9601, Type = ERecipeType.Assemble, TimeSpend = 60 }];
        mod.CreateProtos(data =>
        {
            data.RegisterItem(new ProtoStableId("material", 901), item);
            data.RegisterSignal(new ProtoStableId("alert", 901), signal);
            data.RegisterTech("valid", valid);
            data.RegisterTech("invalid", invalid);
        });
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        True(item.ID >= 1000 && signal.ID == 901, "a preferred item number must not alias a signal");
        True(ReferenceEquals(valid, LDB.techs.Select(valid.ID)), "valid neighbor remains available");
        True(ReferenceEquals(LDB.recipes.Select(9601), valid.unlockRecipeArray!.Single()), "accepted unlock resolves to the original recipe");
        False(ProtoIds.TryGetTechId("phase.unlock:invalid", out _), "missing unlock rejects the entire declaration");
        True(LDB.techs.Select(invalid.ID) == null, "no partial unlock reaches LDB");
    }

    private static class LegacyPhaseFixture
    {
        internal static bool Finished;
        internal static Action? Before, After;
        internal static List<List<Proto>> Pre = [], Post = [];
        internal static readonly List<string> Log = new();
        internal static void Add(List<List<Proto>> queue)
        {
            LegacyProtos.BeforeAdd(ref queue, Pre, Post, out var isPost);
            if (queue.Any(group => group.Count != 0)) Log.Add("legacy insert");
            LegacyProtos.AfterAdd(isPost, ref phaseEdit);
        }
        internal static void BuildBar() => Log.Add("bar");
    }

    private static void ProtoPipelineLegacyLifecycleTests()
    {
        var type = typeof(LegacyPhaseFixture);
        var log = LegacyPhaseFixture.Log;
        var first = new ItemProto { ID = 9598 };
        var last = new ItemProto { ID = 9599 };
        LegacyPhaseFixture.Finished = false;
        LegacyPhaseFixture.Pre = [[first]];
        LegacyPhaseFixture.Post = [[last]];
        LegacyPhaseFixture.Before = () => log.Add("pre");
        LegacyPhaseFixture.After = () => log.Add("post");
        phaseEdit = p => { if (p == first || p == last) log.Add(p.ID.ToString()); };
        try
        {
            LegacyProtos.AttachLifecycle(new LegacyProtos.Hooks(AccessTools.Field(type, "Finished")!,
                AccessTools.Field(type, "Before")!, AccessTools.Field(type, "After")!, AccessTools.Field(type, "Pre")!,
                AccessTools.Field(type, "Post")!, AccessTools.Field(typeof(Program), nameof(phaseEdit))!,
                AccessTools.Method(type, "Add")!, AccessTools.Method(type, "BuildBar")!));
            DspCore.ProtoRegistration.DataUpdates("observer", data =>
            {
                if (ReferenceEquals(first, data.GetItem(first.ID)) && !data.TryGetItem(last.ID, out _)) log.Add("updates");
            });
            False(LegacyProtos.BeforePre(), "accepted pre phase suppresses the old hook");
            Equal(0, log.Count, "pre delegate is scheduled");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
            False(LegacyProtos.BeforePost(), "accepted post phase suppresses the old hook");
            SequenceEqual(new[] { "pre", "updates" }, log, "post callback has not run yet");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
            True(LegacyPhaseFixture.Finished && ReferenceEquals(last, LDB.items.Select(last.ID)), "legacy completion follows projection");
            SequenceEqual(new[] { "pre", "updates", "post", "9598", "9599", "bar" }, log, "once per declaration in LDB order before build bar");
        }
        finally
        {
            LegacyTakeoverPatches.Dispose();
            phaseEdit = null;
            log.Clear();
            LegacyPhaseFixture.Before = LegacyPhaseFixture.After = null;
            LegacyPhaseFixture.Pre.Clear();
            LegacyPhaseFixture.Post.Clear();
        }
    }

    private static Action<Proto>? phaseEdit;

    private static void ProtoPipelineLegacyTimingTests()
    {
        var item = new ItemProto { ID = 1001 };
        LDB.items.dataArray = [item];
        var log = new List<string>();
        try
        {
            LegacyProtos.Attach(AccessTools.Field(typeof(Program), nameof(phaseEdit))!);
            phaseEdit = proto => { if (ReferenceEquals(item, proto)) log.Add("legacy"); };
            DspCore.ProtoRegistration.DataUpdates("timing", _ => log.Add("updates"));
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
            LegacyProtos.AfterAdd(true, ref phaseEdit);
            LegacyProtos.AfterPost();
            Equal(0, log.Count, "AddProtos must not run edits inline");
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
            SequenceEqual(new[] { "updates", "legacy" }, log, "legacy edits run exactly once during final fixes");
        }
        finally { LegacyTakeoverPatches.Dispose(); phaseEdit = null; }
    }
}
