using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ScopedAuthoringTests()
    {
        DspCore.ResetForTests();
        ContentPresentationRuntime.ResetForTests();
        try
        {
            var a = DspCore.Bind("scope.a", ModKind.Standard, "alpha");
            var b = DspCore.Bind("scope.b", ModKind.Standard, "beta");
            var item = new ItemProto { ID = 9501, DescFields = [80] };
            var recipe = new RecipeProto { ID = 9502 };
            True(ReferenceEquals(item, a.GetData().RegisterItem("machine", item)), "same item returned");
            Equal(9501, item.ID, "stable item inherits its prepared ID");
            True(ReferenceEquals(recipe, b.GetData(CoreDataPhase.DataUpdates).RegisterRecipe(recipe)), "same recipe returned");
            var entries = DspCore.ProtoRegistration.GetAll();
            Equal("scope.a", entries.Single(x => x.Proto == item).OwnerModGuid, "item owner");
            Equal("scope.b", entries.Single(x => x.Proto == recipe).OwnerModGuid, "recipe owner");
            Equal(CoreDataPhase.DataUpdates, entries.Single(x => x.Proto == recipe).Phase, "recipe phase");

            a.RegisterItemType("machines", "Machines", options => options.ItemIds = [item.ID]);
            b.RegisterRecipeType("casting", "Casting", options =>
            {
                options.RecipeIds = [recipe.ID];
                options.AssemblerItemIds = [item.ID];
                options.CustomEnumValue = 9;
            });
            b.RegisterItemType("machines", "Other");
            Reject<ArgumentException>(() => b.RegisterItemType("scope.a:machines", "Other"));
            Equal("scope.a", GameEnums.GetItemTypes().Single(x => x.ItemIds?.Contains(item.ID) == true).OwnerModGuid, "foreign registration cannot replace item type");
            var casting = GameEnums.GetRecipeTypes().Single();
            Equal("scope.b", casting.OwnerModGuid, "recipe type owner");
            Equal(item.ID, casting.AssemblerItemIds!.Single(), "another mod's machine remains the target");

            a.SetPropertyDisplay(item, 80, name: () => "Power");
            False(b.SetPropertyDisplay(item.ID, 80, name: () => "Other"), "numeric and object displays share ownership");
            Equal("Power", ContentPresentationRuntime.ResolveItemPropertyName(item, 0, ""), "first property preserved");
            a.ResourcePack("icons").Root("first-root", "art");
            b.ResourcePack("icons").Root("second-root", "art");
            True(a.Resources.TryResolvePath("art", "x.png", out var first), "first root registered");
            True(b.Resources.TryResolvePath("art", "x.png", out var second), "second root registered");
            Equal("alpha/icons/x.png", first, "first owner resolves its own keyword");
            Equal("beta/icons/x.png", second, "second owner resolves its own keyword");
            a.Resources.IconFromAssemblyFile("base", "Art.dll", "Art.Base.png");
            b.Resources.BindAssemblyIconToProto("overlay", "Art.dll", "Art.Overlay.png", ProtoKind.Item, item.ID, "base");
            Reject<InvalidOperationException>(() => b.Resources.Icon("base", "other.png"));
            var overlay = Icons.GetAll().Single(x => x.Id == "overlay");
            Equal("scope.b", overlay.OwnerModGuid, "icon owner independent of proto owner");
            Equal(item.ID, overlay.TargetProtoId, "external item retained");
            Equal("base", overlay.FallbackIconId, "external icon ID preserved");

            var translations = new Dictionary<string, string> { ["en-US"] = "Power" };
            Equal(1, a.Resources.RegisterTranslations("power", translations), "translation count");
            Equal(1, b.Resources.RegisterTranslations(new Dictionary<string, Dictionary<string, string>> { ["output"] = translations }), "translated key count");
            translations["en-US"] = "changed after registration";
            Equal("Power", ModResources.Translate("power", "en-US"), "translation remains readable outside the author callback");
            Equal("Power", ModResources.Translate("output", "en-US"), "table import took a snapshot");
            Equal("scope.a", ModResources.GetLocalizations().Single(x => x.Key == "power").OwnerModGuid, "single key owner");
            Equal("scope.b", ModResources.GetLocalizations().Single(x => x.Key == "output").OwnerModGuid, "table owner");
        }
        finally
        {
            ContentPresentationRuntime.ResetForTests();
            DspCore.ResetForTests();
        }
    }
}
