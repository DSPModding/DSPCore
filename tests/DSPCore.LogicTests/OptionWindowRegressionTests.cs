using System;
using System.Collections.Generic;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ReinspectClosedBuildingWindow()
    {
        UiWindowManager.FreeAllWindows();
        UiWindowManager.InitAllWindows();
        try
        {
            var factory = new PlanetFactory { entityPool = [default, new() { id = 1, protoId = 2303 }] };
            var windows = new List<UiWindow>();
            var peers = new List<UiWindow>();
            using var first = DspCore.Bind("reopen.a", ModKind.Standard)
                .BindBuildingWindow<UiWindow>(2303, (window, _, _) => windows.Add(window));
            using var second = DspCore.Bind("reopen.b", ModKind.Standard)
                .BindBuildingWindow<UiWindow>(2303, (window, _, _) => peers.Add(window));
            void Inspect() => BuildingWindowRuntime.Inspect(factory, 1, null);
            Inspect();
            windows[0].Close();
            BuildingWindowRuntime.Tick(factory);
            True(windows[0].destroyed && windows.Count == 1, "a tick releases the closed window without reopening it");
            Inspect();
            Equal(2, windows.Count, "reinspection opens the closed binding again");
            windows[1].Close();
            Inspect();
            Inspect();
            True(windows.Count == 3 && windows[1].destroyed && windows[2].active, "same-frame reinspection replaces only the closed window once");
            True(peers.Count == 1 && peers[0].active, "the other mod keeps its original window");
            first.Dispose();
            Inspect();
            Equal(3, windows.Count, "disposed binding cannot reopen");
        }
        finally { UiWindowManager.FreeAllWindows(); }
    }

    private static void OptionRangePrecisionAndValidation()
    {
        var section = DspCore.Bind("range.precision", ModKind.Standard).OptionsSection("Precision");
        const double min = 1000000000.125, max = 1000000000.625;
        var entry = section.BindDoubleRange("Fine", min, (min, max), step: 0.125);
        True(DspCore.Options.TryGetDescriptor(entry.OwnerModGuid, entry.Section, entry.Key, out var descriptor), "range metadata registered");
        Equal(min, (double)descriptor.Minimum!.Value, "distinct endpoints survive a range narrower than a float ULP");
        Equal(max, (double)descriptor.Maximum!.Value, "maximum survives registration");
        Reject<ArgumentOutOfRangeException>(() => section.BindDouble("Bad", double.NaN));
        Reject<ArgumentOutOfRangeException>(() => section.BindFloatRange("Bad", 0f, (0f, float.PositiveInfinity)));
        Reject<ArgumentOutOfRangeException>(() => section.BindPercent("Bad", 0f, step: float.NaN));
        Reject<ArgumentOutOfRangeException>(() => section.BindIntRange("Bad", 1, (2, 1)));
        False(DspCore.Options.TryGetDescriptor(entry.OwnerModGuid, entry.Section, "Bad", out _), "rejected declarations leave no option behind");
        int calls = 0;
        using var subscription = entry.OnChanged(_ => calls++);
        entry.Value = min + 0.125;
        subscription.Dispose();
        entry.Value = max;
        Equal(1, calls, "disposed subscriber no longer observes writes");
        Equal(max, entry.Value, "unsubscribe does not stale the handle");

        var external = new BepInEx.Configuration.ConfigFile().Bind("Precision", "External", min);
        var hosted = section.BindExisting(external, min, max, 0.125);
        external.Value = min + 0.125;
        external.Value = double.PositiveInfinity;
        Equal(min + 0.125, hosted.Value, "a bad external edit preserves the last finite value");
        Equal("1000000000.25", DspCore.Options.GetStringForOwner(hosted.OwnerModGuid, hosted.Section, hosted.Key),
            "settings and exports read the same finite value as the handle");
    }
}
