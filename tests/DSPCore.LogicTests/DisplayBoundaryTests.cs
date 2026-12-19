using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void DisplayBoundaryTests()
    {
        GridIndexLayoutBoundaries();
        ItemPropertyDisplayBinding();
    }

    private static void GridIndexLayoutBoundaries()
    {
        Equal(3101, GridIndexes.From(3, 1, 1), "first legal cell");
        Equal(3999, GridIndexes.From(3, 9, 99), "last legal cell");
        Equal(3, GridIndexes.From(3, 9, 99) / 1000, "max row and index stay on the same page");
        True(PickerLayoutPlanner.TryGetCell(GridIndexes.From(3, 9, 99), out var row, out var column), "max legal cell parses");
        Equal(8, row, "max row is zero-based row 8");
        Equal(98, column, "max column is zero-based column 98");
        Equal(3105, GridIndexes.From(new TabSlot(3), 1, 5), "tab slot overload matches category encoding");

        Reject<ArgumentOutOfRangeException>(() => GridIndexes.From(3, 0, 1));
        Reject<ArgumentOutOfRangeException>(() => GridIndexes.From(3, 10, 1));
        Reject<ArgumentOutOfRangeException>(() => GridIndexes.From(3, 1, 0));
        Reject<ArgumentOutOfRangeException>(() => GridIndexes.From(3, 1, 100));
        Reject<ArgumentOutOfRangeException>(() => GridIndexes.From(0, 1, 1));
        Reject<ArgumentOutOfRangeException>(() => GridIndexes.From(-1, 1, 1));
        Reject<ArgumentOutOfRangeException>(() => GridIndexes.From(new TabSlot(0), 1, 1));
        Reject<ArgumentOutOfRangeException>(() => GridIndexes.From(int.MaxValue, 1, 1));

        var item = new ItemProto { ID = 1001 };
        Reject<ArgumentOutOfRangeException>(() => item.SetGridIndex(3, 10, 1));
        Equal(0, item.GridIndex, "rejected SetGridIndex leaves GridIndex untouched");
        item.SetGridIndex(3, 9, 99);
        Equal(3999, item.GridIndex, "SetGridIndex writes the validated value");

        var builder = new ItemProtoBuilder("mod.layout", "widget", new ItemProto());
        Reject<ArgumentOutOfRangeException>(() => builder.Grid(new TabSlot(3), 1, 100));
        builder.Grid(new TabSlot(3), 1, 5);
        Equal(3105, builder.Proto.GridIndex, "builder writes the validated value");
    }

    private static void ItemPropertyDisplayBinding()
    {
        ContentPresentationRuntime.ResetForTests();
        ResetStableProtoIds();
        var previousItems = LDB.items.dataArray;
        try
        {
            int installs = 0;
            ContentPresentationRuntime.OnFirstRegistration(() => installs++);

            var item = new ItemProto { ID = 0, DescFields = [1, 80] };
            item.SetPropertyDisplay(80, "mod.alpha", () => "Alpha Name", () => "Alpha Value");
            Equal(1, installs, "first registration installs the patch hook");
            Equal("Alpha Name", ContentPresentationRuntime.ResolveItemPropertyName(item, 1, ""), "object binding works before ID assignment");
            Equal("Alpha Value", ContentPresentationRuntime.ResolveItemPropertyValue(item, 1, ""), "value binding works before ID assignment");

            item.ID = 9501;
            Equal("Alpha Name", ContentPresentationRuntime.ResolveItemPropertyName(item, 1, ""), "object binding follows the assigned ID");
            item.ID = 9001;
            Equal("Alpha Name", ContentPresentationRuntime.ResolveItemPropertyName(item, 1, ""), "object binding follows a remapped ID");
            Equal("Alpha Value", ContentPresentationRuntime.ResolveItemPropertyValue(item, 1, ""), "value binding follows a remapped ID");

            var oldIdItem = new ItemProto { ID = 9501, DescFields = [1, 80] };
            Equal("old", ContentPresentationRuntime.ResolveItemPropertyName(oldIdItem, 1, "old"), "old ID does not inherit the object row");
            Equal("old", ContentPresentationRuntime.ResolveItemPropertyValue(oldIdItem, 1, "old"), "old ID does not inherit the object value");

            False(Items.SetPropertyDisplay(9001, 80, "mod.beta", () => "Beta", () => "Beta Value"), "static entry cannot replace an object entry");
            Equal(1, DspCore.Diagnostics.GetIssues().Count(issue => issue.Code == "item.propertyDisplay.conflict" && issue.Subject == "item.propertyDisplay/9001/80"), "conflict diagnostic recorded");
            Equal("Alpha Name", ContentPresentationRuntime.ResolveItemPropertyName(item, 1, ""), "first object owner remains");
            False(Items.SetPropertyDisplay(9001, 80, "mod.beta", () => "Beta", null), "duplicate conflict is still rejected");
            Equal(2, DspCore.Diagnostics.GetIssues().Count(issue => issue.Code == "item.propertyDisplay.conflict" && issue.Subject == "item.propertyDisplay/9001/80"), "repeated conflict diagnostics recorded");

            True(Items.SetPropertyDisplay(9001, 80, "mod.alpha", () => "Alpha Updated", null), "same owner static update is accepted");
            Equal("Alpha Updated", ContentPresentationRuntime.ResolveItemPropertyName(item, 1, ""), "object name follows same-owner update");
            Equal("Alpha Value", ContentPresentationRuntime.ResolveItemPropertyValue(item, 1, ""), "object value is preserved by partial update");
            Equal(1, installs, "patch hook installs only once");

            var staticFirst = new ItemProto { ID = 42, DescFields = [80] };
            True(Items.SetPropertyDisplay(42, 80, "mod.beta", () => "Static Name", () => "Static Value"), "static registration accepted");
            staticFirst.SetPropertyDisplay(80, "mod.gamma", () => "Gamma", () => "Gamma Value");
            Equal("Static Name", ContentPresentationRuntime.ResolveItemPropertyName(staticFirst, 0, ""), "object conflict keeps the static owner");
            Equal("Static Value", ContentPresentationRuntime.ResolveItemPropertyValue(staticFirst, 0, ""), "static value is kept");
            Equal(1, DspCore.Diagnostics.GetIssues().Count(issue => issue.Code == "item.propertyDisplay.conflict" && issue.Subject == "item.propertyDisplay/42/80"), "object conflict diagnostic recorded");

            staticFirst.ID = 43;
            Equal("old", ContentPresentationRuntime.ResolveItemPropertyName(staticFirst, 0, "old"), "static entry does not follow an object ID change");
            var staticTarget = new ItemProto { ID = 42, DescFields = [80] };
            Equal("Static Name", ContentPresentationRuntime.ResolveItemPropertyName(staticTarget, 0, ""), "static entry stays at the original ID");

            var deferred = new ItemProto { ID = 0, DescFields = [81, 82] };
            deferred.SetPropertyDisplay(81, "mod.delta", () => "Delta", null);
            deferred.SetPropertyDisplay(82, "mod.delta", null, () => "Second");
            deferred.ID = 9502;
            False(Items.SetPropertyDisplay(9502, 81, "mod.beta", () => "Wrong", null), "assigned ID conflicts with a deferred object entry");
            False(Items.SetPropertyDisplay(9502, 82, "mod.beta", () => "Beta Label", null), "value-only object entry still owns its key");
            True(Items.SetPropertyDisplay(9502, 82, "mod.delta", () => "Delta Label", null), "same owner fills the missing name");
            Equal("Delta Label", ContentPresentationRuntime.ResolveItemPropertyName(deferred, 1, ""), "same owner partial update keeps value");
            Equal("Second", ContentPresentationRuntime.ResolveItemPropertyValue(deferred, 1, ""), "same owner partial update preserves object value");

            Equal("old", ContentPresentationRuntime.ResolveItemPropertyValue(item, 0, "old"), "vanilla property field unchanged");
            Equal("old", ContentPresentationRuntime.ResolveItemPropertyName(item, 99, "old"), "out-of-range field index falls back");

            var throwing = new ItemProto { ID = 9503, DescFields = [83] };
            throwing.SetPropertyDisplay(83, "mod.epsilon", () => throw new InvalidOperationException("boom"), () => "Fallback Value");
            Equal("vanilla", ContentPresentationRuntime.ResolveItemPropertyName(throwing, 0, "vanilla"), "throwing name falls back to vanilla");
            Equal("Fallback Value", ContentPresentationRuntime.ResolveItemPropertyValue(throwing, 0, "vanilla"), "value provider still runs after name failure");

            int lateInstalls = 0;
            ContentPresentationRuntime.OnFirstRegistration(() => lateInstalls++);
            Equal(1, lateInstalls, "late installer runs immediately when registrations exist");

            Reject<ArgumentNullException>(() => ((ItemProto)null!).SetPropertyDisplay(80, "mod.alpha", () => "x", null));
            Reject<ArgumentOutOfRangeException>(() => item.SetPropertyDisplay(79, "mod.alpha", () => "x", null));
            Reject<ArgumentOutOfRangeException>(() => Items.SetPropertyDisplay(0, 80, "mod.alpha", () => "x", null));
            Reject<ArgumentException>(() => item.SetPropertyDisplay(80, " ", () => "x", null));
            Reject<ArgumentException>(() => item.SetPropertyDisplay(80, "mod.alpha", null, null));

            ResetStableProtoIds();
            LDB.items.dataArray = [new ItemProto { ID = 1001 }];
            var stable = new ItemProto { ID = 0, DescFields = [1, 80] };
            stable.SetPropertyDisplay(80, "mod.zeta", () => "Stable", () => "7");
            int assigned = StableProtoIdRuntime.ResolveForRegistration(
                ProtoKind.Item, "mod.zeta", ProtoStableId.Of("stable-item", preferredId: 9501), stable.ID, Array.Empty<int>());
            Equal(9501, assigned, "preferred stable ID assigned");
            stable.ID = assigned;
            Equal("Stable", ContentPresentationRuntime.ResolveItemPropertyName(stable, 1, ""), "property row follows stable ID assignment");

            ResetStableProtoIds();
            LDB.items.dataArray = [new ItemProto { ID = 9501 }];
            int remapped = StableProtoIdRuntime.ResolveForRegistration(
                ProtoKind.Item, "mod.zeta", ProtoStableId.Of("stable-item", preferredId: 9501), stable.ID, Array.Empty<int>());
            True(remapped is >= 9000 and < 12000 && remapped != 9501, "occupied preferred ID is remapped");
            stable.ID = remapped;
            Equal("Stable", ContentPresentationRuntime.ResolveItemPropertyName(stable, 1, ""), "property row follows a remapped stable ID");
            Equal("7", ContentPresentationRuntime.ResolveItemPropertyValue(stable, 1, ""), "property value follows a remapped stable ID");
        }
        finally
        {
            ContentPresentationRuntime.ResetForTests();
            ResetStableProtoIds();
            LDB.items.dataArray = previousItems;
        }
    }
}
