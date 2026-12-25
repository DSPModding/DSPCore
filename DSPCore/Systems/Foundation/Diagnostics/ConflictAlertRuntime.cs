using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

[HarmonyPatch]
internal static class ConflictAlertRuntime
{
    private static bool shown;

    private static readonly HashSet<string> WarnedOptionalBindings = new(StringComparer.Ordinal);

    internal static void ResetForTests()
    {
        shown = false;
        WarnedOptionalBindings.Clear();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIMainMenu), "_OnOpen")]
    internal static void Postfix()
    {
        if (Application.isBatchMode) return;
        if (!shown) CheckEntry();
    }

    // Stop the UI before it locks its buttons. Direct callers also go through the game entry points.
    [HarmonyPrefix, HarmonyPatch(typeof(UIMainMenu), "OnNewGameButtonClick")]
    private static bool BeforeNewGame() => CheckEntry();

    [HarmonyPrefix, HarmonyPatch(typeof(UIMainMenu), "OnContinueButtonClick")]
    private static bool BeforeContinue() => CheckEntry();

    [HarmonyPrefix, HarmonyPatch(typeof(UILoadGameWindow), "DoLoadSelectedGame")]
    private static bool BeforeLoadSelected() => CheckEntry();

    // IsMenuDemo can still describe the previous world at the start of a real game.
    [HarmonyPrefix, HarmonyPatch(typeof(DSPGame), nameof(DSPGame.StartGame), new[] { typeof(GameDesc) })]
    private static bool BeforeStart() => CheckEntry();

    [HarmonyPrefix, HarmonyPatch(typeof(DSPGame), nameof(DSPGame.StartGame), new[] { typeof(string) })]
    private static bool BeforeLoad() => CheckEntry();

    [HarmonyPrefix, HarmonyPatch(typeof(DSPGame), nameof(DSPGame.StartGameSkipPrologue))]
    private static bool BeforeSkipPrologue() => CheckEntry();

    [HarmonyPrefix, HarmonyPatch(typeof(DSPGame), nameof(DSPGame.StartDemoGame), new[] { typeof(int) })]
    internal static bool BeforeDemo(int __0) => __0 < 0 || CheckEntry();

    internal static bool CheckEntry()
    {
        bool zh = !Application.isBatchMode && Localization.isZHCN;
        var details = new StringBuilder();
        var registry = DspCore.Diagnostics;
        foreach (var plugin in Chainloader.PluginInfos.Values)
        {
            string guid = plugin.Metadata.GUID;
            if (guid == DSPCorePlugin.PluginGuid) continue;
            var assembly = plugin.Instance?.GetType().Assembly;
            if (registry.HasBinding(guid, assembly)) continue;
            if (plugin.Dependencies.Any(d => d.DependencyGUID == DSPCorePlugin.PluginGuid &&
                (d.Flags & BepInDependency.DependencyFlags.HardDependency) != 0))
                details.AppendLine().Append(plugin.Metadata.Name).Append(" (").Append(guid).Append(zh
                    ? ") 未绑定 DSPCore，请更新该模组。" : ") has not bound to DSPCore. Update this mod.");
            else if ((plugin.Dependencies.Any(d => d.DependencyGUID == DSPCorePlugin.PluginGuid) ||
                      assembly?.GetReferencedAssemblies().Any(a => a.Name == "DSPCore") == true) &&
                     WarnedOptionalBindings.Add(guid))
                DspCore.Logger?.LogWarning($"{guid} references DSPCore without binding. Optional integrations may be inactive.");
        }
        foreach (var owner in registry.InconsistentBindings())
            details.AppendLine().Append(owner).Append(zh ? " 同一模组标识绑定到了不同程序集。" : " bound the same mod ID to different assemblies.");
        foreach (var pair in registry.GetExclusiveDomainConflicts())
        {
            string domain = pair.DomainId;
            if (zh && domain.Equals(ExclusiveDomains.VanillaOverhaul, StringComparison.OrdinalIgnoreCase)) domain = "原版整体重制";
            const string veinPrefix = "resource:vein:";
            if (domain.StartsWith(veinPrefix, StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(domain.Substring(veinPrefix.Length), out int id) && id is > 0 and < VeinRegistry.VanillaVeinTypeCount)
                domain = (zh ? "原版矿脉 " : "Vanilla vein ") + VeinRuntime.GetVanillaVeinName(id) + $" (#{id})";
            details.Append("\n\n").Append(domain).Append("\n• ").Append(pair.First.Describe()).Append("\n• ").Append(pair.Second.Describe());
        }
        foreach (var change in registry.GetVanillaMutationConflicts())
            details.Append("\n\n").Append(change.ProtoKind).Append(' ').Append(change.ProtoId).Append('.').Append(change.FieldName)
                .Append("\n• ").Append(change.FirstModGuid).Append("\n• ").Append(change.SecondModGuid);
        if (details.Length == 0) return true;

        string text = (zh ? "无法进入游戏。请更新缺少声明的模组，或每组冲突只保留一个模组后重启。" :
            "Cannot enter the game. Update undeclared mods or enable only one mod in each conflicting pair, then restart.") + details;
        DspCore.Logger?.LogError(text);
        if (Application.isBatchMode || UIDialogGroup.Instance == null) return false;
        var prefab = Resources.Load<GameObject>("Prefabs/MessageBox VE");
        if (prefab == null || prefab.GetComponent<UIMessageBox>() == null) return false;
        UIMessageBox.Show(zh ? "DSPCore 模组冲突" : "DSPCore mod conflicts", text, zh ? "确定" : "OK", UIMessageBox.WARNING);
        shown = true;
        return false;
    }
}
