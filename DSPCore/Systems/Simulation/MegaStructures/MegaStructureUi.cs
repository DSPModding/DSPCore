using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

internal static class MegaStructureUi
{
    private static Panel? editor, receiver, map;
    private static StarData? star, hover;
    private static bool visible;
    private static int editorRevision = -1, mapRevision = -1, editorVersion = -1, receiverVersion = -1;
    private static int generator, product;
    private static PlanetFactory? factory;
    private static UIPowerGeneratorWindow? receiverWindow;
    private static bool originalPowerButton, originalProductButton;
    private static Text? cursor;
    private static readonly Dictionary<string, bool> switches = new();
    private static Transform? cachedPowerDescRoot;
    private static Text? powerLabel2, powerLabel3, powerLabel4, powerCircleLabel;
    private static GameObject? powerLegend4;
    private static string? vanillaLabel2, vanillaLabel3, vanillaLabel4, vanillaCircleLabel;
    private static bool vanillaLegend4Active = true;
    private static bool powerLabelsApplied;

    [HarmonyPostfix, HarmonyPatch(typeof(UIDysonEditor), "_OnUpdate")]
    private static void Editor(UIDysonEditor __instance)
    {
        var selected = __instance.selection.viewStar;
        bool shown = __instance.controlPanel.gameObject.activeInHierarchy;
        if (selected == star && visible == shown && editorRevision == MegaStructures.Revision && editorVersion == MegaStructureRuntime.Version) return;
        bool changed = selected != star || visible != shown;
        star = selected;
        visible = shown;
        editorRevision = MegaStructures.Revision;
        editorVersion = MegaStructureRuntime.Version;
        if (changed) NotifyEditor(star, shown);
        Panel.Remove(ref editor);
        if (!shown || selected == null || MegaStructures.Ordered.Length == 1)
        {
            RestorePowerLabels();
            return;
        }
        BuildEditor(__instance, selected);
    }

    private static void BuildEditor(UIDysonEditor window, StarData selected)
    {
        var type = MegaStructureRuntime.At(selected.index);
        var panel = editor = new Panel(window.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), 0.36f);
        var status = panel.Row(type.DisplayNameKey.Translate());
        if (!string.IsNullOrEmpty(type.DescriptionKey)) panel.Row(type.DescriptionKey!.Translate());
        var sphere = window.selection.viewDysonSphere;
        if (sphere != null)
        {
            panel.Info(type.FormatOverview?.Invoke(sphere));
            panel.Info(type.FormatSphereInfo?.Invoke(sphere));
            panel.Info(type.FormatPowerDesc?.Invoke(sphere));
            ApplyPowerLabels(window, type.FormatPowerLabels?.Invoke(sphere));
        }
        else
        {
            RestorePowerLabels();
        }
        foreach (var option in MegaStructures.Ordered)
        {
            var sprite = !string.IsNullOrEmpty(option.IconPath) ? Resources.Load<Sprite>(option.IconPath) :
                option.IconId > 0 ? LDB.items.Select(option.IconId)?.iconSprite : null;
            panel.Row((option == type ? "✓  " : "") + option.DisplayNameKey.Translate(), () =>
            {
                var result = MegaStructures.RequestAssign(selected.index, option.Key);
                if (!result.Allowed) status.text = result.Reason ?? "请求失败 / Request failed";
            }, sprite);
        }
    }

    private static void NotifyEditor(StarData? selected, bool shown)
    {
        MegaStructures.EditorStarChanged(selected, shown);
        foreach (var type in MegaStructures.Ordered) type.OnEditorStarChanged?.Invoke(selected, shown);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIDysonEditor), "_OnClose")]
    private static void CloseEditor()
    {
        if (visible || star != null) NotifyEditor(null, false);
        visible = false;
        star = null;
        editorRevision = -1;
        RestorePowerLabels();
        Panel.Remove(ref editor);
    }

    private static void ApplyPowerLabels(UIDysonEditor window, MegaStructurePowerLabels? labels)
    {
        if (!labels.HasValue)
        {
            RestorePowerLabels();
            return;
        }

        if (!EnsurePowerDescRefs(window))
        {
            return;
        }

        var value = labels.Value;
        if (powerLabel2 != null) powerLabel2.text = value.Label2 ?? vanillaLabel2 ?? powerLabel2.text;
        if (powerLabel3 != null) powerLabel3.text = value.Label3 ?? vanillaLabel3 ?? powerLabel3.text;
        if (powerLabel4 != null) powerLabel4.text = value.Label4 ?? vanillaLabel4 ?? powerLabel4.text;
        if (powerCircleLabel != null) powerCircleLabel.text = value.CircleLabel ?? vanillaCircleLabel ?? powerCircleLabel.text;
        if (powerLegend4 != null) powerLegend4.SetActive(value.ShowLegend4 ?? vanillaLegend4Active);
        powerLabelsApplied = true;
    }

    private static void RestorePowerLabels()
    {
        if (!powerLabelsApplied) return;
        powerLabelsApplied = false;
        if (powerLabel2 != null && vanillaLabel2 != null) powerLabel2.text = vanillaLabel2;
        if (powerLabel3 != null && vanillaLabel3 != null) powerLabel3.text = vanillaLabel3;
        if (powerLabel4 != null && vanillaLabel4 != null) powerLabel4.text = vanillaLabel4;
        if (powerCircleLabel != null && vanillaCircleLabel != null) powerCircleLabel.text = vanillaCircleLabel;
        if (powerLegend4 != null) powerLegend4.SetActive(vanillaLegend4Active);
    }

    private static bool EnsurePowerDescRefs(UIDysonEditor window)
    {
        var panelRoot = window?.controlPanel?.transform;
        if (panelRoot == null) return false;
        var root = panelRoot.Find("inspector/sphere-group/power-desc");
        if (root == null) return false;
        if (ReferenceEquals(cachedPowerDescRoot, root)) return true;

        cachedPowerDescRoot = root;
        powerLabel2 = root.Find("label-2")?.GetComponent<Text>();
        powerLabel3 = root.Find("label-3")?.GetComponent<Text>();
        powerLabel4 = root.Find("label-4")?.GetComponent<Text>();
        powerCircleLabel = root.Find("Graph/cons-circle/label-c")?.GetComponent<Text>();
        powerLegend4 = root.Find("label-4/legend-4")?.gameObject;
        vanillaLabel2 = powerLabel2?.text;
        vanillaLabel3 = powerLabel3?.text;
        vanillaLabel4 = powerLabel4?.text;
        vanillaCircleLabel = powerCircleLabel?.text;
        vanillaLegend4Active = powerLegend4 == null || powerLegend4.activeSelf;
        return true;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIPowerGeneratorWindow), "_OnUpdate")]
    private static void Receiver(UIPowerGeneratorWindow __instance)
    {
        var window = __instance;
        int id = window.generatorId;
        if (id <= 0 || window.factory == null || window.powerSystem == null || id >= window.powerSystem.genCursor) { CloseReceiver(); return; }
        ref var gen = ref window.powerSystem.genPool[id];
        var type = MegaStructureRuntime.At(window.factory.planet.star.index);
        if (!gen.gamma || gen.id != id || type == MegaStructures.Vanilla) { CloseReceiver(); return; }
        if (receiverWindow != window)
        {
            CloseReceiver();
            receiverWindow = window;
            originalPowerButton = window.gammaMode1Button.button.interactable;
            originalProductButton = window.gammaMode2Button.button.interactable;
        }
        window.gammaMode1Button.button.interactable = false;
        window.gammaMode2Button.button.interactable = false;
        if (gen.productId > 0)
        {
            var proto = LDB.items.Select(gen.productId);
            window.productIcon.sprite = proto?.iconSprite;
            window.productIcon.enabled = proto != null;
            window.productUIButton.tips.itemId = gen.productId;
            window.productButton.interactable = proto != null && GameMain.history.ItemUnlocked(gen.productId);
        }
        if (factory == window.factory && generator == id && product == gen.productId && receiverVersion == MegaStructureRuntime.Version) return;
        Panel.Remove(ref receiver);
        factory = window.factory;
        generator = id;
        product = gen.productId;
        receiverVersion = MegaStructureRuntime.Version;
        BuildReceiver(window, type, id, factory.planet.id);
    }

    private static void BuildReceiver(UIPowerGeneratorWindow window, MegaStructureDescriptor type, int id, int planet)
    {
        var panel = receiver = new Panel(window.transform, new Vector2(1, 1), new Vector2(0, 1), 0.8f);
        bool allowed = product == 0 ? type.AllowPowerMode : MegaStructureRuntime.Product(type, product) != null;
        var status = panel.Row(allowed ? type.DisplayNameKey.Translate() : "模式不匹配 / Incompatible mode");
        void Select(int target, int item)
        {
            if (!MegaStructures.RequestReceiverProduct(planet, target, item)) status.text = "请先清空产物 / Empty output first";
        }
        if (type.AllowPowerMode) panel.Row((product == 0 ? "✓  " : "") + "直接发电 / Power", () => Select(id, 0));
        foreach (var choice in type.ReceiverProducts)
        {
            int item = choice.Id;
            var proto = LDB.items.Select(item);
            if (proto != null) panel.Row((product == item ? "✓  " : "") + proto.name, () => Select(id, item), proto.iconSprite);
        }
        if (allowed) panel.Row("应用至全星球 / Apply to whole planet", () => Select(0, product));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIPowerGeneratorWindow), "_OnClose")]
    private static void CloseReceiver()
    {
        Panel.Remove(ref receiver);
        if (receiverWindow != null)
        {
            receiverWindow.gammaMode1Button.button.interactable = originalPowerButton;
            receiverWindow.gammaMode2Button.button.interactable = originalProductButton;
        }
        receiverWindow = null;
        factory = null;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIStarmap), "_OnUpdate")]
    private static void Starmap(UIStarmap __instance)
    {
        if (MegaStructures.Toggles.Count == 0 && MegaStructures.Cursor.Count == 0) return;
        if (mapRevision != MegaStructures.Revision)
        {
            BuildMap(__instance);
        }
        var target = __instance.mouseHoverStar?.star ?? __instance.mouseHoverPlanet?.planet?.star;
        if (target == hover) return;
        hover = target;
        cursor!.text = "";
        if (target == null) return;
        foreach (var format in MegaStructures.Cursor.Values)
        {
            var line = format(target);
            if (!string.IsNullOrEmpty(line)) cursor.text += (cursor.text.Length == 0 ? "" : "\n") + line;
        }
        map!.Resize(cursor);
    }

    private static void BuildMap(UIStarmap window)
    {
        CloseMap();
        mapRevision = MegaStructures.Revision;
        var panel = map = new Panel(window.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), 0.5f);
        foreach (var pair in MegaStructures.Toggles)
        {
            string label = pair.Value.Label.Translate();
            switches.TryGetValue(pair.Key, out bool on);
            Text text = null!;
            text = panel.Row((on ? "✓  " : "") + label, () =>
            {
                switches[pair.Key] = on = !on;
                text.text = (on ? "✓  " : "") + label;
                pair.Value.Change(on);
            });
        }
        cursor = panel.Row("");
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIStarmap), "_OnClose")]
    private static void CloseMap()
    {
        Panel.Remove(ref map);
        cursor = null;
        hover = null;
        mapRevision = -1;
    }

    private sealed class Panel
    {
        private readonly RectTransform root, content;
        private readonly Font font;
        private readonly float maxHeight;
        private float height;
        private static RectTransform Child(string name, Transform parent)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.layer = parent.gameObject.layer;
            node.transform.SetParent(parent, false);
            return (RectTransform)node.transform;
        }

        internal Panel(Transform parent, Vector2 anchor, Vector2 pivot, float fraction)
        {
            var bounds = ((RectTransform)parent).rect;
            maxHeight = Mathf.Max(80, bounds.height * fraction);
            font = parent.GetComponentInChildren<Text>(true).font;
            root = Child("DSPCore.MegaStructures", parent);
            root.anchorMin = root.anchorMax = anchor;
            root.pivot = pivot;
            root.sizeDelta = new Vector2(Mathf.Clamp(bounds.width * 0.24f, 264, 420), 0);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.08f, 0.13f, 0.96f);
            root.gameObject.AddComponent<RectMask2D>();
            content = Child("Content", root);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = root;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32;
        }

        internal void Info(string? text) { if (!string.IsNullOrEmpty(text)) Row(text!); }

        internal Text Row(string label, Action? click = null, Sprite? icon = null)
        {
            var row = Child("Row", content);
            row.anchorMin = new Vector2(0, 1);
            row.anchorMax = new Vector2(1, 1);
            row.pivot = new Vector2(0.5f, 1);
            row.anchoredPosition = new Vector2(0, -height);
            if (click != null)
            {
                var bg = row.gameObject.AddComponent<Image>();
                bg.color = new Color(0.09f, 0.34f, 0.45f, 0.9f);
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = bg;
                button.onClick.AddListener(() => click());
            }
            if (icon != null)
            {
                var image = Child("Icon", row);
                image.anchorMin = image.anchorMax = new Vector2(0, 0.5f);
                image.anchoredPosition = new Vector2(18, 0);
                image.sizeDelta = new Vector2(26, 26);
                image.gameObject.AddComponent<Image>().sprite = icon;
            }
            var rect = Child("Label", row);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(icon == null ? 10 : 36, 0);
            rect.offsetMax = new Vector2(-8, 0);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = 14;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.text = label;
            Resize(text);
            return text;
        }

        internal void Resize(Text text)
        {
            var row = (RectTransform)text.transform.parent;
            row.sizeDelta = new Vector2(-4, Mathf.Max(32, text.preferredHeight + 10));
            height = -row.anchoredPosition.y + row.sizeDelta.y + 2;
            root.sizeDelta = new Vector2(root.sizeDelta.x, Mathf.Min(maxHeight, height));
            content.sizeDelta = new Vector2(0, height);
        }

        internal static void Remove(ref Panel? panel)
        {
            if (panel != null && panel.root != null) UnityEngine.Object.Destroy(panel.root.gameObject);
            panel = null;
        }
    }
}
