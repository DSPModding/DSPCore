using System;
using System.Collections.Generic;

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
        var log = new List<string>();
        Action<int> redraw = rows => log.Add($"draw {rows}");
        IDisposable? pending = null;
        using var cancel = first.OnChanged(rows =>
        {
            log.Add($"A {rows}/{first.Value}/{second.Value}");
            pending!.Dispose();
        });
        pending = first.OnChanged(redraw);
        using var surviving = first.OnChanged(redraw);
        using var other = second.OnChanged(redraw);

        first.Value = 10;
        first.Value = 6;
        Equal("A 5/5/1,draw 5", string.Join(",", log), "one committed change, one surviving draw after clamping twice");
        log.Clear();
        pending.Dispose();
        second.Value = 4;
        first.Value = 3;
        Equal("draw 4,A 3/3/4,draw 3", string.Join(",", log), "duplicate disposal preserves both independent subscriptions");
        log.Clear();
        surviving.Dispose();
        first.Value = 2;
        cancel.Dispose();
        first.Value = 1;
        second.Value = 3;
        other.Dispose();
        second.Value = 2;
        Equal("A 2/2/4,draw 3", string.Join(",", log), "each owner detaches only its own listeners");
        Equal(1, first.Value, "A still accepts writes after teardown");
        Equal(2, second.Value, "B still accepts writes after teardown");
    }
}
