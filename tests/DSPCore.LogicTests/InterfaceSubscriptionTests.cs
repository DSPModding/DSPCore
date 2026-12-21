using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void InterfaceSubscriptionTests()
    {
        OptionRuntime.BindForTests();
        var first = DspCore.Bind("interface.subscription.a", ModKind.Standard)
            .OptionsPage("Display").Section("Display").BindIntRange("Rows", 1, (1, 5));
        var second = DspCore.Bind("interface.subscription.b", ModKind.Standard)
            .OptionsSection("Display").BindIntRange("Rows", 1, (1, 5));
        int calls = 0;
        Action<int> handler = value => calls += value;
        IDisposable? pending = null;
        using var cancel = first.OnChanged(_ => pending?.Dispose());
        pending = first.OnChanged(handler);
        using var surviving = first.OnChanged(handler);
        using var other = second.OnChanged(handler);

        first.Value = 10;
        Equal(5, calls, "disposed duplicate is skipped even in the current notification");
        Equal(1, second.Value, "same local section and key stay isolated");
        pending.Dispose();
        first.Value = 3;
        Equal(8, calls, "repeated disposal leaves the surviving subscription registered");
        surviving.Dispose();
        first.Value = 2;
        Equal(8, calls, "unsubscribing the remaining listener stops delivery");
        second.Value = 4;
        Equal(12, calls, "another owner can still notify the same handler");
    }
}
