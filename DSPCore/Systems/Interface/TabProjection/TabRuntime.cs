using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DSPCore;

internal static class TabRuntime
{
    private const int SignalPickerCustomTypeOffset = 6;
    private static readonly Dictionary<object, List<TabButtonBinding>> Bindings = new();

    public static void AttachToItemPicker(UIItemPicker picker)
    {
        Attach(picker, picker.pickerTrans, picker.typeButton2, type => InvokeTypeClick(picker, type), -54f, -75f);
    }

    public static void AttachToRecipePicker(UIRecipePicker picker)
    {
        Attach(picker, picker.pickerTrans, picker.typeButton2, type => InvokeTypeClick(picker, type), -54f, -75f);
    }

    public static void AttachToReplicator(UIReplicatorWindow window)
    {
        Attach(window, window.recipeGroup, window.typeButton2, type => InvokeTypeClick(window, type), -95f, 50f);
    }

    public static void AttachToLootFilter(UILootFilter window)
    {
        if (window == null || window.typeButton3 == null) return;
        Attach(window, window.typeButton3.transform.parent, window.typeButton3, type => InvokeTypeClick(window, -type),
            17f, -40f, slot => -slot, 70f, 4);
    }

    public static void AttachToSignalPicker(UISignalPicker picker)
    {
        Attach(picker, picker.pickerTrans, picker.typeButton2, type => InvokeTypeClick(picker, ToSignalPickerType(type)), 156f, -75f, ToSignalPickerType);
    }

    public static void AttachToSignalTagPicker(UISignalTagPicker picker)
    {
        Attach(picker, picker.pickerTrans, picker.upgradeTab2Btn, type => InvokeTypeClick(picker, ToSignalPickerType(type)), -150f, 303f, ToSignalPickerType, 48f);
    }

    public static void Select(object owner, int type)
    {
        if (!Bindings.TryGetValue(owner, out var bindings))
        {
            return;
        }

        foreach (var binding in bindings)
        {
            binding.Button.button.interactable = type != binding.Type;
            binding.Button.highlighted = type == binding.Type;
            if (owner is UILootFilter loot)
            {
                binding.Button.gameObject.SetActive(loot.typeButton3.gameObject.activeSelf);
                var rect = (RectTransform)binding.Button.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, ((RectTransform)loot.typeButton3.transform).anchoredPosition.y);
            }
        }
    }

    private static void Attach(
        object owner,
        Transform parent,
        UIButton template,
        Action<int> onClick,
        float baseX,
        float y,
        Func<int, int>? typeMapper = null,
        float spacing = 70f,
        int startDisplayIndex = 3)
    {
        if (Bindings.ContainsKey(owner) || parent == null || template == null)
        {
            return;
        }

        var bindings = new List<TabButtonBinding>();
        var displayIndex = startDisplayIndex + LegacyCoexistenceRuntime.GetExternalCustomTabCount();
        foreach (var registration in DspCore.Tabs.GetRegistrations())
        {
            var tab = registration.Descriptor;
            var type = registration.Slot.Value;
            var runtimeType = typeMapper?.Invoke(type) ?? type;
            var buttonObject = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
            buttonObject.name = "dspcore-tab-" + tab.Id;
            buttonObject.transform.localPosition = new Vector3(baseX + spacing * (displayIndex - 1), y, 0f);
            displayIndex++;
            var uiButton = buttonObject.GetComponent<UIButton>();
            if (uiButton == null)
            {
                UnityEngine.Object.Destroy(buttonObject);
                continue;
            }

            var button = buttonObject.GetComponent<Button>() ?? buttonObject.AddComponent<Button>();
            button.onClick.RemoveAllListeners();
            uiButton.button = button;
            uiButton.data = runtimeType;
            button.onClick.AddListener((UnityAction)(() => onClick(type)));

            if (owner is UILootFilter) ((RectTransform)buttonObject.transform).anchoredPosition = new Vector2(baseX + spacing * (displayIndex - 2), y);
            var label = buttonObject.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.text = tab.Title.Translate();
            }

            if (DspCore.Icons.TryGet(tab.IconId, out var icon))
            {
                var image = buttonObject.GetComponentInChildren<Image>();
                var sprite = IconRuntime.ResolveSprite(icon);
                if (image != null && sprite != null)
                {
                    image.sprite = sprite;
                }
            }

            bindings.Add(new TabButtonBinding(runtimeType, uiButton));
        }

        Bindings[owner] = bindings;
    }

    private static int ToSignalPickerType(int tabSlot)
    {
        return tabSlot + SignalPickerCustomTypeOffset;
    }

    private static void InvokeTypeClick(object owner, int type)
    {
        AccessTools.Method(owner.GetType(), "OnTypeButtonClick")?.Invoke(owner, new object[] { type });
    }

    private readonly struct TabButtonBinding
    {
        public TabButtonBinding(int type, UIButton button)
        {
            Type = type;
            Button = button;
        }

        public int Type { get; }

        public UIButton Button { get; }
    }
}

internal static class TabRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(UIItemPicker), "_OnCreate")]
    private static void ItemPickerCreate(UIItemPicker __instance)
    {
        TabRuntime.AttachToItemPicker(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIItemPicker), "OnTypeButtonClick")]
    private static void ItemPickerType(UIItemPicker __instance, int type)
    {
        TabRuntime.Select(__instance, type);
    }

    [HarmonyPostfix]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(UIRecipePicker), "_OnCreate")]
    private static void RecipePickerCreate(UIRecipePicker __instance)
    {
        TabRuntime.AttachToRecipePicker(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIRecipePicker), "OnTypeButtonClick")]
    private static void RecipePickerType(UIRecipePicker __instance, int type)
    {
        TabRuntime.Select(__instance, type);
    }

    [HarmonyPostfix]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(UIReplicatorWindow), "_OnCreate")]
    private static void ReplicatorCreate(UIReplicatorWindow __instance)
    {
        TabRuntime.AttachToReplicator(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIReplicatorWindow), "OnTypeButtonClick")]
    private static void ReplicatorType(UIReplicatorWindow __instance, int type)
    {
        TabRuntime.Select(__instance, type);
    }

    [HarmonyPostfix]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(UISignalPicker), "_OnCreate")]
    private static void SignalPickerCreate(UISignalPicker __instance)
    {
        TabRuntime.AttachToSignalPicker(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UISignalPicker), "OnTypeButtonClick")]
    private static void SignalPickerType(UISignalPicker __instance, int type)
    {
        TabRuntime.Select(__instance, type);
    }

    [HarmonyPostfix]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(UISignalTagPicker), "_OnCreate")]
    private static void SignalTagPickerCreate(UISignalTagPicker __instance)
    {
        TabRuntime.AttachToSignalTagPicker(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UISignalTagPicker), "OnTypeButtonClick")]
    private static void SignalTagPickerType(UISignalTagPicker __instance, int type)
    {
        TabRuntime.Select(__instance, type);
    }

    [HarmonyPostfix]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(UILootFilter), "_OnCreate")]
    private static void LootFilterCreate(UILootFilter __instance)
    {
        TabRuntime.AttachToLootFilter(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UILootFilter), "OnTypeButtonClick")]
    private static void LootFilterType(UILootFilter __instance, int type)
    {
        TabRuntime.Select(__instance, type);
    }
}
