using System;
using System.Collections.Generic;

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
            True(Interop.TryGetService<string>(out var secondService, "scope.b:shared") && secondService == "second", "second service resolves independently");
            var changes = new List<string>();
            a.RegisterClientIntoOtherSave(() => changes.Add("obsolete"));
            b.RegisterClientIntoOtherSave(() => changes.Add("reset B"));
            a.RegisterClientIntoOtherSave(() => changes.Add("reset A"));
            a.RegisterCommand(" ping ", () => a.Publish("changed"));
            b.RegisterCommand("ping", () => b.Publish("changed"));
            using var watchA = b.Subscribe("scope.a:changed", () => changes.Add("B saw A"));
            using var watchB = a.Subscribe("scope.b:changed", () => changes.Add("A saw B"));
            Reject<ArgumentException>(() => a.Publish("scope.b:changed"));
            Reject<ArgumentException>(() => a.Publish(" "));
            True(Interop.TryInvoke("scope.b:ping"), "B command publishes B's topic");
            True(Interop.TryInvoke("scope.a:ping"), "A command resolves after trimming");
            watchA.Dispose();
            watchA.Dispose();
            Equal(0, a.Publish("changed"), "disposed listener removed");
            True(Multiplayer.TryGetClientSaveInitializer("scope.b", out var second), "B save initializer survives A replacement");
            True(Multiplayer.TryGetClientSaveInitializer("scope.a", out var first), "A save initializer resolves");
            second.IntoOtherSave();
            first.IntoOtherSave();
            Equal(1, b.Publish("changed"), "other owner's listener remains live");
            SequenceEqual(new[] { "A saw B", "B saw A", "reset B", "reset A", "A saw B" }, changes,
                "commands, subscriptions and save resets stay scoped across replacement and disposal");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
