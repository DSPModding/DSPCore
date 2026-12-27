using System;

namespace DSPCore.LogicTests;

// Low-level builder tests also need detached and out-of-order contexts that authors cannot create.
internal static class ProtoTestContexts
{
    internal static ProtoPhaseContext TestPhase(this ModContext mod, CoreDataPhase phase = CoreDataPhase.Data)
    {
        if (phase is < CoreDataPhase.Data or > CoreDataPhase.PostLoad) throw new ArgumentOutOfRangeException(nameof(phase));
        return new ProtoPhaseContext(mod.Guid, phase, DspCore.ProtoRegistration);
    }
}

internal static partial class Program
{
    private static void ContentPhaseRegistrationTests()
    {
        // The saved identity survives a display-key change and another mod claiming the preferred ID.
        var first = DspCore.Bind("content.first", ModKind.Standard);
        var second = DspCore.Bind("content.second", ModKind.Standard);
        var item = new ItemProto { ID = 9511 };
        first.TestPhase().RegisterItem("chip", item);
        var data = second.TestPhase();
        var chip = data.CreateItem(new ProtoStableId("chip", 9511, new[] { "old-chip" }), EItemType.Material, 100, "chip.png", "chip", 1801);
        var recipe = data.CreateRecipe("chip", ERecipeType.Assemble, 1, [new("content.first:chip")], [new(chip)]);
        var tech = data.CreateTech("chip", ResearchCost.Hash(3600, new ItemAmount(6001, 10))).UnlockRecipe(recipe.Id);
        Equal(9511, item.ID, "registering a second owner must not move the first");
        True(chip.Id > 0 && chip.Id != 9511, "the product needs a distinct runtime ID");
        SequenceEqual(new[] { 9511 }, recipe.Proto.Items, "external raw material");
        SequenceEqual(new[] { chip.Id }, recipe.Proto.Results, "local product");
        SequenceEqual(new[] { recipe.Id }, tech.Proto.UnlockRecipes, "the technology unlocks the recipe");
        Equal(60, recipe.Proto.TimeSpend, "one second at 60 Hz");
        Reject<ArgumentOutOfRangeException>(() => recipe.TimeSpend(0));
        Equal(1, recipe.TimeSeconds(0.001).Proto.TimeSpend, "positive duration has a one tick minimum");
        Equal(3600L, tech.Proto.HashNeeded, "declared research cost");
        Equal(1L, tech.HashNeeded(0).Proto.HashNeeded, "a research cost must be positive");
        SequenceEqual(new[] { 1 }, recipe.Proto.ItemCounts, "default input unit");
        SequenceEqual(new[] { 1 }, recipe.Proto.ResultCounts, "default output unit");

        // Preload and RefreshTranslation own the display cache. A key is not a translated label.
        void VerifyName(Proto proto, Action rename)
        {
            True(string.IsNullOrEmpty(proto.name), "creation wrote a display value before vanilla translation: " + proto.GetType().Name);
            proto.name = "Previous label";
            rename();
            Equal("display.key", proto.Name, "new translation key");
            Equal("Previous label", proto.name, "preserve the current label until vanilla refresh");
        }
        VerifyName(chip.Proto, () => chip.Name("display.key"));
        VerifyName(recipe.Proto, () => recipe.Name("display.key"));
        VerifyName(tech.Proto, () => tech.Name("display.key"));
        True(ReferenceEquals(chip.Proto, data.GetItem("old-chip")), "renaming does not lose an alias");
        True(ReferenceEquals(item, data.GetItem("content.first:chip")), "renaming preserves external identity");
        True(ReferenceEquals(item, first.TestPhase().GetItem("chip")), "supplied instance stays visible to its owner");
        True(ReferenceEquals(chip.Proto, data.GetItem("chip")), "local ID stays visible");

        var order = new System.Collections.Generic.List<string>();
        second.ModifyProtos(_ => order.Add("reader")).After("content.first").Priority(-1);
        first.ModifyProtos(_ => order.Add("writer"));
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        SequenceEqual(new[] { "writer", "reader" }, order, "dependency beats priority during dispatch");
        Reject<ArgumentOutOfRangeException>(() => ProtoRegistrationRuntime.ApplyPhase((CoreDataPhase)0));
    }
}
