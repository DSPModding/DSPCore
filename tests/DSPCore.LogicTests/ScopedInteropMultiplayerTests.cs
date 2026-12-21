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
            a.PublishService("first", "shared");
            b.PublishService("second", "shared");
            True(Interop.TryGetService<string>(out var service, "scope.a:shared") && service == "first", "named services are scoped");
            Reject<ArgumentException>(() => b.RegisterCommand("scope.a:ping", () => { }));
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

            a.RegisterCommand(" ping ", () => calls++);
            b.RegisterCommand("ping", () => calls += 10);
            True(Interop.TryInvoke("scope.a:ping"), "external command ID resolves");
            Equal(12, calls, "same local command names remain independent");
            using var subscription = b.Subscribe("scope.a:changed", () => calls++);
            Equal(0, b.Publish("changed"), "other topic isolated");
            Equal(1, a.Publish("changed"), "external topic resolves");
            Equal(13, calls, "listener ran once");
            Reject<ArgumentException>(() => a.Publish("scope.b:ping"));
            Reject<ArgumentException>(() => a.Publish(" "));
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
