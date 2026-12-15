using System;
using System.Text;
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace DSPCore;

internal static class ProfilerRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(PerformanceMonitor), nameof(PerformanceMonitor.SlideAverage))]
    private static void Slide() => ProfilerRegistry.Slide(PerformanceMonitor.aveFrame);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PerformanceMonitor), nameof(PerformanceMonitor.ResetStatistics))]
    private static void Reset() => ProfilerRegistry.Reset();

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIPerformancePanel), "_OnInit")]
    private static void Init(StringBuilder ___label, StringBuilder ___value1, StringBuilder ___value2)
    {
        int extra = ProfilerRegistry.Rows.Length * 32;
        ___label.EnsureCapacity(2000 + extra);
        ___value1.EnsureCapacity(2000 + extra);
        ___value2.EnsureCapacity(2000 + extra);
    }

    // Append before vanilla converts the three builders to strings and calculates the scroll height.
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIPerformancePanel), nameof(UIPerformancePanel.RefreshCpuStatTexts))]
    private static IEnumerable<CodeInstruction> Refresh(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var append = AccessTools.Method(typeof(UIPerformancePanel), "AppendCpuStatEntry");
        int last = code.FindLastIndex(op => op.Calls(append));
        if (last < 0) throw new InvalidOperationException("Cannot locate CPU statistics rows.");
        int cursor = last + 1;
        foreach (string field in new[] { "label", "value1", "value2" })
        {
            code.Insert(cursor++, new CodeInstruction(OpCodes.Ldarg_0));
            code.Insert(cursor++, new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(UIPerformancePanel), field)));
        }
        code.Insert(cursor, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ProfilerRuntimePatches), nameof(AppendRows))));
        return code;
    }

    private static void AppendRows(StringBuilder label, StringBuilder time, StringBuilder share)
    {
        double total = PerformanceMonitor.showCompleteEngineCost ? PerformanceMonitor.totalTimeCostsShowingComplete : PerformanceMonitor.totalTimeCostsShowing;
        ProfilerRegistry.AppendRows(label, time, share, total);
    }
}
