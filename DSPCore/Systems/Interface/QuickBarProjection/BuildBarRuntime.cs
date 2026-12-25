using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DSPCore;

internal static class BuildBarRuntime
{
    private const int Category9MigrationCategory = 9;
    private const int Category9MigrationIndexA = 2;
    private const int Category9MigrationIndexB = 3;
    private static readonly FieldInfo? ProtosField = AccessTools.Field(typeof(UIBuildMenu), "protos");
    private static readonly FieldInfo? StaticLoadedField = AccessTools.Field(typeof(UIBuildMenu), "staticLoaded");
    private static readonly FieldInfo? CurrentCategoryField = AccessTools.Field(typeof(UIBuildMenu), "currentCategory");
    private static readonly Dictionary<BuildBarSlot, (ItemProto? Original, ItemProto? Applied)> ProjectedOverrides = new();
    private static readonly HashSet<int> IndexedItems = new();
    private static int appliedVersion = -1;
    private static int clearPressFrame = -1;
    private static readonly FieldInfo? ButtonPointerEnterField = AccessTools.Field(typeof(UIButton), "isPointerEnter");
    private static readonly Func<UIBuildMenu, int> CurrentCategoryGetter = BuildIntFieldGetter<UIBuildMenu>(CurrentCategoryField);
    private static readonly Func<UIButton, bool> ButtonPointerEnterGetter = BuildBoolFieldGetter<UIButton>(ButtonPointerEnterField);
    private static readonly Dictionary<RowButtonKey, UIButton> ExtendedButtons = new();
    private static readonly List<ExtendedButtonEntry> ExtendedEntries = new();
    private static UIBuildMenu? currentMenu;
    private static UIBuildMenu? ensuredMenu;
    private static int ensuredMaxRow = 1;
    private static int hotkeyRow = 1;
    private static int dispatchRow = 1, previousRow = 1, previousCategory;
    private static readonly List<int>?[] ExtraItems = new List<int>?[BuildBarRegistry.MaxExtendedCategory + 1];
    private static int hotkeyCategory;
    private static int visibleRows = 1;
    private static UIFunctionPanel? panel;
    private static float backgroundHeight, sandboxHeight;

    public static void Initialize()
    {
        DspCore.Saves.Register("DSPCore.BuildBar", new BuildBarSaveHandler(), CoreLoadOrder.Postload);
        DspCore.KeyBinds.Register(new KeyBindDescriptor(
            "ReassignBuildBar",
            DSPCorePlugin.PluginGuid,
            "DSPCore Build Bar Reassign",
            "LeftControl",
            CoreKeyAction.Hold,
            CanOverride: true,
            Callback: null));
        DspCore.KeyBinds.Register(new KeyBindDescriptor(
            "ClearBuildBar",
            DSPCorePlugin.PluginGuid,
            "DSPCore Build Bar Clear",
            "LeftAlt",
            CoreKeyAction.Hold,
            CanOverride: true,
            Callback: null));
        KeyBindRuntime.EnsureRegisteredToVanilla();
    }

    internal static void ResetForTests()
    {
        ProjectedOverrides.Clear();
        appliedVersion = -1;
        clearPressFrame = -1;
        ExtendedButtons.Clear();
        ExtendedEntries.Clear();
        currentMenu = null;
        ensuredMenu = null;
        ensuredMaxRow = 1;
        hotkeyRow = 1;
        dispatchRow = previousRow = 1;
        previousCategory = 0;
        hotkeyCategory = 0;
        visibleRows = 1;
        panel = null;
        backgroundHeight = 0f;
        sandboxHeight = 0f;
        IndexedItems.Clear();
        foreach (var items in ExtraItems) items?.Clear();
    }

    public static void OpenSlotEditor(BuildBarSlot slot)
    {
        DspCore.Pickers.Enqueue(() => new PickerSelection<ItemProto>(DSPCorePlugin.PluginGuid, PickerKind.Item)
            .ShowLocked()
            .OnSelected(item =>
            {
                if (item != null && item.ID > 0) SetPlayerOverrideAndRefresh(slot, item.ID);
            })
            .Open());
    }

    public static void ClearSlot(BuildBarSlot slot)
    {
        SetPlayerOverrideAndRefresh(slot, 0);
    }

    public static void UseDefault(BuildBarSlot slot)
    {
        DspCore.BuildBar.ClearPlayerOverride(slot);
        if (IsCategory9MigrationSlot(slot))
            DspCore.BuildBar.ClearPlayerOverride(OtherMigrationSlot(slot));
        RefreshBindings();
    }

    private static BuildBarSlot OtherMigrationSlot(BuildBarSlot slot) =>
        new(Category9MigrationCategory, 1, slot.Index == Category9MigrationIndexA ? Category9MigrationIndexB : Category9MigrationIndexA);

    private static void SetPlayerOverrideAndRefresh(BuildBarSlot slot, int itemId)
    {
        if (!DspCore.BuildBar.SetPlayerOverride(slot, itemId))
        {
            return;
        }
        if (IsCategory9MigrationSlot(slot)) DspCore.BuildBar.ClearPlayerOverride(OtherMigrationSlot(slot));

        RefreshBindings();
    }

    private static void RefreshBindings()
    {
        Apply();
        if (currentMenu != null)
        {
            EnsureExtendedRows(currentMenu);
            RefreshExtendedRows(currentMenu);
        }
    }

    internal static void CompleteLoading()
    {
        if (DspCore.BuildBar.CloseDeclarations()) Apply();
    }

    private static void PlaceGroups(ItemProto[,] protos)
    {
        var vanilla = new Dictionary<BuildBarSlot, int>();
        for (var category = 1; category <= BuildBarRegistry.MaxExtendedCategory; category++)
        for (var index = 1; index <= BuildBarRegistry.MaxButtonIndex; index++)
        {
            var slot = new BuildBarSlot(category, 1, index);
            if (!IsInVanillaBounds(protos, category, index)) vanilla[slot] = 0;
            else if (protos[category, index] is ItemProto item) vanilla[slot] = item.ID;
            else if (IsCategory9MigrationSlot(slot)) vanilla[slot] = 0;
        }
        DspCore.BuildBar.PlaceGroups(vanilla);
    }

    internal static bool CanProjectDefault(BuildBarSlot slot) =>
        StaticLoadedField?.GetValue(null) is true && ProtosField?.GetValue(null) is ItemProto[,] protos &&
        BuildBarRegistry.IsSupportedSlot(slot) && (slot.Row != 1 ||
            (!IsCategory9MigrationSlot(slot) && IsInVanillaBounds(protos, slot.Category, slot.Index)));

    internal static bool IsProjected(BuildBarSlot slot)
    {
        var effective = DspCore.BuildBar.GetEffectiveBindingsReadOnly();
        if (appliedVersion != DspCore.BuildBar.Version || !CanProjectDefault(slot)) return false;
        effective.TryGetValue(slot, out var id);
        if (slot.Row > 1) return id == 0 || ExtraItems[slot.Category]?.Contains(id) == true;
        var protos = (ItemProto[,])ProtosField!.GetValue(null)!;
        return (protos[slot.Category, slot.Index]?.ID ?? 0) == id;
    }

    public static void Apply() => ApplyProjection(retryFailed: true);

    private static void ApplyProjection(bool retryFailed)
    {
        if (ProtosField?.GetValue(null) is not ItemProto[,] protos)
        {
            DspCore.Logger?.LogWarning("UIBuildMenu.protos is not accessible; build bar runtime bridge skipped.");
            return;
        }

        // 原版加载静态表前先等待 StaticLoad，避免跳过其他原版槽位。
        if (StaticLoadedField?.GetValue(null) is false) return;
        if (retryFailed) DspCore.BuildBar.RetryFailedDeferredBindings();
        RestoreProjectedOverrides(protos);
        if (DspCore.BuildBar.NeedsLayout) PlaceGroups(protos);

        var overrides = DspCore.BuildBar.GetPlayerOverrides();
        var activeCategory9Index = GetCategory9ActiveIndex();
        var category9Override = ResolveCategory9Override(overrides, activeCategory9Index);
        foreach (var pair in overrides)
        {
            var slot = pair.Key;
            if (pair.Value != 0 || slot.Row != 1 || IsCategory9MigrationSlot(slot) || !IsInVanillaBounds(protos, slot.Category, slot.Index))
            {
                continue;
            }

            ProjectedOverrides[slot] = (protos[slot.Category, slot.Index], null);
            protos[slot.Category, slot.Index] = null!;
        }

        if (category9Override.IsCleared)
        {
            var slot = new BuildBarSlot(Category9MigrationCategory, 1, activeCategory9Index);
            ProjectedOverrides[slot] = (GetCategory9MigrationOriginal(protos), null);
            ClearCategory9MigrationSlots(protos);
        }

        IndexedItems.Clear();
        foreach (var items in ExtraItems) items?.Clear();
        var effectiveBindings = DspCore.BuildBar.GetEffectiveBindings();
        foreach (var binding in effectiveBindings)
        {
            var slot = binding.Key;
            var itemId = binding.Value;
            if (slot.Row != 1)
            {
                if (BuildBarRegistry.IsSupportedSlot(slot) && LDB.items.Select(itemId) != null)
                    (ExtraItems[slot.Category] ??= new List<int>()).Add(itemId);
                continue;
            }

            if (IsCategory9MigrationSlot(slot)) continue;
            if (!BuildBarRegistry.IsSupportedSlot(slot) || !IsInVanillaBounds(protos, slot.Category, slot.Index))
            {
                DspCore.Logger?.LogWarning($"Build bar slot category {slot.Category}, row {slot.Row}, index {slot.Index} is outside vanilla UIBuildMenu bounds.");
                continue;
            }

            var item = LDB.items.Select(itemId);
            if (item == null)
            {
                DspCore.Logger?.LogWarning($"Build bar item {itemId} does not exist in LDB.items.");
                continue;
            }

            if (overrides.ContainsKey(slot))
                ProjectedOverrides[slot] = (protos[slot.Category, slot.Index], item);
            else
                ProjectBuildIndex(item, slot.Category * 100 + slot.Index);
            protos[slot.Category, slot.Index] = item;
            DspCore.Logger?.LogInfo($"Applied build bar slot category {slot.Category}, row {slot.Row}, index {slot.Index} -> item {itemId}.");
        }

        ApplyCategory9MigrationBinding(protos, effectiveBindings, overrides, activeCategory9Index, category9Override);
        appliedVersion = DspCore.BuildBar.Version;
    }

    // The native field can represent only one of the projected first-row defaults.
    private static void ProjectBuildIndex(ItemProto item, int index)
    {
        if (IndexedItems.Add(item.ID) || index < item.BuildIndex) item.BuildIndex = index;
    }

    private static void RestoreProjectedOverrides(ItemProto[,] protos)
    {
        foreach (var pair in ProjectedOverrides)
        {
            var slot = pair.Key;
            if (IsCategory9MigrationSlot(slot))
            {
                var applied = pair.Value.Applied;
                var found = applied != null
                    ? ReferenceEquals(protos[Category9MigrationCategory, Category9MigrationIndexA], applied) ||
                      ReferenceEquals(protos[Category9MigrationCategory, Category9MigrationIndexB], applied)
                    : protos[Category9MigrationCategory, Category9MigrationIndexA] == null &&
                      protos[Category9MigrationCategory, Category9MigrationIndexB] == null;
                if (!found) continue;
                ClearCategory9MigrationSlots(protos);
                if (pair.Value.Original != null)
                    protos[Category9MigrationCategory, GetCategory9ActiveIndex()] = pair.Value.Original;
                continue;
            }

            if (ReferenceEquals(protos[slot.Category, slot.Index], pair.Value.Applied))
                protos[slot.Category, slot.Index] = pair.Value.Original!;
        }
        ProjectedOverrides.Clear();
    }

    private static Category9OverrideState ResolveCategory9Override(IReadOnlyDictionary<BuildBarSlot, int> overrides, int activeIndex)
    {
        var activeSlot = new BuildBarSlot(Category9MigrationCategory, 1, activeIndex);
        if (overrides.TryGetValue(activeSlot, out var activeItem))
            return new Category9OverrideState(true, activeItem);

        var inactiveSlot = new BuildBarSlot(Category9MigrationCategory, 1, activeIndex == Category9MigrationIndexA ? Category9MigrationIndexB : Category9MigrationIndexA);
        return overrides.TryGetValue(inactiveSlot, out var inactiveItem)
            ? new Category9OverrideState(true, inactiveItem)
            : new Category9OverrideState(false, 0);
    }

    private static void ApplyCategory9MigrationBinding(
        ItemProto[,] protos,
        IReadOnlyDictionary<BuildBarSlot, int> effectiveBindings,
        IReadOnlyDictionary<BuildBarSlot, int> overrides,
        int activeIndex,
        Category9OverrideState overrideState)
    {
        if (overrideState.IsCleared || !IsInVanillaBounds(protos, Category9MigrationCategory, activeIndex))
            return;

        var activeSlot = new BuildBarSlot(Category9MigrationCategory, 1, activeIndex);
        var inactiveSlot = new BuildBarSlot(Category9MigrationCategory, 1, activeIndex == Category9MigrationIndexA ? Category9MigrationIndexB : Category9MigrationIndexA);
        var itemId = 0;
        if (overrideState.HasOverride)
            itemId = overrideState.ItemId;
        else if (effectiveBindings.TryGetValue(activeSlot, out var activeItem))
            itemId = activeItem;
        else if (effectiveBindings.TryGetValue(inactiveSlot, out var inactiveItem))
            itemId = inactiveItem;

        if (itemId <= 0) return;
        var item = LDB.items.Select(itemId);
        if (item == null)
        {
            DspCore.Logger?.LogWarning($"Build bar item {itemId} does not exist in LDB.items.");
            return;
        }

        var hasOverride = overrideState.HasOverride || overrides.ContainsKey(activeSlot) || overrides.ContainsKey(inactiveSlot);
        // 第 9 类槽位会随沙盒模式在原版中迁移，因此作者绑定和玩家覆盖都记录原槽位物品以便还原。
        // Category 9 slots migrate between indices in vanilla when sandbox mode changes, so both author bindings and player overrides track the original item for restoration.
        ProjectedOverrides[activeSlot] = (GetCategory9MigrationOriginal(protos), item);
        ClearCategory9MigrationSlots(protos);
        if (!hasOverride) ProjectBuildIndex(item, Category9MigrationCategory * 100 + activeIndex);
        protos[Category9MigrationCategory, activeIndex] = item;
        DspCore.Logger?.LogInfo($"Applied build bar slot category {Category9MigrationCategory}, row 1, index {activeIndex} -> item {itemId}.");
    }

    private static int GetCategory9ActiveIndex()
    {
        return GameMain.sandboxToolsEnabled ? Category9MigrationIndexA : Category9MigrationIndexB;
    }

    private static ItemProto? GetCategory9MigrationOriginal(ItemProto[,] protos)
    {
        var activeIndex = GetCategory9ActiveIndex();
        return protos[Category9MigrationCategory, activeIndex] ??
            protos[Category9MigrationCategory, activeIndex == Category9MigrationIndexA ? Category9MigrationIndexB : Category9MigrationIndexA];
    }

    private static void ClearCategory9MigrationSlots(ItemProto[,] protos)
    {
        protos[Category9MigrationCategory, Category9MigrationIndexA] = null!;
        protos[Category9MigrationCategory, Category9MigrationIndexB] = null!;
    }

    private static bool IsCategory9MigrationSlot(BuildBarSlot slot)
    {
        return slot.Category == Category9MigrationCategory && slot.Row == 1 &&
            (slot.Index == Category9MigrationIndexA || slot.Index == Category9MigrationIndexB);
    }

    private readonly struct Category9OverrideState
    {
        public Category9OverrideState(bool hasOverride, int itemId)
        {
            HasOverride = hasOverride;
            ItemId = itemId;
        }

        public bool HasOverride { get; }
        public int ItemId { get; }
        public bool IsCleared => HasOverride && ItemId == 0;
    }

    public static void EnsureExtendedRows(UIBuildMenu menu, bool includeCleared = false)
    {
        currentMenu = menu;
        var maxRow = DspCore.BuildBar.GetMaxRow(includeCleared);
        if (ReferenceEquals(ensuredMenu, menu) && ensuredMaxRow >= maxRow)
        {
            return;
        }

        if (!ReferenceEquals(ensuredMenu, menu))
        {
            ExtendedButtons.Clear();
            ExtendedEntries.Clear();
            ensuredMenu = menu;
            hotkeyCategory = 0;
            hotkeyRow = visibleRows = 1;
            panel = menu.GetComponentInParent<UIFunctionPanel>();
            if (panel != null)
            {
                backgroundHeight = panel.bgTrans.sizeDelta.y;
                sandboxHeight = panel.sandboxRect.sizeDelta.y;
            }
            ensuredMaxRow = 1;
        }

        if (maxRow <= 1) return;
        var childGroup = menu.childGroup;
        var baseButton = menu.childButtons[1].gameObject;
        if (childGroup == null || baseButton == null)
        {
            return;
        }

        var parent = childGroup.transform;
        var basePosition = baseButton.transform.localPosition;
        for (var row = 2; row <= maxRow; row++)
        {
            for (var index = 1; index <= BuildBarRegistry.MaxButtonIndex; index++)
            {
                var key = new RowButtonKey(row, index);
                if (ExtendedButtons.ContainsKey(key))
                {
                    continue;
                }

                var buttonObject = UnityEngine.Object.Instantiate(baseButton, parent, false);
                buttonObject.name = $"dspcore-row-{row}-button-{index}";
                buttonObject.transform.localPosition = new Vector3(basePosition.x + (index - 1) * 52f, basePosition.y + (row - 1) * 60f, 0f);
                var button = buttonObject.GetComponent<Button>() ?? buttonObject.AddComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                var uiButton = buttonObject.GetComponent<UIButton>();
                if (uiButton == null)
                {
                    UnityEngine.Object.Destroy(buttonObject);
                    continue;
                }

                uiButton.button = button;

                var capturedRow = row;
                var capturedIndex = index;
                button.onClick.AddListener((UnityAction)(() => OnExtendedButtonClick(capturedRow, capturedIndex)));

                ExtendedButtons[key] = uiButton;
                var icon = buttonObject.transform.Find("icon")?.GetComponent<Image>();
                var countText = buttonObject.transform.Find("count")?.GetComponent<Text>();
                ExtendedEntries.Add(new ExtendedButtonEntry(key, uiButton, icon, countText));

                buttonObject.SetActive(false);
            }
        }

        ensuredMaxRow = maxRow;
    }

    public static void RefreshExtendedRows(UIBuildMenu menu)
    {
        if (appliedVersion != DspCore.BuildBar.Version) ApplyProjection(retryFailed: false);
        var category = GetCurrentCategory(menu);
        bool canEdit = category >= 1 && category <= BuildBarRegistry.MaxVanillaCategory && menu.childGroup.activeInHierarchy;
        bool restoring = canEdit && IsRestoreHeld();
        bool editing = restoring || (canEdit && IsReassignHeld());
        EnsureExtendedRows(menu, includeCleared: restoring);
        var entryCount = ExtendedEntries.Count;
        bool clear = canEdit && !editing && clearPressFrame != Time.frameCount &&
            KeyBindRuntime.Poll(DSPCorePlugin.PluginGuid, "ClearBuildBar", CoreKeyAction.Press);
        if (clear) clearPressFrame = Time.frameCount;
        if ((editing || clear) && UpdateVanillaSlots(menu, category, editing)) clear = false;
        if (entryCount == 0) return;
        var bindings = DspCore.BuildBar.GetEffectiveBindingsReadOnly();
        var forceShowAllButtons = editing && category <= BuildBarRegistry.MaxExtendedCategory;
        var sandboxInstant = IsSandboxInstantItem();
        var history = GameMain.history;
        int lastRow = 1;
        bool selectedVisible = hotkeyRow == 1;

        for (var i = 0; i < entryCount; i++)
        {
            var entry = ExtendedEntries[i];
            var key = entry.Key;
            var uiButton = entry.Button;
            var slot = entry.Slot;
            if (slot == null || slot.Category != category)
                entry.Slot = slot = new BuildBarSlot(category, key.Row, key.Index);
            var hasBinding = bindings.TryGetValue(slot, out var itemId);
            var item = hasBinding ? LDB.items.Select(itemId) : null;
            if (restoring && item != null && !sandboxInstant && history?.ItemUnlocked(item.ID) != true && !InventoryDisplay.HasItem(item.ID))
                item = null;
            var visible = (hasBinding && item != null) || forceShowAllButtons;
            if (visible)
            {
                lastRow = key.Row;
                if (key.Row == hotkeyRow && key.Index <= 10) selectedVisible = true;
            }

            if (!entry.HasRenderedState || entry.LastVisible != visible)
            {
                uiButton.gameObject.SetActive(visible);
                entry.LastVisible = visible;
            }

            if (!visible || uiButton.button == null)
            {
                entry.HasRenderedState = true;
                continue;
            }

            if (item == null)
            {
                if (!entry.HasRenderedState || entry.LastItemId != 0 || !entry.LastInteractable)
                {
                    uiButton.button.interactable = true;
                    uiButton.tips.itemId = 0;
                    if (entry.Icon != null)
                    {
                        entry.Icon.sprite = null;
                    }

                    if (entry.CountText != null)
                    {
                        entry.CountText.text = string.Empty;
                    }

                    entry.LastItemId = 0;
                    entry.LastInteractable = true;
                    entry.LastCount = 0;
                }

                entry.HasRenderedState = true;
                continue;
            }

            var unlocked = history != null && history.ItemUnlocked(item.ID);
            var interactable = unlocked || sandboxInstant || InventoryDisplay.HasItem(item.ID);
            if (!entry.HasRenderedState || entry.LastInteractable != interactable)
            {
                uiButton.button.interactable = interactable;
                entry.LastInteractable = interactable;
            }

            if (!entry.HasRenderedState || entry.LastItemId != item.ID)
            {
                uiButton.tips.itemId = item.ID;
                uiButton.tips.itemInc = 0;
                uiButton.tips.itemCount = 0;
                uiButton.tips.corner = 8;
                uiButton.tips.delay = 0.2f;
                uiButton.tips.type = UIButton.ItemTipType.Other;

                if (entry.Icon != null)
                {
                    entry.Icon.sprite = item.iconSprite;
                }

                entry.LastItemId = item.ID;
                entry.LastCount = int.MinValue;
            }

            if (entry.CountText != null)
            {
                var count = GetItemCount(item.ID);
                if (!entry.HasRenderedState || entry.LastCount != count)
                {
                    entry.CountText.text = count > 0 ? count.ToString() : string.Empty;
                    entry.LastCount = count;
                }
            }

            entry.HasRenderedState = true;
        }

        if (!menu.childGroup.activeSelf) lastRow = 1;
        if (category != hotkeyCategory || !selectedVisible || lastRow == 1)
        {
            hotkeyCategory = category;
            SelectRow(menu, 1);
        }
        ResizePanel(lastRow);
        if (clear && category <= BuildBarRegistry.MaxExtendedCategory) ClearHoveredExtendedSlot(category);
    }

    private static void ResizePanel(int rows)
    {
        if (visibleRows == rows || panel == null) return;
        visibleRows = rows;
        float extra = (rows - 1) * 60f;
        panel.bgTrans.sizeDelta = new Vector2(panel.bgTrans.sizeDelta.x, backgroundHeight + extra);
        panel.sandboxRect.sizeDelta = new Vector2(panel.sandboxRect.sizeDelta.x, sandboxHeight + extra);
    }

    private static void SelectRow(UIBuildMenu menu, int row)
    {
        if (hotkeyRow == row) return;
        hotkeyRow = row;
        for (int i = 1; i <= 10 && i < menu.childTips.Length; i++)
            if (menu.childTips[i] != null) menu.childTips[i].enabled = row == 1;
        foreach (var entry in ExtendedEntries)
            if (entry.Hotkey != null) entry.Hotkey.enabled = entry.Key.Row == row && entry.Key.Index <= 10;
    }

    internal static void NextRow(UIBuildMenu menu)
    {
        if (visibleRows <= 1) return;
        foreach (var entry in ExtendedEntries)
        {
            if (entry.Key.Row <= hotkeyRow || entry.Key.Index > 10 || !entry.LastVisible) continue;
            SelectRow(menu, entry.Key.Row);
            return;
        }
        SelectRow(menu, 1);
    }

    internal static void CloseRows(UIBuildMenu menu)
    {
        if (!ReferenceEquals(menu, ensuredMenu)) return;
        SelectRow(menu, 1);
        ResizePanel(1);
    }

    internal static bool ExtraUnlocked(int category)
    {
        // Clearing a category's last visible slot must leave a way to restore it.
        if (DspCore.BuildBar.HasOverridesInCategory(category) && IsRestoreHeld()) return true;
        if ((uint)category >= ExtraItems.Length || ExtraItems[category] is not { Count: > 0 } items) return false;
        var history = GameMain.history;
        foreach (int id in items)
            if (history != null && history.ItemUnlocked(id)) return true;
        return false;
    }

    private static bool UpdateVanillaSlots(UIBuildMenu menu, int category, bool editing)
    {
        if (ProtosField?.GetValue(null) is not ItemProto[,] protos || category >= protos.GetLength(0)) return false;
        for (int i = 1; i < menu.childButtons.Length && i < protos.GetLength(1); i++)
        {
            var button = menu.childButtons[i];
            if (button == null) continue;
            if (editing)
            {
                if (button.gameObject.activeSelf || button.button == null) continue;
                button.button.interactable = true;
                button.tips.itemId = 0;
                menu.childIcons[i].sprite = null;
                menu.childNumTexts[i].text = string.Empty;
                button.gameObject.SetActive(true);
            }
            else if (protos[category, i] != null && button.gameObject.activeInHierarchy && IsPointerEnter(button))
            {
                var slot = new BuildBarSlot(category, 1, i);
                if (!DspCore.BuildBar.SetPlayerOverride(slot, 0)) return false;
                if (IsCategory9MigrationSlot(slot)) DspCore.BuildBar.ClearPlayerOverride(OtherMigrationSlot(slot));
                VFAudio.Create("ui-click-0", null, Vector3.zero, true);
                return true;
            }
        }
        return false;
    }

    internal static bool BeforeClick(UIBuildMenu menu, int index, ref int doubleClickIndex)
    {
        int category = GetCurrentCategory(menu);
        if (dispatchRow == 1 && category >= 1 && category <= BuildBarRegistry.MaxVanillaCategory &&
            index >= 1 && index <= BuildBarRegistry.MaxButtonIndex)
        {
            if (IsRestoreHeld())
            {
                UseDefault(new BuildBarSlot(category, 1, index));
                return false;
            }
            if (IsReassignHeld())
            {
                OpenSlotEditor(new BuildBarSlot(category, 1, index));
                return false;
            }
        }
        if (previousCategory != category || previousRow != dispatchRow) doubleClickIndex = 0;
        previousCategory = category;
        previousRow = dispatchRow;
        return true;
    }

    internal static void ClickHotkey(UIBuildMenu menu, int index)
    {
        if (hotkeyRow == 1 || hotkeyCategory != GetCurrentCategory(menu))
            menu.OnChildButtonClick(index);
        else if (ExtendedButtons.TryGetValue(new RowButtonKey(hotkeyRow, index), out var button) &&
                 button.gameObject.activeSelf && button.button != null && button.button.interactable)
            OnExtendedButtonClick(hotkeyRow, index);
    }

    private static void OnExtendedButtonClick(int row, int index)
    {
        if (currentMenu == null || ProtosField?.GetValue(null) is not ItemProto[,] protos)
        {
            return;
        }

        var category = GetCurrentCategory(currentMenu);
        var slot = new BuildBarSlot(category, row, index);
        if (!BuildBarRegistry.IsSupportedSlot(slot)) return;
        if (IsRestoreHeld())
        {
            UseDefault(slot);
            return;
        }
        if (IsReassignHeld())
        {
            OpenSlotEditor(slot);
            return;
        }

        if (IsClearHeld())
        {
            ClearSlot(slot);
            return;
        }

        if (!IsInVanillaBounds(protos, category, index))
        {
            return;
        }

        if (!DspCore.BuildBar.GetEffectiveBindings().TryGetValue(slot, out var itemId))
        {
            return;
        }

        var item = LDB.items.Select(itemId);
        if (item == null)
        {
            return;
        }

        var original = protos[category, index];
        int previousDispatch = dispatchRow;
        dispatchRow = row;
        try
        {
            protos[category, index] = item;
            currentMenu.OnChildButtonClick(index);
        }
        finally
        {
            dispatchRow = previousDispatch;
            protos[category, index] = original;
        }
    }

    private static void ClearHoveredExtendedSlot(int category)
    {
        for (var i = 0; i < ExtendedEntries.Count; i++)
        {
            var entry = ExtendedEntries[i];
            if (!entry.LastVisible || entry.LastItemId == 0 || !entry.Button.gameObject.activeInHierarchy || !IsPointerEnter(entry.Button))
            {
                continue;
            }

            // 本帧已在刷新扩展行，下一帧按版本变化刷新，避免递归处理同一次悬停。
            DspCore.BuildBar.SetPlayerOverride(category, entry.Key.Row, entry.Key.Index, 0);
            VFAudio.Create("ui-click-0", null, Vector3.zero, true);
            break;
        }
    }

    private static bool IsRestoreHeld() =>
        KeyBindRuntime.AreBothHeld(DSPCorePlugin.PluginGuid, "ReassignBuildBar", "ClearBuildBar");

    private static bool IsReassignHeld()
    {
        return KeyBindRuntime.IsHeld("ReassignBuildBar", KeyCode.LeftControl);
    }

    private static bool IsClearHeld()
    {
        return KeyBindRuntime.IsHeld("ClearBuildBar", KeyCode.LeftAlt);
    }

    private static bool IsPointerEnter(UIButton button)
    {
        return button != null && ButtonPointerEnterGetter(button);
    }

    private static int GetCurrentCategory(UIBuildMenu menu)
    {
        return menu != null ? CurrentCategoryGetter(menu) : 0;
    }

    private static Func<TInstance, int> BuildIntFieldGetter<TInstance>(FieldInfo? field)
    {
        if (field == null)
        {
            return static _ => 0;
        }

        try
        {
            var method = new DynamicMethod(
                "DSPCore_Get_" + typeof(TInstance).Name + "_" + field.Name,
                typeof(int),
                new[] { typeof(TInstance) },
                typeof(BuildBarRuntime).Module,
                skipVisibility: true);
            var il = method.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, field);
            il.Emit(OpCodes.Ret);
            return (Func<TInstance, int>)method.CreateDelegate(typeof(Func<TInstance, int>));
        }
        catch
        {
            return instance => field.GetValue(instance) is int value ? value : 0;
        }
    }

    private static Func<TInstance, bool> BuildBoolFieldGetter<TInstance>(FieldInfo? field)
    {
        if (field == null)
        {
            return static _ => false;
        }

        try
        {
            var method = new DynamicMethod(
                "DSPCore_Get_" + typeof(TInstance).Name + "_" + field.Name,
                typeof(bool),
                new[] { typeof(TInstance) },
                typeof(BuildBarRuntime).Module,
                skipVisibility: true);
            var il = method.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, field);
            il.Emit(OpCodes.Ret);
            return (Func<TInstance, bool>)method.CreateDelegate(typeof(Func<TInstance, bool>));
        }
        catch
        {
            return instance => field.GetValue(instance) is true;
        }
    }

    private sealed class ExtendedButtonEntry
    {
        public ExtendedButtonEntry(RowButtonKey key, UIButton button, Image? icon, Text? countText)
        {
            Key = key;
            Button = button;
            Icon = icon;
            CountText = countText;
            Hotkey = button.transform.Find("text")?.GetComponent<Text>();
            if (Hotkey != null)
            {
                Hotkey.text = key.Index <= 10 ? $"F{key.Index}" : string.Empty;
                Hotkey.enabled = key.Row == hotkeyRow && key.Index <= 10;
            }
        }

        public RowButtonKey Key { get; }
        public BuildBarSlot? Slot { get; set; }
        public UIButton Button { get; }
        public Image? Icon { get; }
        public Text? CountText { get; }
        public Text? Hotkey { get; }
        public bool HasRenderedState { get; set; }
        public bool LastVisible { get; set; }
        public int LastItemId { get; set; }
        public bool LastInteractable { get; set; }
        public int LastCount { get; set; }
    }

    private static bool IsInVanillaBounds(ItemProto[,] protos, int category, int index)
    {
        return category > 0 &&
            index > 0 &&
            category < protos.GetLength(0) &&
            index < protos.GetLength(1);
    }

    private static bool IsSandboxInstantItem()
    {
        try
        {
            return GameMain.data?.gameDesc?.isSandboxMode == true && UIRoot.instance?.uiGame?.replicator?.isInstantItem == true;
        }
        catch
        {
            return false;
        }
    }

    private static int GetItemCount(int itemId)
    {
        try
        {
            return InventoryDisplay.Count(itemId) ?? GameMain.mainPlayer?.package?.GetItemCount(itemId) ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private readonly struct RowButtonKey : IEquatable<RowButtonKey>
    {
        public RowButtonKey(int row, int index)
        {
            Row = row;
            Index = index;
        }

        public int Row { get; }

        public int Index { get; }

        public bool Equals(RowButtonKey other)
        {
            return Row == other.Row && Index == other.Index;
        }

        public override bool Equals(object? obj)
        {
            return obj is RowButtonKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (Row * 397) ^ Index;
        }
    }
}

[HarmonyPatch(typeof(UIBuildMenu), nameof(UIBuildMenu.StaticLoad))]
[HarmonyAfter(LegacyPluginGuids.LdbTool, LegacyPluginGuids.BuildBarTool)]
internal static class BuildBarRuntimePatches
{
    private static void Postfix()
    {
        BuildBarRuntime.Apply();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIBuildMenu), "_OnOpen")]
    private static void OnOpen(UIBuildMenu __instance)
    {
        DspCore.BuildBar.RetryFailedDeferredBindings();
        BuildBarRuntime.EnsureExtendedRows(__instance);
        BuildBarRuntime.RefreshExtendedRows(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIBuildMenu), "_OnClose")]
    private static void OnClose(UIBuildMenu __instance) => BuildBarRuntime.CloseRows(__instance);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIBuildMenu), nameof(UIBuildMenu.OnChildButtonClick))]
    private static bool BeforeClick(UIBuildMenu __instance, int index, ref int ___dblClickIndex) =>
        BuildBarRuntime.BeforeClick(__instance, index, ref ___dblClickIndex);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIBuildMenu), nameof(UIBuildMenu.CategoryUnlocked))]
    private static void CategoryUnlocked(int category, ref bool __result) => __result |= BuildBarRuntime.ExtraUnlocked(category);

    private static bool HasReminderKey(GameHistoryData history, ItemProto? item) => item != null && history.HasFeatureKey(item.ID);

    private static bool StartCategory(int category, ref bool anyUnlocked)
    {
        bool unlocked = BuildBarRuntime.ExtraUnlocked(category);
        anyUnlocked |= unlocked;
        return unlocked;
    }
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIBuildMenu), "_OnUpdate")]
    private static IEnumerable<CodeInstruction> RouteHotkeys(IEnumerable<CodeInstruction> instructions)
    {
        var click = AccessTools.Method(typeof(UIBuildMenu), nameof(UIBuildMenu.OnChildButtonClick));
        var code = new List<CodeInstruction>(instructions);
        var feature = AccessTools.Method(typeof(GameHistoryData), nameof(GameHistoryData.HasFeatureKey), new[] { typeof(int) });
        var id = AccessTools.Field(typeof(Proto), nameof(Proto.ID));
        var protos = AccessTools.Field(typeof(UIBuildMenu), "protos");
        var any = AccessTools.Field(typeof(UIBuildMenu), "isAnyCategoryUnlocked");
        for (int i = 0; i < code.Count; i++)
        {
            var instruction = code[i];
            // The category loop initializes its unlocked flag before scanning vanilla slots.
            if (i + 7 < code.Count && instruction.LoadsConstant(0) && code[i + 1].opcode == OpCodes.Stloc_3 &&
                code[i + 2].LoadsConstant(0) && code[i + 5].LoadsField(protos) && code[i + 6].opcode == OpCodes.Ldloc_2)
            {
                instruction.opcode = OpCodes.Ldloc_2;
                instruction.operand = null;
                yield return instruction;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldflda, any);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(BuildBarRuntimePatches), nameof(StartCategory)));
                continue;
            }
            if (i + 1 < code.Count && instruction.LoadsField(id) && code[i + 1].Calls(feature))
            {
                instruction.opcode = OpCodes.Nop;
                instruction.operand = null;
                code[i + 1].opcode = OpCodes.Call;
                code[i + 1].operand = AccessTools.Method(typeof(BuildBarRuntimePatches), nameof(HasReminderKey));
            }
            if (instruction.Calls(click))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(BuildBarRuntime), nameof(BuildBarRuntime.ClickHotkey));
            }
            yield return instruction;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIBuildMenu), "_OnUpdate")]
    private static void OnUpdate(UIBuildMenu __instance)
    {
        BuildBarRuntime.RefreshExtendedRows(__instance);
        if (__instance.childGroup.activeSelf && VFInput.inScreen && VFInput.readyToBuild && !UIGridSplit.opened &&
            Input.GetKeyDown(KeyCode.Tab) && KeyBindRuntime.IsGameplayInputAllowed())
            BuildBarRuntime.NextRow(__instance);
    }
}
