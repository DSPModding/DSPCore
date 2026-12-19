using System;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 研究站窗口的矩阵扩展：按已注册矩阵数量扩容矩阵槽位并排布网格，未注册自定义矩阵时保持原版界面。
/// Research lab window matrix extension: expands matrix slots to the registered matrix count and lays them out in a grid, keeping the vanilla UI when no custom matrix is registered.
/// </summary>
internal static class UILabWindowMatrixPatches
{
    private static readonly Func<UILabWindow, FactorySystem> GetFactorySystem = CreateFieldGetter<UILabWindow, FactorySystem>("factorySystem");

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILabWindow), "_OnCreate")]
    private static void OnCreatePostfix(UILabWindow __instance)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom) return;
        ExpandMatrixSlots(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILabWindow), "_OnUpdate")]
    private static void OnUpdatePostfix(UILabWindow __instance)
    {
        if (!MatrixRuntime.HasCustom) return;
        UpdateExtraMatrixSlots(__instance);
    }

    private static void ExpandMatrixSlots(UILabWindow window)
    {
        UIButton[]? buttons = window.itemButtons;
        if (buttons == null || buttons.Length == 0) return;

        int count = MatrixRuntime.Count;
        int oldLength = buttons.Length;
        if (oldLength < count)
        {
            Array.Resize(ref window.itemButtons, count);
            Array.Resize(ref window.itemIcons, count);
            Array.Resize(ref window.itemPercents, count);
            Array.Resize(ref window.itemLocks, count);
            Array.Resize(ref window.itemCountTexts, count);
            Array.Resize(ref window.itemIncs, count * 3);

            GameObject template = buttons[0].gameObject;
            Transform parent = template.transform.parent;
            for (int i = oldLength; i < count; i++)
            {
                GameObject clone = UnityEngine.Object.Instantiate(template, parent);
                clone.name = template.name + "_matrix_" + i;
                window.itemButtons[i] = clone.GetComponent<UIButton>();
                Transform icon = clone.transform.Find("icon");
                window.itemIcons[i] = icon.GetComponent<Image>();
                window.itemPercents[i] = clone.transform.Find("fg").GetComponent<Image>();
                window.itemLocks[i] = clone.transform.Find("locked").GetComponent<Image>();
                window.itemCountTexts[i] = clone.transform.Find("cnt-text").GetComponent<Text>();
                for (int j = 0; j < 3 && j < icon.childCount; j++)
                {
                    window.itemIncs[i * 3 + j] = icon.GetChild(j).GetComponent<Image>();
                }
                if (MatrixRuntime.TryGetColorRgba(i, out uint rgba) && window.itemPercents[i] != null)
                {
                    window.itemPercents[i].color = new Color32((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);
                }
            }
        }

        RectTransform? rect = window.transform as RectTransform;
        if (rect != null) rect.sizeDelta = new Vector2(640f, 430f);
        Transform? lines = window.transform.Find("matrix-group/matrix/lines");
        if (lines != null) lines.gameObject.SetActive(false);

        PositionMatrixSlots(window, count);
        SwapPositions(window, 4, 5);
    }

    private static Vector2 SlotPosition(int index, int count) => count <= 9
        ? new Vector2((index % 3 - 1) * 105f, (1 - index / 3) * 105f)
        : new Vector2((index % 3 - 1) * 105f, (1.5f - index / 3) * 86f);

    private static void PositionMatrixSlots(UILabWindow window, int count)
    {
        UIButton[]? buttons = window.itemButtons;
        if (buttons == null) return;
        int length = buttons.Length < count ? buttons.Length : count;
        for (int i = 0; i < length; i++)
        {
            UIButton button = buttons[i];
            if (button == null) continue;
            RectTransform? rect = button.gameObject.GetComponent<RectTransform>();
            if (rect == null) continue;
            rect.anchoredPosition = SlotPosition(i, count);
        }
    }

    private static void SwapPositions(UILabWindow window, int first, int second)
    {
        UIButton[]? buttons = window.itemButtons;
        if (buttons == null || first >= buttons.Length || second >= buttons.Length) return;
        if (buttons[first] == null || buttons[second] == null) return;
        RectTransform? a = buttons[first].gameObject.GetComponent<RectTransform>();
        RectTransform? b = buttons[second].gameObject.GetComponent<RectTransform>();
        if (a == null || b == null) return;
        (a.anchoredPosition, b.anchoredPosition) = (b.anchoredPosition, a.anchoredPosition);
    }

    private static void UpdateExtraMatrixSlots(UILabWindow window)
    {
        UIButton[]? buttons = window.itemButtons;
        Image[]? icons = window.itemIcons;
        if (buttons == null || icons == null) return;
        if (buttons.Length <= MatrixRegistry.VanillaCount) return;

        FactorySystem? factorySystem = GetFactorySystem(window);
        int labId = window.labId;
        if (factorySystem == null || labId <= 0 || factorySystem.labPool == null || labId >= factorySystem.labPool.Length) return;
        bool matrixMode = factorySystem.labPool[labId].matrixMode;

        for (int i = MatrixRegistry.VanillaCount; i < buttons.Length; i++)
        {
            UIButton button = buttons[i];
            if (button == null) continue;
            if (matrixMode)
            {
                bool enabled = icons[i] != null && icons[i].enabled;
                if (button.gameObject.activeSelf != enabled) button.gameObject.SetActive(enabled);
                continue;
            }
            if (!button.gameObject.activeSelf) button.gameObject.SetActive(true);
            RectTransform? rect = button.gameObject.GetComponent<RectTransform>();
            if (rect == null) continue;
            var target = SlotPosition(i, MatrixRuntime.Count);
            if (rect.anchoredPosition != target) rect.anchoredPosition = target;
        }
    }

    private static Func<TObject, TField> CreateFieldGetter<TObject, TField>(string fieldName)
    {
        FieldInfo? field = AccessTools.Field(typeof(TObject), fieldName);
        var method = new DynamicMethod("Get_" + fieldName, typeof(TField), new[] { typeof(TObject) }, typeof(UILabWindowMatrixPatches).Module, true);
        ILGenerator il = method.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        if (field != null) il.Emit(OpCodes.Ldfld, field);
        else il.Emit(OpCodes.Ldnull);
        il.Emit(OpCodes.Ret);
        return (Func<TObject, TField>)method.CreateDelegate(typeof(Func<TObject, TField>));
    }
}
