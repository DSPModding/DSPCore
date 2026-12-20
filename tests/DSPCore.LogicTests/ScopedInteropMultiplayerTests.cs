using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ScopedInteropMultiplayerTests()
    {
        DspCore.ResetForTests();
        try
        {
            var a = DspCore.Bind("scope.a", ModKind.Standard, "alpha");
            var b = DspCore.Bind("scope.b", ModKind.Standard, "beta");
            var calls = 0;
            a.RegisterClientIntoOtherSave(() => calls += 100);
            b.RegisterClientIntoOtherSave(() => calls += 10);
            a.RegisterClientIntoOtherSave(() => calls++);
            True(Multiplayer.TryGetClientSaveInitializer("scope.a", out var first), "first owner");
            True(Multiplayer.TryGetClientSaveInitializer("scope.b", out var second), "second owner");
            first.IntoOtherSave();
            Equal(1, calls, "replacement only affects first owner");
            second.IntoOtherSave();
            Equal(11, calls, "second owner preserved");

            a.RegisterCommand(a.InteropId(" ping "), () => calls++);
            b.RegisterCommand(b.InteropId("ping"), () => calls += 10);
            True(Interop.TryInvoke("scope.a:ping"), "external command ID resolves");
            Equal(12, calls, "same local command names remain independent");
            using var subscription = b.Subscribe("scope.a:changed", () => calls++);
            Equal(0, Interop.Publish(b.InteropId("changed")), "other topic isolated");
            Equal(1, Interop.Publish(a.InteropId("changed")), "external topic resolves");
            Equal(13, calls, "listener ran once");
            Reject<ArgumentException>(() => a.InteropId("scope.b:ping"));
            Reject<ArgumentException>(() => a.InteropId(" "));
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
