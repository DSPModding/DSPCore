using System.Text;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

// UIMainMenu overrides a protected lifecycle hook.
[HarmonyPatch(typeof(UIMainMenu), "_OnOpen")]
internal static class ConflictAlertRuntime
{
    private static bool shown;

    internal static void ResetForTests() => shown = false;

    [HarmonyPostfix]
    internal static void Postfix()
    {
        if (Application.isBatchMode) return;
        if (shown || UIDialogGroup.Instance == null) return;
        var conflicts = DspCore.Diagnostics.GetExclusiveDomainConflicts();
        if (conflicts.Count == 0) return;

        // UIMessageBox.Show dereferences the component created from this prefab without checking it.
        var prefab = Resources.Load<GameObject>("Prefabs/MessageBox VE");
        if (prefab == null || prefab.GetComponent<UIMessageBox>() == null) return;
        bool zh = Localization.isZHCN;
        var text = new StringBuilder(zh
            ? "以下模组声明了相同的独占域。请确认兼容性，或只启用其中一个模组。"
            : "These mods claim the same exclusive domain. Check compatibility or enable only one mod in each pair.");
        foreach (var pair in conflicts)
        {
            text.Append("\n\n").Append(pair.DomainId).Append("\n• ").Append(pair.First.Describe())
                .Append("\n• ").Append(pair.Second.Describe());
        }
        shown = true;
        UIMessageBox.Show(zh ? "DSPCore 模组冲突" : "DSPCore mod conflicts", text.ToString(), zh ? "确定" : "OK", UIMessageBox.WARNING);
    }
}
