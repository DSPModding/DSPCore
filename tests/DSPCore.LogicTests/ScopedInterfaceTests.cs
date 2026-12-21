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
            var enabled = a.OptionsPage("Alpha", pageId: "settings").Section("config").BindBool("Enabled", true, "Alpha");
            var peer = b.OptionsPage("Beta", pageId: "settings").Section("config").BindBool("Enabled", false, "Beta");
            Equal("interface.a", a.OptionsScope().GetAll().Single().OwnerModGuid, "alpha option owner");
            Equal("interface.b", b.OptionsScope().GetAll().Single().OwnerModGuid, "beta option owner");

            OptionRuntime.BindForTests();
            var saved = a.OptionsScope().ExportValues();
            enabled.Value = false;
            b.OptionsScope().ImportValues(saved);
            False(peer.Value || enabled.Value, "foreign restore cannot write to either owner");
            a.OptionsScope().ImportValues(saved);
            True(enabled.Value && !peer.Value, "local restore targets only the requesting owner");
            PickerSelectionTests(a, b);
            True(enabled.Value && !peer.Value, "picker lifecycle preserves independent settings");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
