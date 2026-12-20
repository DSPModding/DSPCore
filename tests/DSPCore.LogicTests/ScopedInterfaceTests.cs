using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ScopedInterfaceTests()
    {
        DspCore.ResetForTests();
        try
        {
            var a = DspCore.Mod("interface.a", ModKind.Standard, "alpha");
            var b = DspCore.Mod("interface.b", ModKind.Standard, "beta");
            a.OptionsPage("Alpha", pageId: "settings").Section("config").Bool("Enabled", true, "Alpha");
            b.OptionsPage("Beta", pageId: "settings").Section("config").Bool("Enabled", false, "Beta");
            Equal("interface.a", a.OptionsScope().GetAll().Single().OwnerModGuid, "alpha option owner");
            Equal("interface.b", b.OptionsScope().GetAll().Single().OwnerModGuid, "beta option owner");

            Func<object, bool> filter = value => value is ItemProto;
            Action<object?> callback = _ => { };
            a.QueuePicker(PickerKind.Item, filter, showLocked: true, showAll: true, onReturn: callback);
            b.QueuePicker(PickerKind.Recipe);
            var requests = Pickers.GetAll();
            Equal(2, requests.Count, "one request per call");
            Equal(new PickerRequest(PickerKind.Item, "interface.a", filter, true, true, callback), requests[0], "alpha request");
            Equal(new PickerRequest(PickerKind.Recipe, "interface.b"), requests[1], "beta request defaults");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
