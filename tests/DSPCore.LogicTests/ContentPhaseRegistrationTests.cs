using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ContentPhaseRegistrationTests()
    {
        DspCore.ResetForTests();
        try
        {
            var first = DspCore.Bind("content.first", ModKind.Standard);
            var second = DspCore.Bind("content.second", ModKind.Standard);
            var data = first.GetData();
            var other = second.GetData();
            var item = new ItemProto { ID = 9511 };
            True(ReferenceEquals(item, data.RegisterItem("chip", item)), "prepared object keeps its identity");
            Equal(9511, item.ID, "prepared ID supplies the preferred value");
            var secondItem = other.CreateItem(new ProtoStableId("chip", 9511, new[] { "old-chip" })).Name("chip.label");
            True(secondItem.Id != item.ID && secondItem.Id > 0, "another owner receives an independent ID immediately");
            True(ReferenceEquals(item, data.GetItem("chip")) && ReferenceEquals(secondItem.Proto, other.GetItem("old-chip")), "local keys and aliases inherit ownership");
            True(ReferenceEquals(item, other.GetItem("content.first:chip")), "qualified lookup selects the external target");
            Equal("chip.label", secondItem.Proto.Name, "name override");
            Equal(secondItem.Proto.Name, secondItem.Proto.name, "both name fields stay in sync");

            var recipe = other.CreateRecipe("chip").Input("content.first:chip").Output("chip");
            Equal(60, recipe.Proto.TimeSpend, "default ticks");
            Equal(item.ID, recipe.Proto.Items.Single(), "external input");
            Equal(secondItem.Id, recipe.Proto.Results.Single(), "local output");
            Equal(1, recipe.Proto.ItemCounts.Single(), "default input count");
            Equal(1, recipe.Proto.ResultCounts.Single(), "default output count");
            Equal(1, recipe.TimeSpend(0).Proto.TimeSpend, "duration minimum");
            var tech = data.CreateTech("chip");
            Equal(3600L, tech.Proto.HashNeeded, "default research cost");
            Equal(1L, tech.HashNeeded(0).Proto.HashNeeded, "research cost minimum");

            second.DataUpdates(_ => { }, o => { o.After("content.first"); o.Priority = -1; });
            first.DataUpdates(_ => { });
            var actions = DspCore.ProtoRegistration.GetActionsByPhase(CoreDataPhase.DataUpdates);
            Equal("content.first", actions[0].OwnerModGuid, "explicit dependency precedes priority");
            Equal("content.second", actions[1].OwnerModGuid, "dependent callback follows its producer");
            Reject<ArgumentOutOfRangeException>(() => first.GetData((CoreDataPhase)0));
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
