using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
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
    private sealed class MatrixWindowState
    {
        internal int Version = -1;
        internal int Count = -1;
        internal readonly UIButton?[] ChangedButtons = new UIButton?[MatrixRegistry.MaxCount];
        internal readonly bool[] PreviousVisibility = new bool[MatrixRegistry.MaxCount];
        internal Action<int>? LateClickHandler;
        internal List<UIButton>? LateButtons;
    }

    private static readonly Func<UILabWindow, FactorySystem> GetFactorySystem = CreateFieldGetter<UILabWindow, FactorySystem>("factorySystem");
    private static readonly Func<UILabWindow, ItemProto[]> GetMatrixProtos = CreateFieldGetter<UILabWindow, ItemProto[]>("matrixProtos");
    private static readonly Func<UILabWindow, RecipeProto[]> GetMatrixRecipes = CreateFieldGetter<UILabWindow, RecipeProto[]>("matrixRecipes");
    private static readonly FieldInfo? MatrixProtosField = AccessTools.Field(typeof(UILabWindow), "matrixProtos");
    private static readonly FieldInfo? MatrixRecipesField = AccessTools.Field(typeof(UILabWindow), "matrixRecipes");
    private static readonly ConditionalWeakTable<UILabWindow, MatrixWindowState> WindowCaches = new ConditionalWeakTable<UILabWindow, MatrixWindowState>();

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILabWindow), "_OnCreate")]
    private static void OnCreatePostfix(UILabWindow __instance)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom) return;
        ExpandMatrixSlots(__instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UILabWindow), "_OnInit")]
    private static void OnInitPrefix()
    {
        MatrixRuntime.EnsureInitialized();
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILabWindow), "_OnInit")]
    private static IEnumerable<CodeInstruction> OnInitTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        FieldInfo? maincraft = AccessTools.Field(typeof(ItemProto), nameof(ItemProto.maincraft));
        MethodInfo? recipe = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.GetMatrixRecipe));
        if (maincraft == null || recipe == null)
            throw new InvalidOperationException("Missing UILabWindow._OnInit matrix recipe members.");
        var code = new List<CodeInstruction>(instructions);
        bool replaced = false;
        for (int i = 0; i < code.Count; i++)
        {
            if (code[i].opcode != OpCodes.Ldfld || !Equals(code[i].operand, maincraft)) continue;
            code[i].opcode = OpCodes.Call;
            code[i].operand = recipe;
            replaced = true;
        }
        if (!replaced) throw new InvalidOperationException("UILabWindow._OnInit maincraft access not found.");
        return code;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILabWindow), "_OnInit")]
    private static void OnInitPostfix(UILabWindow __instance)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom) return;
        RebuildMatrixProtoCache(__instance);
        ExpandMatrixSlots(__instance);
        MatrixWindowState state = GetWindowState(__instance);
        state.Version = Matrices.Version;
        state.Count = MatrixRuntime.Count;
    }

    [HarmonyPrefix]
    [HarmonyPriority(Priority.Last)]
    [HarmonyPatch(typeof(UILabWindow), "_OnUpdate")]
    private static void OnUpdatePrefix(UILabWindow __instance)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom) return;
        EnsureWindowMatrixCache(__instance);
        EnsureLabResearchArrays(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILabWindow), "_OnUpdate")]
    private static void OnUpdatePostfix(UILabWindow __instance)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom) return;
        UpdateExtraMatrixSlots(__instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UILabWindow), "_OnUnregEvent")]
    private static void OnUnregEventPrefix(UILabWindow __instance)
    {
        if (!WindowCaches.TryGetValue(__instance, out MatrixWindowState? state)) return;
        if (state.LateClickHandler != null && state.LateButtons != null)
        {
            for (int i = 0; i < state.LateButtons.Count; i++)
            {
                UIButton? button = state.LateButtons[i];
                if (button != null) button.onClick -= state.LateClickHandler;
            }
        }
        state.LateButtons = null;
        state.LateClickHandler = null;
    }

    private static MatrixWindowState GetWindowState(UILabWindow window)
    {
        if (!WindowCaches.TryGetValue(window, out MatrixWindowState? state))
        {
            state = new MatrixWindowState();
            WindowCaches.Add(window, state);
        }
        return state;
    }

    private static void EnsureWindowMatrixCache(UILabWindow window)
    {
        MatrixWindowState state = GetWindowState(window);
        int count = MatrixRuntime.Count;
        UIButton[]? buttons = window.itemButtons;
        bool needsExpand = buttons != null && buttons.Length > 0 && buttons.Length < count;
        bool needsCache = state.Version != Matrices.Version || state.Count != count || NeedsMatrixCacheLength(window, count);
        if (!needsExpand && !needsCache) return;
        if (needsCache) RebuildMatrixProtoCache(window);
        ExpandMatrixSlots(window);
        state.Version = Matrices.Version;
        state.Count = count;
    }

    private static bool NeedsMatrixCacheLength(UILabWindow window, int count)
    {
        ItemProto?[]? protos = GetMatrixProtos(window);
        RecipeProto?[]? recipes = GetMatrixRecipes(window);
        return protos == null || recipes == null || protos.Length != count || recipes.Length != count;
    }

    private static void RebuildMatrixProtoCache(UILabWindow window)
    {
        int count = MatrixRuntime.Count;
        int[]? ids = LabComponent.matrixIds;
        var protos = new ItemProto?[count];
        var recipes = new RecipeProto?[count];
        for (int i = 0; i < count; i++)
        {
            int id = ids != null && i < ids.Length ? ids[i] : 0;
            ItemProto? proto = id > 0 ? LDB.items?.Select(id) : null;
            protos[i] = proto;
            recipes[i] = proto?.maincraft;
        }
        MatrixProtosField?.SetValue(window, protos);
        MatrixRecipesField?.SetValue(window, recipes);
    }

    private static void EnsureLabResearchArrays(UILabWindow window)
    {
        FactorySystem? factorySystem = GetFactorySystem(window);
        int labId = window.labId;
        if (factorySystem == null || factorySystem.labPool == null || labId <= 0 || labId >= factorySystem.labPool.Length) return;
        ref LabComponent lab = ref factorySystem.labPool[labId];
        if (lab.id != labId) return;
        MatrixRuntime.EnsureResearchArrays(ref lab);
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
            bool wireEvents = window.inited;
            for (int i = oldLength; i < count; i++)
            {
                GameObject clone = UnityEngine.Object.Instantiate(template, parent);
                clone.name = template.name + "_matrix_" + i;
                UIButton button = clone.GetComponent<UIButton>();
                window.itemButtons[i] = button;
                button.data = i;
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
                if (wireEvents) AttachLateClickHandler(window, button);
            }
        }

        RectTransform? rect = window.transform as RectTransform;
        if (rect != null) rect.sizeDelta = new Vector2(640f, 430f);
        Transform? lines = window.transform.Find("matrix-group/matrix/lines");
        if (lines != null) lines.gameObject.SetActive(false);

        PositionMatrixSlots(window, count);
        SwapPositions(window, 4, 5);
    }

    private static void AttachLateClickHandler(UILabWindow window, UIButton button)
    {
        MatrixWindowState state = GetWindowState(window);
        Action<int>? handler = state.LateClickHandler;
        if (handler == null)
        {
            MethodInfo? method = AccessTools.Method(typeof(UILabWindow), "OnItemButtonClick", new[] { typeof(int) });
            if (method == null) return;
            handler = (Action<int>)Delegate.CreateDelegate(typeof(Action<int>), window, method);
            state.LateClickHandler = handler;
        }
        button.onClick += handler;
        (state.LateButtons ??= new List<UIButton>()).Add(button);
    }

    internal static void PositionMatrixSlots(UILabWindow window, int count)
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
            var slot = RecipeSlotRuntime.LabSlot(i, count);
            rect.anchoredPosition = new Vector2(slot.X, slot.Y);
            rect.localScale = new Vector3(slot.Scale, slot.Scale, 1f);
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
        var state = GetWindowState(window);
        int end = Math.Min(buttons.Length, MatrixRuntime.Count);
        for (int i = MatrixRegistry.VanillaCount; i < end; i++)
        {
            UIButton button = buttons[i];
            if (button == null) continue;
            if (!matrixMode)
            {
                if (state.ChangedButtons[i] == button && button.gameObject.activeSelf != state.PreviousVisibility[i])
                    button.gameObject.SetActive(state.PreviousVisibility[i]);
                state.ChangedButtons[i] = null;
                continue;
            }
            bool enabled = i < icons.Length && icons[i] != null && icons[i].enabled;
            if (button.gameObject.activeSelf == enabled) continue;
            if (state.ChangedButtons[i] != button)
            {
                state.ChangedButtons[i] = button;
                state.PreviousVisibility[i] = button.gameObject.activeSelf;
            }
            button.gameObject.SetActive(enabled);
        }
    }

    private static Func<TObject, TField> CreateFieldGetter<TObject, TField>(string fieldName)
    {
        FieldInfo? field = AccessTools.Field(typeof(TObject), fieldName);
        var method = new DynamicMethod("Get_" + fieldName, typeof(TField), new[] { typeof(TObject) }, typeof(UILabWindowMatrixPatches).Module, true);
        ILGenerator il = method.GetILGenerator();
        if (field != null)
        {
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, field);
        }
        else il.Emit(OpCodes.Ldnull);
        il.Emit(OpCodes.Ret);
        return (Func<TObject, TField>)method.CreateDelegate(typeof(Func<TObject, TField>));
    }
}
