using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

internal static class MegaStructureUi
{
    private const string Owner = "DSPCore.MegaStructures";

    private static Panel? editor, receiver, map;
    private static StarData? star, hover;
    private static bool visible;
    private static int editorRevision = -1, mapRevision = -1, editorVersion = -1, receiverVersion = -1;
    private static int editorLanguage = -1, receiverLanguage = -1, mapLanguage = -1;
    private static int generator, product;
    private static PlanetFactory? factory;
    private static UIPowerGeneratorWindow? receiverWindow;
    private static bool originalPowerButton, originalProductButton;
    private static Text? cursor;
    private static readonly Dictionary<string, bool> switches = new();
    private static Transform? cachedPowerDescRoot;
    private static Text? powerLabel1;
    private static string? vanillaLabel1, appliedLabel1;
    private static bool overridden1, appliedLegend4;
    private static MegaStructureDescriptor? editorEntry;
    private static Text? powerLabel2, powerLabel3, powerLabel4, powerCircleLabel;
    private static GameObject? powerLegend4;
    private static string? vanillaLabel2, vanillaLabel3, vanillaLabel4, vanillaCircleLabel;
    private static string? appliedLabel2, appliedLabel3, appliedLabel4, appliedCircleLabel;
    private static bool overridden2, overridden3, overridden4, overriddenCircle, overriddenLegend;
    private static bool vanillaLegend4Active = true;
    private static ResourceRegistry? localizedRegistry;
    private static Text? editorStatus, editorDescription, editorOverview, editorSphereInfo, editorPowerDesc;
    private static readonly List<EditorOptionRow> editorOptions = new();
    private static string? editorRejection;
    private static int editorRemoteRejectionSeen;
    private static bool editorRequestFailed;
    private static Text? receiverStatus;
    private static string? receiverRejection;
    private static int receiverRemoteRejectionSeen;
    private static bool receiverFailed;
    private static bool mapHoverErrorReported;

    private sealed class EditorOptionRow
    {
        internal MegaStructureDescriptor Option = null!;
        internal Text Label = null!;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameData), nameof(GameData.Destroy))]
    private static void Destroy(GameData __instance)
    {
        if (!ReferenceEquals(__instance, GameMain.data)) return;
        CloseEditor();
        CloseReceiver();
        CloseMap();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIDysonEditor), "_OnUpdate")]
    private static void Editor(UIDysonEditor __instance)
    {
        EnsureLocalized();
        var window = __instance;
        var selection = window != null ? window.selection : null;
        var selected = selection != null ? selection.viewStar : null;
        var controlPanel = window != null ? window.controlPanel : null;
        bool shown = controlPanel != null && controlPanel.gameObject != null && controlPanel.gameObject.activeInHierarchy;
        int language = CurrentLanguageId();
        bool sameTarget = selected == star && visible == shown;
        bool shouldShow = shown && selected != null && MegaStructures.Ordered.Length > 1;
        bool remoteChanged = MegaStructureSync.ReadRejection(ref editorRemoteRejectionSeen, 0, selected?.index ?? -1, 0, out var reason);
        if (remoteChanged)
        {
            editorRejection = reason;
            editorRequestFailed = false;
        }
        bool panelAlive = shouldShow ? editor != null && editor.Alive : editor == null;
        bool contentChanged = editorRevision != MegaStructures.Revision || editorVersion != MegaStructureRuntime.Version;
        bool languageChanged = editorLanguage != language;
        bool refresh = MegaStructureUiState.NeedsRefresh(sameTarget, panelAlive, contentChanged, languageChanged);
        if (!refresh && !remoteChanged) return;

        bool changed = !sameTarget;
        star = selected;
        visible = shown;
        editorRevision = MegaStructures.Revision;
        editorVersion = MegaStructureRuntime.Version;
        editorLanguage = language;
        if (changed) NotifyEditor(selected, shown);
        if (!shouldShow)
        {
            editorRejection = null;
            editorRequestFailed = false;
            CloseEditorPanel();
            return;
        }
        if (changed)
        {
            editorRejection = null;
            editorRequestFailed = false;
        }
        var selectedType = MegaStructureRuntime.At(selected!.index);
        var entry = selectedType.OpenEditor == null ? null : selectedType;
        bool structural = changed || editor == null || !editor.Alive || !CanReuseEditorOptions() ||
            !ReferenceEquals(editorEntry, entry) || (entry != null && languageChanged);
        editorEntry = entry;
        float scroll = sameTarget && editor != null && editor.Alive ? editor.ScrollOffset : 0f;
        if (structural)
        {
            Panel.Remove(ref editor);
            editorOptions.Clear();
            editorStatus = editorDescription = editorOverview = editorSphereInfo = editorPowerDesc = null;
            BuildEditor(window!, selected!, scroll);
        }
        else
        {
            var ordered = MegaStructures.Ordered;
            for (int i = 0; i < editorOptions.Count && i < ordered.Length; i++)
                editorOptions[i].Option = ordered[i];
            RefreshEditorPanel(window!, selected!);
        }
    }

    private static bool CanReuseEditorOptions()
    {
        var ordered = MegaStructures.Ordered;
        if (editorOptions.Count != ordered.Length) return false;
        for (int i = 0; i < ordered.Length; i++)
            if (!string.Equals(editorOptions[i].Option.Key, ordered[i].Key, StringComparison.Ordinal)) return false;
        return true;
    }

    private static void BuildEditor(UIDysonEditor window, StarData selected, float scroll)
    {
        if (window == null || window.transform == null) return;
        var panel = editor = new Panel(window.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), 0.36f);
        if (!panel.Alive)
        {
            Panel.Remove(ref editor);
            return;
        }
        editorStatus = panel.Row(string.Empty);
        editorDescription = panel.Row(string.Empty);
        editorOverview = panel.Row(string.Empty);
        editorSphereInfo = panel.Row(string.Empty);
        editorPowerDesc = panel.Row(string.Empty);
        if (editorEntry is { } entry)
        {
            panel.Row(TypeLabel(entry) + " ↗", () =>
            {
                if (!ReferenceEquals(panel, editor) || !ReferenceEquals(star, selected) ||
                    window == null || window.selection == null || window.selection.viewDysonSphere is not { } target ||
                    !ReferenceEquals(target.starData, selected) || !ReferenceEquals(entry, MegaStructureRuntime.ForSphere(target))) return;
                MegaStructureRuntime.OpenEditor(target);
            });
        }
        var ordered = MegaStructures.Ordered;
        for (int i = 0; i < ordered.Length; i++)
        {
            var option = ordered[i];
            var sprite = LoadIcon(option);
            int starIndex = selected.index;
            string key = option.Key;
            var label = panel.Row(string.Empty, () =>
            {
                if (!ReferenceEquals(panel, editor) || window == null || window.selection == null ||
                    !ReferenceEquals(window.selection.viewStar, selected) || GameMain.data?.galaxy?.stars is not { } stars ||
                    (uint)starIndex >= stars.Length || !ReferenceEquals(stars[starIndex], selected)) return;
                SelectEditorOption(starIndex, key);
            }, sprite);
            editorOptions.Add(new EditorOptionRow { Option = option, Label = label });
        }
        RefreshEditorPanel(window, selected);
        if (scroll > 0f) panel.RestoreScroll(scroll);
    }

    private static void RefreshEditorPanel(UIDysonEditor window, StarData selected)
    {
        if (editor == null || !editor.Alive) return;
        var type = MegaStructureRuntime.At(selected.index);
        string status = editorRejection ?? (editorRequestFailed ? MegaStructureUiText.RequestFailed : TypeLabel(type));
        editor.SetText(editorStatus, status);
        string description = string.IsNullOrEmpty(type.DescriptionKey) ? string.Empty : TranslateKey(type.DescriptionKey);
        editor.SetText(editorDescription, description, true);
        DysonSphere? sphere = null;
        var selection = window != null ? window.selection : null;
        if (selection != null) sphere = selection.viewDysonSphere;
        if (sphere != null && !ReferenceEquals(sphere.starData, selected)) sphere = null;
        string overview = sphere != null ? FormatText(type.FormatOverview, sphere, type.OwnerModGuid) : string.Empty;
        string sphereInfo = sphere != null ? FormatText(type.FormatSphereInfo, sphere, type.OwnerModGuid) : string.Empty;
        string powerDesc = sphere != null ? FormatText(type.FormatPowerDesc, sphere, type.OwnerModGuid) : string.Empty;
        editor.SetText(editorOverview, overview, true);
        editor.SetText(editorSphereInfo, sphereInfo, true);
        editor.SetText(editorPowerDesc, powerDesc, true);
        MegaStructurePowerLabels? labels = null;
        if (sphere != null) labels = FormatPowerLabels(type.FormatPowerLabels, sphere, type.OwnerModGuid);
        ApplyPowerLabels(window, labels);
        for (int i = 0; i < editorOptions.Count; i++)
        {
            var row = editorOptions[i];
            bool selectedOption = string.Equals(row.Option.Key, type.Key, StringComparison.Ordinal);
            editor.SetText(row.Label, MegaStructureUiState.ToggleLabel(selectedOption, TypeLabel(row.Option)));
        }
    }

    private static void SelectEditorOption(int starIndex, string key)
    {
        MegaStructureValidationResult result;
        try { result = MegaStructures.RequestAssign(starIndex, key); }
        catch (Exception ex)
        {
            Report(MegaStructureRuntime.At(starIndex).OwnerModGuid, ex);
            editorRejection = null;
            editorRequestFailed = true;
            UpdateEditorStatus();
            return;
        }
        if (result.Allowed)
        {
            editorRejection = null;
            editorRequestFailed = false;
        }
        else
        {
            string reason = MegaStructureUiState.ResolveFailure(result.Reason, string.Empty);
            if (reason.Length == 0)
            {
                editorRejection = null;
                editorRequestFailed = true;
            }
            else
            {
                editorRejection = reason;
                editorRequestFailed = false;
            }
        }
        UpdateEditorStatus();
    }

    private static void UpdateEditorStatus()
    {
        if (editor == null || !editor.Alive || editorStatus == null) return;
        var type = MegaStructureRuntime.At(star != null ? star.index : -1);
        string text = editorRejection ?? (editorRequestFailed ? MegaStructureUiText.RequestFailed : TypeLabel(type));
        editor.SetText(editorStatus, text);
    }

    private static void NotifyEditor(StarData? selected, bool shown)
    {
        try { MegaStructures.EditorStarChanged(selected, shown); }
        catch (Exception ex) { Report(Owner, ex); }
        var ordered = MegaStructures.Ordered;
        for (int i = 0; i < ordered.Length; i++)
        {
            var type = ordered[i];
            try { type.OnEditorStarChanged?.Invoke(selected, shown); }
            catch (Exception ex) { Report(type.OwnerModGuid, ex); }
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIDysonEditor), "_OnClose")]
    private static void CloseEditor()
    {
        if (visible || star != null) NotifyEditor(null, false);
        visible = false;
        star = null;
        editorRevision = -1;
        editorVersion = -1;
        editorLanguage = -1;
        editorRejection = null;
        editorRequestFailed = false;
        CloseEditorPanel();
    }

    private static void CloseEditorPanel()
    {
        RestorePowerLabels();
        ResetPowerDescRefs();
        Panel.Remove(ref editor);
        editorStatus = editorDescription = editorOverview = editorSphereInfo = editorPowerDesc = null;
        editorOptions.Clear();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIDEPowerDesc), nameof(UIDEPowerDesc.UpdateUI))]
    private static void PowerValues(UIDEPowerDesc __instance, DysonSphere? ___dysonSphere)
    {
        if (DSPGame.IsMenuDemo || ___dysonSphere == null) return;
        var type = MegaStructureRuntime.ForSphere(___dysonSphere);
        if (type.FormatPowerValues == null) return;
        try
        {
            if (type.FormatPowerValues(___dysonSphere) is not { } values ||
                !ReferenceEquals(type, MegaStructureRuntime.ForSphere(___dysonSphere))) return;
            SetValue(__instance.valueText1, values.Value1);
            SetValue(__instance.valueText2, values.Value2);
            SetValue(__instance.valueText3, values.Value3);
            SetValue(__instance.valueText4, values.Value4);
            SetValue(__instance.supplyRatioText, values.SupplyRatio);
        }
        catch (Exception ex) { Report(type.OwnerModGuid, ex); }
    }

    private static void SetValue(Text? text, string? value)
    {
        if (text != null && value != null && text.text != value) text.text = value;
    }

    private static void ApplyPowerLabels(UIDysonEditor? window, MegaStructurePowerLabels? labels)
    {
        RestorePowerLabels();
        if (!labels.HasValue) return;
        if (!EnsurePowerDescRefs(window)) return;
        var value = labels.Value;
        ApplyPowerLabel(powerLabel1, value.Label1, ref vanillaLabel1, ref appliedLabel1, ref overridden1);
        ApplyPowerLabel(powerLabel2, value.Label2, ref vanillaLabel2, ref appliedLabel2, ref overridden2);
        ApplyPowerLabel(powerLabel3, value.Label3, ref vanillaLabel3, ref appliedLabel3, ref overridden3);
        ApplyPowerLabel(powerLabel4, value.Label4, ref vanillaLabel4, ref appliedLabel4, ref overridden4);
        ApplyPowerLabel(powerCircleLabel, value.CircleLabel, ref vanillaCircleLabel, ref appliedCircleLabel, ref overriddenCircle);
        if (powerLegend4 != null && value.ShowLegend4.HasValue)
        {
            vanillaLegend4Active = powerLegend4.activeSelf;
            appliedLegend4 = value.ShowLegend4.Value;
            powerLegend4.SetActive(appliedLegend4);
            overriddenLegend = true;
        }
    }

    private static void ApplyPowerLabel(Text? label, string? value, ref string? vanilla, ref string? applied, ref bool overridden)
    {
        if (label == null || value == null)
        {
            overridden = false;
            applied = null;
            return;
        }
        vanilla = label.text ?? string.Empty;
        label.text = value;
        applied = value;
        overridden = true;
    }

    private static void RestorePowerLabels()
    {
        RestorePowerLabel(powerLabel1, ref vanillaLabel1, ref appliedLabel1, ref overridden1);
        RestorePowerLabel(powerLabel2, ref vanillaLabel2, ref appliedLabel2, ref overridden2);
        RestorePowerLabel(powerLabel3, ref vanillaLabel3, ref appliedLabel3, ref overridden3);
        RestorePowerLabel(powerLabel4, ref vanillaLabel4, ref appliedLabel4, ref overridden4);
        RestorePowerLabel(powerCircleLabel, ref vanillaCircleLabel, ref appliedCircleLabel, ref overriddenCircle);
        if (overriddenLegend)
        {
            if (powerLegend4 != null && powerLegend4.activeSelf == appliedLegend4) powerLegend4.SetActive(vanillaLegend4Active);
            overriddenLegend = false;
        }
    }

    private static void RestorePowerLabel(Text? label, ref string? vanilla, ref string? applied, ref bool overridden)
    {
        if (!overridden)
        {
            applied = null;
            return;
        }
        if (label != null && label.text == applied) label.text = vanilla;
        overridden = false;
        applied = null;
    }

    private static bool EnsurePowerDescRefs(UIDysonEditor? window)
    {
        var controlPanel = window != null ? window.controlPanel : null;
        var panelRoot = controlPanel != null ? controlPanel.transform : null;
        if (panelRoot == null) return false;
        var root = panelRoot.Find("inspector/sphere-group/power-desc");
        if (root == null) return false;
        if (ReferenceEquals(cachedPowerDescRoot, root)) return true;
        RestorePowerLabels();
        cachedPowerDescRoot = root;
        powerLabel1 = root.Find("label-1")?.GetComponent<Text>();
        powerLabel2 = root.Find("label-2")?.GetComponent<Text>();
        powerLabel3 = root.Find("label-3")?.GetComponent<Text>();
        powerLabel4 = root.Find("label-4")?.GetComponent<Text>();
        powerCircleLabel = root.Find("Graph/cons-circle/label-c")?.GetComponent<Text>();
        powerLegend4 = root.Find("label-4/legend-4")?.gameObject;
        vanillaLabel2 = vanillaLabel3 = vanillaLabel4 = vanillaCircleLabel = null;
        appliedLabel2 = appliedLabel3 = appliedLabel4 = appliedCircleLabel = null;
        overridden2 = overridden3 = overridden4 = overriddenCircle = overriddenLegend = false;
        vanillaLegend4Active = powerLegend4 == null || powerLegend4.activeSelf;
        return true;
    }

    private static void ResetPowerDescRefs()
    {
        cachedPowerDescRoot = null;
        editorEntry = null;
        powerLabel1 = powerLabel2 = powerLabel3 = powerLabel4 = powerCircleLabel = null;
        vanillaLabel1 = appliedLabel1 = null;
        overridden1 = false;
        powerLegend4 = null;
        vanillaLabel2 = vanillaLabel3 = vanillaLabel4 = vanillaCircleLabel = null;
        appliedLabel2 = appliedLabel3 = appliedLabel4 = appliedCircleLabel = null;
        overridden2 = overridden3 = overridden4 = overriddenCircle = overriddenLegend = false;
        vanillaLegend4Active = true;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIPowerGeneratorWindow), "_OnUpdate")]
    private static void Receiver(UIPowerGeneratorWindow __instance)
    {
        EnsureLocalized();
        var window = __instance;
        if (window == null) { CloseReceiver(); return; }
        int id = window.generatorId;
        var planetFactory = window.factory;
        var system = window.powerSystem;
        var planet = planetFactory != null ? planetFactory.planet : null;
        var planetStar = planet != null ? planet.star : null;
        if (id <= 0 || planetFactory == null || system == null || planet == null || planetStar == null ||
            id >= system.genCursor || system.genPool == null || id >= system.genPool.Length)
        {
            CloseReceiver();
            return;
        }
        ref var gen = ref system.genPool[id];
        var type = MegaStructureRuntime.At(planetStar.index);
        if (!gen.gamma || gen.id != id || type == MegaStructures.Vanilla)
        {
            CloseReceiver();
            return;
        }
        int language = CurrentLanguageId();
        bool windowChanged = receiverWindow != window;
        if (windowChanged)
        {
            CloseReceiver();
            receiverWindow = window;
            originalPowerButton = ModeButtonInteractable(window, true);
            originalProductButton = ModeButtonInteractable(window, false);
        }
        SetModeButtonInteractable(window, true, false);
        SetModeButtonInteractable(window, false, false);
        UpdateReceiverProductUi(window, gen.productId);

        bool sameTarget = !windowChanged && ReferenceEquals(factory, planetFactory) && generator == id && product == gen.productId;
        bool remoteChanged = MegaStructureSync.ReadRejection(ref receiverRemoteRejectionSeen, 1, planet.id, id, out var reason);
        if (remoteChanged)
        {
            receiverRejection = reason;
            receiverFailed = false;
        }
        bool contentChanged = receiverVersion != MegaStructureRuntime.Version;
        bool languageChanged = receiverLanguage != language;
        bool panelAlive = receiver != null && receiver.Alive;
        bool refresh = MegaStructureUiState.NeedsRefresh(sameTarget, panelAlive, contentChanged, languageChanged);
        if (!refresh && !remoteChanged) return;
        if (!refresh)
        {
            UpdateReceiverStatus(type, IsProductAllowed(type, product));
            return;
        }
        float scroll = !windowChanged && ReferenceEquals(factory, planetFactory) && generator == id &&
            receiver != null && receiver.Alive ? receiver.ScrollOffset : 0f;
        if (!sameTarget)
        {
            receiverFailed = false;
            receiverRejection = null;
        }
        receiverVersion = MegaStructureRuntime.Version;
        receiverLanguage = language;
        Panel.Remove(ref receiver);
        factory = planetFactory;
        generator = id;
        product = gen.productId;
        BuildReceiver(window, type, id, planet.id, scroll);
    }

    private static void UpdateReceiverProductUi(UIPowerGeneratorWindow window, int productId)
    {
        var icon = window.productIcon;
        var productButton = window.productUIButton;
        var unlockButton = window.productButton;
        if (productId > 0)
        {
            var proto = LDB.items != null ? LDB.items.Select(productId) : null;
            bool enabled = proto != null;
            var sprite = enabled ? proto!.iconSprite : null;
            bool unlocked = enabled && GameMain.history != null && GameMain.history.ItemUnlocked(productId);
            if (icon != null)
            {
                if (!ReferenceEquals(icon.sprite, sprite)) icon.sprite = sprite;
                if (icon.enabled != enabled) icon.enabled = enabled;
            }
            if (productButton != null && productButton.tips.itemId != productId)
                productButton.tips.itemId = productId;
            if (unlockButton != null && unlockButton.interactable != unlocked)
                unlockButton.interactable = unlocked;
        }
        else
        {
            if (icon != null && icon.enabled) icon.enabled = false;
            if (productButton != null && productButton.tips.itemId != 0)
                productButton.tips.itemId = 0;
            if (unlockButton != null && unlockButton.interactable)
                unlockButton.interactable = false;
        }
    }

    private static bool ModeButtonInteractable(UIPowerGeneratorWindow window, bool power)
    {
        var mode = power ? window.gammaMode1Button : window.gammaMode2Button;
        return mode == null || mode.button == null || mode.button.interactable;
    }

    private static void SetModeButtonInteractable(UIPowerGeneratorWindow window, bool power, bool value)
    {
        var mode = power ? window.gammaMode1Button : window.gammaMode2Button;
        if (mode != null && mode.button != null && mode.button.interactable != value)
            mode.button.interactable = value;
    }

    private static bool IsProductAllowed(MegaStructureDescriptor type, int item)
    {
        if (item == 0) return type.AllowPowerMode;
        try { return MegaStructureRuntime.Product(type, item) != null; }
        catch (Exception ex) { Report(type.OwnerModGuid, ex); return false; }
    }

    private static void BuildReceiver(UIPowerGeneratorWindow window, MegaStructureDescriptor type, int id, int planetId, float scroll)
    {
        if (window == null || window.transform == null) return;
        var panel = receiver = new Panel(window.transform, new Vector2(1, 1), new Vector2(0, 1), 0.8f);
        if (!panel.Alive)
        {
            Panel.Remove(ref receiver);
            return;
        }
        receiverStatus = panel.Row(string.Empty);
        bool allowed = IsProductAllowed(type, product);
        void Select(int target, int item)
        {
            bool ok;
            try { ok = MegaStructures.RequestReceiverProduct(planetId, target, item); }
            catch (Exception ex) { Report(type.OwnerModGuid, ex); ok = false; }
            receiverFailed = !ok;
            receiverRejection = null;
            UpdateReceiverStatus(type, IsProductAllowed(type, item));
        }
        if (type.AllowPowerMode)
            panel.Row(MegaStructureUiState.ToggleLabel(product == 0, MegaStructureUiText.PowerMode), () => Select(id, 0));
        var products = type.ReceiverProducts;
        if (products != null)
        {
            for (int i = 0; i < products.Count; i++)
            {
                var choice = products[i];
                if (choice == null) continue;
                int item;
                try { item = choice.Id; }
                catch (Exception ex) { Report(type.OwnerModGuid, ex); continue; }
                var proto = LDB.items != null ? LDB.items.Select(item) : null;
                if (proto == null) continue;
                int captured = item;
                string productLabel = string.IsNullOrEmpty(proto.name) ? captured.ToString() : proto.name;
                panel.Row(MegaStructureUiState.ToggleLabel(product == captured, productLabel), () => Select(id, captured), proto.iconSprite);
            }
        }
        UpdateReceiverStatus(type, allowed);
        if (allowed) panel.Row(MegaStructureUiText.ApplyPlanet, () => Select(0, product));
        if (scroll > 0f) panel.RestoreScroll(scroll);
    }

    private static void UpdateReceiverStatus(MegaStructureDescriptor type, bool allowed)
    {
        if (receiver == null || !receiver.Alive || receiverStatus == null) return;
        string text = !string.IsNullOrEmpty(receiverRejection) ? receiverRejection! :
            receiverFailed ? MegaStructureUiText.RequestFailed :
            !allowed ? MegaStructureUiText.IncompatibleMode : TypeLabel(type);
        receiver.SetText(receiverStatus, text);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIPowerGeneratorWindow), "_OnClose")]
    private static void CloseReceiver()
    {
        Panel.Remove(ref receiver);
        if (receiverWindow != null)
        {
            SetModeButtonInteractable(receiverWindow, true, originalPowerButton);
            SetModeButtonInteractable(receiverWindow, false, originalProductButton);
        }
        receiverWindow = null;
        originalPowerButton = false;
        originalProductButton = false;
        receiverStatus = null;
        receiverRejection = null;
        receiverFailed = false;
        receiverLanguage = -1;
        receiverVersion = -1;
        factory = null;
        generator = 0;
        product = 0;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIStarmap), "_OnUpdate")]
    private static void Starmap(UIStarmap __instance)
    {
        EnsureLocalized();
        var window = __instance;
        if (window == null) { CloseMap(); return; }
        if (MegaStructures.Toggles.Count == 0 && MegaStructures.Cursor.Count == 0)
        {
            if (map != null) CloseMap();
            return;
        }
        int language = CurrentLanguageId();
        bool panelAlive = map != null && map.Alive;
        bool contentChanged = mapRevision != MegaStructures.Revision;
        bool languageChanged = mapLanguage != language;
        if (!panelAlive || contentChanged || languageChanged)
        {
            float scroll = panelAlive ? map!.ScrollOffset : 0f;
            BuildMap(window);
            if (panelAlive && map != null) map.RestoreScroll(scroll);
        }
        if (map == null || !map.Alive || cursor == null)
        {
            if (map != null) CloseMap();
            return;
        }
        StarData? target = null;
        try
        {
            var hoverStar = window.mouseHoverStar;
            if (hoverStar != null) target = hoverStar.star;
            if (target == null)
            {
                var hoverPlanet = window.mouseHoverPlanet;
                if (hoverPlanet != null && hoverPlanet.planet != null) target = hoverPlanet.planet.star;
            }
            mapHoverErrorReported = false;
        }
        catch (Exception ex)
        {
            if (!mapHoverErrorReported)
            {
                mapHoverErrorReported = true;
                Report(Owner, ex);
            }
            target = null;
        }
        if (target == hover) return;
        hover = target;
        string text = string.Empty;
        if (target != null)
        {
            try
            {
                var formats = MegaStructures.Cursor.Values;
                foreach (var format in formats)
                {
                    string? line;
                    try { line = format(target); }
                    catch (Exception ex) { Report(Owner, ex); continue; }
                    if (!string.IsNullOrEmpty(line)) text += (text.Length == 0 ? string.Empty : "\n") + line;
                }
            }
            catch (Exception ex)
            {
                Report(Owner, ex);
            }
        }
        map.SetText(cursor, text);
    }

    private static void BuildMap(UIStarmap window)
    {
        CloseMap();
        if (window == null || window.transform == null) return;
        mapRevision = MegaStructures.Revision;
        mapLanguage = CurrentLanguageId();
        var panel = map = new Panel(window.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), 0.5f);
        if (!panel.Alive)
        {
            Panel.Remove(ref map);
            return;
        }
        foreach (var pair in MegaStructures.Toggles)
        {
            string key = pair.Key;
            string label = TranslateKey(string.IsNullOrEmpty(pair.Value.Label) ? key : pair.Value.Label);
            switches.TryGetValue(key, out bool on);
            bool state = on;
            Text text = null!;
            text = panel.Row(MegaStructureUiState.ToggleLabel(state, label), () =>
            {
                bool next = !state;
                try { pair.Value.Change(next); }
                catch (Exception ex) { Report(Owner, ex); return; }
                state = next;
                switches[key] = state;
                if (text != null) panel.SetText(text, MegaStructureUiState.ToggleLabel(state, label));
            });
        }
        cursor = panel.Row(string.Empty);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UIStarmap), "_OnClose")]
    private static void CloseMap()
    {
        Panel.Remove(ref map);
        cursor = null;
        hover = null;
        mapRevision = -1;
        mapLanguage = -1;
        mapHoverErrorReported = false;
    }

    private static Sprite? LoadIcon(MegaStructureDescriptor option)
    {
        try
        {
            if (!string.IsNullOrEmpty(option.IconPath))
            {
                var loaded = UnityEngine.Resources.Load<Sprite>(option.IconPath);
                if (loaded != null) return loaded;
            }
            if (option.IconId > 0)
            {
                var items = LDB.items;
                return items != null ? items.Select(option.IconId)?.iconSprite : null;
            }
        }
        catch (Exception ex)
        {
            Report(option.OwnerModGuid, ex);
        }
        return null;
    }

    private static string FormatText(Func<DysonSphere, string>? format, DysonSphere sphere, string owner)
    {
        if (format == null) return string.Empty;
        try { return format(sphere) ?? string.Empty; }
        catch (Exception ex) { Report(owner, ex); return string.Empty; }
    }

    private static MegaStructurePowerLabels? FormatPowerLabels(Func<DysonSphere, MegaStructurePowerLabels?>? format, DysonSphere sphere, string owner)
    {
        if (format == null) return null;
        try { return format(sphere); }
        catch (Exception ex) { Report(owner, ex); return null; }
    }

    private static string TypeLabel(MegaStructureDescriptor type) =>
        ReferenceEquals(type, MegaStructures.Vanilla)
            ? MegaStructureUiText.Vanilla
            : TranslateKey(string.IsNullOrEmpty(type.DisplayNameKey) ? type.Key : type.DisplayNameKey);

    private static string TranslateKey(string? key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        try { return key!.Translate(); }
        catch (Exception ex) { Report(Owner, ex); return key!; }
    }

    private static int CurrentLanguageId()
    {
        try
        {
            var current = Localization.CurrentLanguage;
            if (current != null && current.lcId > 0) return current.lcId;
            return Localization.CurrentLanguageLCID;
        }
        catch
        {
            return 0;
        }
    }

    private static void EnsureLocalized()
    {
        try
        {
            var registry = DspCore.Resources;
            if (ReferenceEquals(localizedRegistry, registry)) return;
            MegaStructureUiText.RegisterBuiltInLocalizations();
            localizedRegistry = registry;
        }
        catch (Exception ex)
        {
            Report(Owner, ex);
        }
    }

    private static void Report(string? owner, Exception ex)
    {
        try { DspCore.Errors.ReportException(string.IsNullOrWhiteSpace(owner) ? Owner : owner!, ex); }
        catch { }
    }

    private sealed class Panel
    {
        private sealed class RowEntry
        {
            internal RectTransform Row = null!;
            internal Text Label = null!;
            internal bool Visible = true;
        }

        private readonly RectTransform root, content;
        private readonly Font? font;
        private readonly float maxHeight;
        private readonly List<RowEntry> rows = new();
        private float height;

        private static RectTransform Child(string name, Transform parent)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.layer = parent.gameObject.layer;
            node.transform.SetParent(parent, false);
            return (RectTransform)node.transform;
        }

        internal bool Alive => root != null;
        internal float ScrollOffset => content != null ? content.anchoredPosition.y : 0f;

        internal Panel(Transform parent, Vector2 anchor, Vector2 pivot, float fraction)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            var bounds = parent is RectTransform rect ? rect.rect : new Rect(0, 0, 360, 400);
            maxHeight = Mathf.Max(80, bounds.height * fraction);
            var sample = parent.GetComponentInChildren<Text>(true);
            font = sample != null ? sample.font : null;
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
            content.anchoredPosition = Vector2.zero;
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = root;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32;
        }

        internal Text Row(string label, Action? click = null, Sprite? icon = null)
        {
            var row = Child("Row", content);
            row.anchorMin = new Vector2(0, 1);
            row.anchorMax = new Vector2(1, 1);
            row.pivot = new Vector2(0.5f, 1);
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
                var imageGraphic = image.gameObject.AddComponent<Image>();
                imageGraphic.sprite = icon;
                imageGraphic.raycastTarget = false;
            }
            var rect = Child("Label", row);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(icon == null ? 10 : 36, 0);
            rect.offsetMax = new Vector2(-8, 0);
            var text = rect.gameObject.AddComponent<Text>();
            if (font != null) text.font = font;
            text.fontSize = 14;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.text = label ?? string.Empty;
            rows.Add(new RowEntry { Row = row, Label = text });
            Layout();
            return text;
        }

        internal void SetText(Text? text, string? value, bool hideWhenEmpty = false)
        {
            if (text == null) return;
            RowEntry? entry = null;
            for (int i = 0; i < rows.Count; i++)
                if (ReferenceEquals(rows[i].Label, text)) { entry = rows[i]; break; }
            string next = value ?? string.Empty;
            if (entry == null)
            {
                if (text.text != next) text.text = next;
                return;
            }
            bool visible = !hideWhenEmpty || next.Length != 0;
            bool changed = false;
            if (entry.Visible != visible)
            {
                entry.Visible = visible;
                if (entry.Row != null) entry.Row.gameObject.SetActive(visible);
                changed = true;
            }
            if (visible && entry.Label != null && entry.Label.text != next)
            {
                entry.Label.text = next;
                changed = true;
            }
            if (changed) Layout();
        }

        internal void RestoreScroll(float offset)
        {
            if (content == null) return;
            float viewport = Mathf.Min(maxHeight, height);
            float clamped = MegaStructureUiState.ClampScroll(offset, height, viewport);
            if (!Mathf.Approximately(content.anchoredPosition.y, clamped))
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, clamped);
        }

        private void Layout()
        {
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                var entry = rows[i];
                if (!entry.Visible || entry.Row == null || entry.Label == null) continue;
                float rowHeight = Mathf.Max(32f, entry.Label.preferredHeight + 10f);
                var size = new Vector2(-4f, rowHeight);
                if (entry.Row.sizeDelta != size) entry.Row.sizeDelta = size;
                var position = new Vector2(0f, -y);
                if (entry.Row.anchoredPosition != position) entry.Row.anchoredPosition = position;
                y += rowHeight + 2f;
            }
            height = y;
            float viewport = Mathf.Min(maxHeight, height);
            if (root != null)
            {
                var rootSize = new Vector2(root.sizeDelta.x, viewport);
                if (root.sizeDelta != rootSize) root.sizeDelta = rootSize;
            }
            if (content != null)
            {
                var contentSize = new Vector2(0f, height);
                if (content.sizeDelta != contentSize) content.sizeDelta = contentSize;
                float clamped = MegaStructureUiState.ClampScroll(content.anchoredPosition.y, height, viewport);
                if (!Mathf.Approximately(content.anchoredPosition.y, clamped))
                    content.anchoredPosition = new Vector2(content.anchoredPosition.x, clamped);
            }
        }

        internal static void Remove(ref Panel? panel)
        {
            if (panel != null && panel.root != null)
            {
                panel.root.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(panel.root.gameObject);
            }
            panel = null;
        }
    }
}
