using System;
using System.Linq;
using System.Text;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

[HarmonyPatch]
internal static class ConflictAlertRuntime
{
    private static bool shown;

    internal static void ResetForTests() => shown = false;

    [HarmonyPostfix, HarmonyPatch(typeof(UIMainMenu), "_OnOpen")]
    internal static void Postfix()
    {
        if (Application.isBatchMode) return;
        if (!shown) CheckEntry();
    }

    // Stop the UI before it locks its buttons. Direct callers also go through the game entry points.
    [HarmonyPrefix, HarmonyPatch(typeof(UIMainMenu), "OnNewGameButtonClick")]
    [HarmonyPatch(typeof(UIMainMenu), "OnContinueButtonClick")]
    [HarmonyPatch(typeof(UILoadGameWindow), "DoLoadSelectedGame")]
    [HarmonyPatch(typeof(DSPGame), nameof(DSPGame.StartGame), new[] { typeof(GameDesc) })]
    [HarmonyPatch(typeof(DSPGame), nameof(DSPGame.StartGame), new[] { typeof(string) })]
    [HarmonyPatch(typeof(DSPGame), nameof(DSPGame.StartGameSkipPrologue))]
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
            if (plugin.Dependencies.Any(d => d.DependencyGUID == DSPCorePlugin.PluginGuid) ||
                assembly?.GetReferencedAssemblies().Any(a => a.Name == "DSPCore") == true)
                details.AppendLine().Append(plugin.Metadata.Name).Append(" (").Append(guid).Append(zh
                    ? ") 未绑定 DSPCore，请更新该模组。" : ") has not bound to DSPCore. Update this mod.");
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
