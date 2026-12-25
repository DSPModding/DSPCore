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
    private static readonly Dictionary<object, List<TabButtonBinding>> Bindings = new();
    private static readonly Dictionary<object, TabAttachment> Attachments = new();
    private static int attachedTabsVersion = -1;

    internal static void Reset()
    {
        Bindings.Clear();
        Attachments.Clear();
        attachedTabsVersion = -1;
    }

    internal static bool EnsureProjected(object owner, int slot)
    {
        switch (owner)
        {
            case UIItemPicker items: AttachToItemPicker(items); break;
            case UIRecipePicker recipes: AttachToRecipePicker(recipes); break;
            case UIReplicatorWindow window: AttachToReplicator(window); break;
            default: return false;
        }
        return Bindings.TryGetValue(owner, out var buttons) &&
            buttons.Exists(binding => binding.Type == slot && binding.Button != null);
    }

    public static void Update()
    {
        var version = DspCore.Tabs.Version;
        if (version == attachedTabsVersion)
        {
            return;
        }

        attachedTabsVersion = version;
        if (Attachments.Count == 0)
        {
            return;
        }

        var owners = new List<object>(Attachments.Keys);
        for (var i = 0; i < owners.Count; i++)
        {
            var owner = owners[i];
            if (owner is UnityEngine.Object unityOwner && unityOwner == null)
            {
                RemoveAttachment(owner);
                continue;
            }

            if (Attachments.TryGetValue(owner, out var attachment))
            {
                BuildBindings(owner, attachment);
            }
        }
    }

    public static void AttachToItemPicker(UIItemPicker picker)
    {
        if (picker == null) return;
        Attach(picker, picker.typeButton1, picker.typeButton2, picker.typeButton2, type => InvokeTypeClick(picker, type), new Vector2(70f, 0f));
    }

    public static void AttachToRecipePicker(UIRecipePicker picker)
    {
        if (picker == null) return;
        Attach(picker, picker.typeButton1, picker.typeButton2, picker.typeButton2, type => InvokeTypeClick(picker, type), new Vector2(70f, 0f));
    }

    public static void AttachToReplicator(UIReplicatorWindow window)
    {
        if (window == null) return;
        Attach(window, window.typeButton1, window.typeButton2, window.typeButton2, type => InvokeTypeClick(window, type), new Vector2(70f, 0f));
    }

    public static void AttachToLootFilter(UILootFilter window)
    {
        if (window == null || window.typeButton3 == null) return;
        Attach(window, window.typeButton2, window.typeButton3, window.typeButton3, type => InvokeTypeClick(window, -type),
            new Vector2(70f, 0f), slot => -slot);
    }

    public static void AttachToSignalPicker(UISignalPicker picker)
    {
        if (picker == null) return;
        var anchor1 = picker.typeButton7 != null ? picker.typeButton7 : picker.typeButton1;
        var anchor2 = picker.typeButton8 != null ? picker.typeButton8 : picker.typeButton2;
        var template = picker.typeButton2 != null ? picker.typeButton2 : anchor2;
        Attach(picker, anchor1, anchor2, template, type => InvokeTypeClick(picker, PickerTabRouting.SignalType(type)),
            new Vector2(70f, 0f), PickerTabRouting.SignalType);
    }

    public static void AttachToSignalTagPicker(UISignalTagPicker picker)
    {
        if (picker == null) return;
        Attach(picker, picker.upgradeTab1Btn, picker.upgradeTab2Btn, picker.upgradeTab2Btn,
            type => InvokeTypeClick(picker, PickerTabRouting.SignalType(type)), new Vector2(48f, 0f), PickerTabRouting.SignalType);
    }

    public static void Select(object owner, int type)
    {
        if (!Bindings.TryGetValue(owner, out var bindings))
        {
            return;
        }

        Vector2 lootBase = default;
        Vector2 lootStep = new Vector2(70f, 0f);
        bool hasLootLayout = false;
        if (owner is UILootFilter loot && loot.typeButton3 != null)
        {
            var r3 = (RectTransform)loot.typeButton3.transform;
            lootBase = r3.anchoredPosition;
            if (loot.typeButton2 != null)
            {
                var delta = r3.anchoredPosition - ((RectTransform)loot.typeButton2.transform).anchoredPosition;
                if (delta.sqrMagnitude >= 1f) lootStep = delta;
            }
            hasLootLayout = true;
        }

        for (var i = 0; i < bindings.Count; i++)
        {
            var binding = bindings[i];
            if (binding.Button == null) continue;
            if (binding.Button.button != null)
            {
                binding.Button.button.interactable = type != binding.Type;
            }
            binding.Button.highlighted = type == binding.Type;
            if (hasLootLayout && owner is UILootFilter lootFilter)
            {
                binding.Button.gameObject.SetActive(lootFilter.typeButton3.gameObject.activeSelf);
                var rect = (RectTransform)binding.Button.transform;
                rect.anchoredPosition = lootBase + lootStep * binding.OffsetIndex;
            }
        }
    }

    private static void Attach(
        object owner,
        UIButton? anchor1,
        UIButton? anchor2,
        UIButton? template,
        Action<int> onClick,
        Vector2 fallbackStep,
        Func<int, int>? typeMapper = null)
    {
        if (owner == null || Attachments.ContainsKey(owner) || anchor2 == null || template == null)
        {
            return;
        }

        var hadAttachments = Attachments.Count > 0;
        var attachment = new TabAttachment(anchor1, anchor2, template, onClick, fallbackStep, typeMapper);
        Attachments[owner] = attachment;
        BuildBindings(owner, attachment);
        if (!hadAttachments)
        {
            attachedTabsVersion = DspCore.Tabs.Version;
        }
    }

    private static void BuildBindings(object owner, TabAttachment attachment)
    {
        if (Bindings.TryGetValue(owner, out var previous))
        {
            for (var i = 0; i < previous.Count; i++)
            {
                if (previous[i].Button != null)
                {
                    UnityEngine.Object.Destroy(previous[i].Button.gameObject);
                }
            }
        }

        var anchor2 = attachment.Anchor2;
        var template = attachment.Template;
        var parent = anchor2 != null ? anchor2.transform.parent : null;
        if (anchor2 == null || template == null || parent == null)
        {
            Bindings.Remove(owner);
            return;
        }

        var anchor1 = attachment.Anchor1;
        var anchor2Rect = anchor2.transform as RectTransform;
        if (anchor2Rect == null)
        {
            Bindings.Remove(owner);
            return;
        }
        var anchor1Rect = anchor1 != null ? anchor1.transform as RectTransform : null;
        var step = anchor1Rect != null ? anchor2Rect.anchoredPosition - anchor1Rect.anchoredPosition : attachment.FallbackStep;
        if (step.sqrMagnitude < 1f)
        {
            step = attachment.FallbackStep;
        }

        var bindings = new List<TabButtonBinding>();
        var offsetIndex = 1 + LegacyCoexistenceRuntime.GetExternalCustomTabCount();
        foreach (var registration in DspCore.Tabs.GetRegistrations())
        {
            var tab = registration.Descriptor;
            if (LegacyTabs.UsesOriginalButton(owner, registration.Slot.Value)) continue;
            if (tab == null)
            {
                continue;
            }

            var type = registration.Slot.Value;
            GameObject? buttonObject = null;
            try
            {
                var runtimeType = attachment.TypeMapper?.Invoke(type) ?? type;
                buttonObject = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
                buttonObject.name = "dspcore-tab-" + tab.Id;

                var rect = (RectTransform)buttonObject.transform;
                rect.anchorMin = anchor2Rect.anchorMin;
                rect.anchorMax = anchor2Rect.anchorMax;
                rect.pivot = anchor2Rect.pivot;
                rect.sizeDelta = anchor2Rect.sizeDelta;
                rect.localScale = anchor2Rect.localScale;
                rect.anchoredPosition = anchor2Rect.anchoredPosition + step * offsetIndex;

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
                uiButton.tips = new UIButton.TipSettings();
                var capturedType = type;
                uiButton.onClick += _ => attachment.OnClick(capturedType);

                ApplyTabLocalizerAndLabel(buttonObject, tab.Title);

                if (!string.IsNullOrWhiteSpace(tab.IconId))
                {
                    var iconImage = FindTabIconImage(buttonObject, uiButton);
                    var sprite = DspCore.Icons.TryGet(tab.IconId, out var icon) ? IconRuntime.ResolveSprite(icon) : null;
                    if (iconImage != null && sprite != null)
                    {
                        iconImage.sprite = sprite;
                    }
                    else if (tab.OwnerModGuid == LegacyPluginGuids.CommonApi)
                    {
                        buttonObject.SetActive(false);
                        UnityEngine.Object.Destroy(buttonObject);
                        continue;
                    }
                }

                bindings.Add(new TabButtonBinding(runtimeType, uiButton, offsetIndex));
                offsetIndex++;
            }
            catch (Exception ex)
            {
                if (buttonObject != null)
                {
                    UnityEngine.Object.Destroy(buttonObject);
                }
                DspCore.Errors.ReportException(tab.OwnerModGuid, ex,
                    new ErrorDiagnosticContext(Note: "TabRuntime.BuildBindings: " + tab.Id));
            }
        }

        Bindings[owner] = bindings;
    }

    private static void RemoveAttachment(object owner)
    {
        if (Bindings.TryGetValue(owner, out var bindings))
        {
            for (var i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].Button != null)
                {
                    UnityEngine.Object.Destroy(bindings[i].Button.gameObject);
                }
            }
        }

        Bindings.Remove(owner);
        Attachments.Remove(owner);
    }

    private static void ApplyTabLocalizerAndLabel(GameObject buttonObject, string titleKey)
    {
        var safeTitle = titleKey ?? string.Empty;
        var translated = safeTitle.Translate();
        var localizers = buttonObject.GetComponentsInChildren<Localizer>(true);
        for (var i = 0; i < localizers.Length; i++)
        {
            var localizer = localizers[i];
            if (localizer == null) continue;
            if (localizer.GetComponent<Text>() != null)
            {
                localizer.stringKey = safeTitle;
                localizer.translation = translated;
                localizer.xParamKey = string.Empty;
                localizer.yParamKey = string.Empty;
                localizer.wParamKey = string.Empty;
                localizer.hParamKey = string.Empty;
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(localizer);
            }
        }

        var label = buttonObject.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.text = translated;
        }
    }

    private static Image? FindTabIconImage(GameObject buttonObject, UIButton uiButton)
    {
        var images = buttonObject.GetComponentsInChildren<Image>(true);
        Image? firstNonBgChild = null;
        Image? firstAnyChild = null;
        for (var i = 0; i < images.Length; i++)
        {
            var image = images[i];
            if (image == null || image.gameObject == buttonObject) continue;
            var name = image.gameObject.name;
            if (name.IndexOf("icon", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return image;
            }

            firstAnyChild ??= image;
            if (firstNonBgChild == null && !IsBackgroundImageName(name))
            {
                firstNonBgChild = image;
            }
        }

        if (uiButton.transitions != null)
        {
            for (var i = 0; i < uiButton.transitions.Length; i++)
            {
                if (uiButton.transitions[i].target is Image targetImage &&
                    targetImage != null &&
                    targetImage.gameObject != buttonObject &&
                    !IsBackgroundImageName(targetImage.gameObject.name))
                {
                    return targetImage;
                }
            }
        }

        return firstNonBgChild ?? firstAnyChild ?? buttonObject.GetComponent<Image>();
    }

    private static bool IsBackgroundImageName(string name)
    {
        return name.IndexOf("bg", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("back", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("border", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("frame", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("sel", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("high", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("glow", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void InvokeTypeClick(object owner, int type)
    {
        AccessTools.Method(owner.GetType(), "OnTypeButtonClick")?.Invoke(owner, new object[] { type });
    }

    private sealed class TabAttachment
    {
        public TabAttachment(UIButton? anchor1, UIButton anchor2, UIButton template, Action<int> onClick, Vector2 fallbackStep, Func<int, int>? typeMapper)
        {
            Anchor1 = anchor1;
            Anchor2 = anchor2;
            Template = template;
            OnClick = onClick;
            FallbackStep = fallbackStep;
            TypeMapper = typeMapper;
        }

        public UIButton? Anchor1 { get; }

        public UIButton Anchor2 { get; }

        public UIButton Template { get; }

        public Action<int> OnClick { get; }

        public Vector2 FallbackStep { get; }

        public Func<int, int>? TypeMapper { get; }
    }

    private readonly struct TabButtonBinding
    {
        public TabButtonBinding(int type, UIButton button, int offsetIndex)
        {
            Type = type;
            Button = button;
            OffsetIndex = offsetIndex;
        }

        public int Type { get; }

        public UIButton Button { get; }

        public int OffsetIndex { get; }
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
