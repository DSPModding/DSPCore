using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace CommonAPI.Systems.ModLocalization;

internal sealed class ExtraLanguageData
{
    internal readonly Dictionary<string, string> _modStrings = new();
    internal readonly Dictionary<string, string> _stringsToEdit = new();
}

internal static class LocalizationModule
{
    internal static readonly Dictionary<int, ExtraLanguageData> extraDataEntires = new();
    internal static int OriginalCalls;

    internal static void RegisterTranslation(string key, string enTrans)
    {
        if (RunOriginal(MethodBase.GetCurrentMethod()!, key, enTrans)) OriginalCalls++;
    }

    internal static void RegisterTranslation(string key, string enTrans, string cnTrans, string frTrans)
    {
        if (RunOriginal(MethodBase.GetCurrentMethod()!, key, enTrans, cnTrans, frTrans)) OriginalCalls++;
    }

    private static bool RunOriginal(MethodBase target, params object[] args) =>
        Harmony.GetPatchInfo(target)?.Prefixes.Single().PatchMethod.Invoke(null, args) is not false;
}
