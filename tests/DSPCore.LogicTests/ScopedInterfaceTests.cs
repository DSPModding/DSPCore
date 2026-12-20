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
            var a = DspCore.Bind("interface.a", ModKind.Standard, "alpha");
            var b = DspCore.Bind("interface.b", ModKind.Standard, "beta");
            a.OptionsPage("Alpha", pageId: "settings").Section("config").BindBool("Enabled", true, "Alpha");
            b.OptionsPage("Beta", pageId: "settings").Section("config").BindBool("Enabled", false, "Beta");
            Equal("interface.a", a.OptionsScope().GetAll().Single().OwnerModGuid, "alpha option owner");
            Equal("interface.b", b.OptionsScope().GetAll().Single().OwnerModGuid, "beta option owner");

            PickerSelectionTests(a, b);
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
