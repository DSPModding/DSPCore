using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 多产物配方在原版装配器、复制器和配方提示条中的自动适配。
/// Automatic multi-product recipe adaptation for the vanilla assembler window, replicator window, and recipe entry rows.
/// </summary>
internal static class MultiProductRuntime
{
    private const string ManualTakeBlockedKey = "不能手动放入物品";
    private static readonly FieldInfo? SelectedRecipeField = AccessTools.Field(typeof(UIReplicatorWindow), "selectedRecipe");
    private static AssemblerState? assemblerState;
    private static ReplicatorState? replicatorState;

    /// <summary>
    /// 计算并应用装配器产物槽位；由 UIAssemblerWindow._OnUpdate 后置补丁调用。
    /// Computes and applies assembler product slots; called from the UIAssemblerWindow._OnUpdate postfix.
    /// </summary>
    internal static void RefreshAssembler(UIAssemblerWindow window)
    {
        if (window == null)
        {
            return;
        }

        if (window.assemblerId == 0 || window.factory == null)
        {
            ResetAssembler(window, restoreLayout: true);
            return;
        }

        var factorySystem = window.factorySystem;
        var assemblers = factorySystem != null ? factorySystem.assemblerPool : null;
        var assemblerId = window.assemblerId;
        if (assemblers == null || assemblerId < 0 || assemblerId >= assemblers.Length)
        {
            ResetAssembler(window, restoreLayout: true);
            return;
        }

        ref var assembler = ref assemblers[assemblerId];
        if (assembler.id != assemblerId)
        {
            ResetAssembler(window, restoreLayout: true);
            return;
        }

        var results = 0;
        var inputs = 0;
        var products = default(int[]);
        if (assembler.recipeId != 0)
        {
            products = assembler.recipeExecuteData.products;
            results = products != null ? products.Length : 0;
            var requires = assembler.recipeExecuteData.requires;
            inputs = requires != null ? requires.Length : 0;
        }

        if (results <= MultiProductLayout.VanillaResultSlots)
        {
            // 原版已按 1/2 产物重排布局，这里只收起扩展槽；若原料超过 6 种则按需加宽窗口确保全部原料槽可见。
            ResetAssembler(window, restoreLayout: results == 0, restoreWidth: inputs <= RecipeSlotRuntime.VanillaNeedSlots);
            if (inputs > RecipeSlotRuntime.VanillaNeedSlots)
            {
                var inputState = GetAssemblerState(window);
                if (inputState != null)
                {
                    float vanillaServingX = results > 1 ? 224f : 160f;
                    ApplyAssemblerWindowWidth(inputState, vanillaServingX, inputs);
                }
            }
            return;
        }

        var state = GetAssemblerState(window);
        if (state == null || products == null)
        {
            return;
        }

        var extra = MultiProductLayout.ExtraSlotCount(results);
        EnsureAssemblerSlots(state, extra);
        var produced = assembler.produced;
        var recipeData = assembler.recipeExecuteData;
        var progress = MultiProductLayout.Progress(assembler.time, recipeData.timeSpend);
        var extraProgress = MultiProductLayout.Progress(assembler.extraTime, recipeData.extraTimeSpend);
        for (var i = 0; i < state.Slots.Count; i++)
        {
            var slot = state.Slots[i];
            if (i >= extra || slot.Index >= results || produced == null || slot.Index >= produced.Length)
            {
                DeactivateAssemblerSlot(slot);
                continue;
            }

            ActivateAssemblerSlot(slot);
            var itemId = products[slot.Index];
            if (slot.ItemId != itemId)
            {
                slot.ItemId = itemId;
                var proto = LDB.items.Select(itemId);
                if (slot.Icon != null)
                {
                    slot.Icon.sprite = proto != null ? proto.iconSprite : null;
                }

                if (slot.Button != null)
                {
                    slot.Button.tips.itemId = proto != null ? proto.ID : 0;
                }
            }

            var count = produced[slot.Index];
            if (slot.Produced != count)
            {
                slot.Produced = count;
                if (slot.Button != null) slot.Button.tips.itemCount = count;
                if (slot.Count != null)
                {
                    slot.Count.text = MultiProductLayout.ProductCountLabel(count);
                }
            }

            var interactable = count > 0 ? 1 : 0;
            if (slot.InteractableState != interactable)
            {
                slot.InteractableState = interactable;
                if (slot.Button != null && slot.Button.button != null)
                {
                    slot.Button.button.interactable = interactable != 0;
                }
            }

            if (slot.ProgressFill != progress)
            {
                slot.ProgressFill = progress;
                if (slot.Progress != null)
                {
                    slot.Progress.fillAmount = progress;
                }
            }

            if (slot.ExtraProgressFill != extraProgress)
            {
                slot.ExtraProgressFill = extraProgress;
                if (slot.ExtraProgress != null)
                {
                    slot.ExtraProgress.fillAmount = extraProgress;
                }
            }
        }

        // 原版每帧会把容器重置为 2 产物布局，这里只在实际值偏离时覆盖。
        state.AppliedResults = results;
        state.LayoutApplied = true;
        var width = MultiProductLayout.AssemblerProductGroupWidth(results);
        if (state.ProductGroup != null && state.ProductGroup.sizeDelta.x != width)
        {
            state.ProductGroup.sizeDelta = new Vector2(width, MultiProductLayout.SlotHeight);
        }

        var speedX = MultiProductLayout.AssemblerSpeedGroupX(results);
        if (state.SpeedGroup != null && state.SpeedGroup.anchoredPosition.x != speedX)
        {
            state.SpeedGroup.anchoredPosition = new Vector2(speedX, state.SpeedGroup.anchoredPosition.y);
        }

        var servingX = MultiProductLayout.AssemblerServingGroupX(results);
        if (state.ServingGroup != null && state.ServingGroup.anchoredPosition.x != servingX)
        {
            state.ServingGroup.anchoredPosition = new Vector2(servingX, state.ServingGroup.anchoredPosition.y);
        }

        ApplyAssemblerWindowWidth(state, servingX, inputs);
    }

    private static void ApplyAssemblerWindowWidth(AssemblerState state, float servingX, int inputs)
    {
        var windowRect = state.Window.windowTrans;
        if (windowRect == null) return;
        // 背包列数变化时原版会重设窗口宽度，后续收起扩展槽应恢复到这个新宽度。
        float width = windowRect.sizeDelta.x;
        if (state.ExpandedWidth == 0f || Mathf.Abs(width - state.ExpandedWidth) > 0.5f)
        {
            state.BaseWindowWidth = width;
        }
        float targetWidth = RecipeSlotRuntime.AssemblerWindowRequiredWidth(state.BaseWindowWidth, servingX, inputs);
        if (Mathf.Abs(width - targetWidth) > 0.5f)
        {
            windowRect.sizeDelta = new Vector2(targetWidth, windowRect.sizeDelta.y);
        }
        state.ExpandedWidth = targetWidth > state.BaseWindowWidth + 0.5f ? targetWidth : 0f;
    }

    /// <summary>
    /// 计算并应用复制器产物树；由 UIReplicatorWindow.OnSelectedRecipeChange 后置补丁调用。
    /// Computes and applies the replicator product tree; called from the UIReplicatorWindow.OnSelectedRecipeChange postfix.
    /// </summary>
    internal static void RefreshReplicator(UIReplicatorWindow window, List<UIButton> treeUpList)
    {
        if (window == null)
        {
            return;
        }

        var state = GetReplicatorState(window);
        if (state == null)
        {
            return;
        }

        if (!state.BaselineCaptured)
        {
            state.BaselineCaptured = true;
            if (state.Icon1Rect != null)
            {
                state.Icon1BasePos = state.Icon1Rect.anchoredPosition;
            }

            if (state.Count1Rect != null)
            {
                state.Count1BasePos = state.Count1Rect.anchoredPosition;
            }
        }

        var recipe = SelectedRecipeField != null ? SelectedRecipeField.GetValue(window) as RecipeProto : null;
        var results = recipe != null && recipe.Results != null ? recipe.Results.Length : 0;
        if (results <= MultiProductLayout.VanillaResultSlots)
        {
            RestoreReplicator(state, results);
            return;
        }

        // Vanilla restores the two downstream rows to ±90 and then steps outward on each selection.
        var shift = (MultiProductLayout.ReplicatorBoxWidth(results) - MultiProductLayout.VanillaReplicatorBoxWidth(results)) * 0.5f;
        foreach (var button in treeUpList)
        {
            if (button == null || !button.gameObject.activeSelf || button.transform is not RectTransform rect) continue;
            var position = rect.anchoredPosition;
            position.x += position.x < 0f ? -shift : shift;
            rect.anchoredPosition = position;
        }

        var extra = MultiProductLayout.ExtraSlotCount(results);
        EnsureReplicatorSlots(state, extra);
        var relayout = state.AppliedResults != results;
        var resultIds = recipe!.Results;
        var resultCounts = recipe.ResultCounts;
        for (var i = 0; i < state.Slots.Count; i++)
        {
            var slot = state.Slots[i];
            if (i >= extra)
            {
                DeactivateReplicatorSlot(slot);
                continue;
            }

            ActivateReplicatorSlot(slot);
            var itemId = resultIds != null && slot.Index < resultIds.Length ? resultIds[slot.Index] : 0;
            if (slot.ItemId != itemId)
            {
                slot.ItemId = itemId;
                var proto = LDB.items.Select(itemId);
                if (slot.Icon != null)
                {
                    slot.Icon.sprite = proto != null ? proto.iconSprite : null;
                }

                if (slot.Button != null)
                {
                    slot.Button.tips.itemId = proto != null ? proto.ID : 0;
                }
            }

            var count = resultCounts != null && slot.Index < resultCounts.Length ? resultCounts[slot.Index] : 0;
            if (slot.CountValue != count)
            {
                slot.CountValue = count;
                var show = MultiProductLayout.ShowStackLabel(count);
                if (slot.Count != null)
                {
                    slot.Count.text = show ? MultiProductLayout.StackLabel(count) : string.Empty;
                }

                if (slot.CountShown != show)
                {
                    slot.CountShown = show;
                    if (slot.CountRoot != null)
                    {
                        slot.CountRoot.SetActive(show);
                    }
                }
            }

            if (!relayout)
            {
                continue;
            }

            var x = MultiProductLayout.ReplicatorSlotX(results, slot.Index);
            if (slot.IconRect != null)
            {
                slot.IconRect.anchoredPosition = new Vector2(x, 0f);
            }

            if (slot.ButtonRect != null)
            {
                slot.ButtonRect.anchoredPosition = new Vector2(x, state.ButtonY);
            }

            if (!slot.CountFollowsIcon && slot.CountRect != null)
            {
                slot.CountRect.anchoredPosition = new Vector2(x + MultiProductLayout.CountTextOffsetX, MultiProductLayout.CountTextOffsetY);
            }
        }

        // 原版每次切换配方都会重置主框和首个产物的位置。
        state.AppliedResults = results;
        state.LayoutApplied = true;
        if (state.Box != null)
        {
            state.Box.sizeDelta = new Vector2(MultiProductLayout.ReplicatorBoxWidth(results), MultiProductLayout.SlotHeight);
        }

        if (state.Icon0Rect != null)
        {
            state.Icon0Rect.anchoredPosition = new Vector2(MultiProductLayout.ReplicatorSlotX(results, 0), 0f);
        }

        if (state.Icon1Rect != null)
        {
            state.Icon1Rect.anchoredPosition = new Vector2(MultiProductLayout.ReplicatorSlotX(results, 1), 0f);
        }

        if (state.Count0Rect != null)
        {
            state.Count0Rect.anchoredPosition = new Vector2(MultiProductLayout.ReplicatorCountX(results, 0), MultiProductLayout.CountTextOffsetY);
        }

        if (state.Count1Rect != null)
        {
            state.Count1Rect.anchoredPosition = new Vector2(MultiProductLayout.ReplicatorCountX(results, 1), MultiProductLayout.CountTextOffsetY);
        }
    }

    /// <summary>
    /// 点击扩展产物槽位时取出整叠产物。
    /// Takes the whole product stack when an extra product slot is clicked.
    /// </summary>
    internal static void TakeAssemblerProduct(UIAssemblerWindow? window, int index)
    {
        if (window == null || window.assemblerId == 0 || window.factory == null || window.player == null)
        {
            return;
        }

        var assemblerId = window.assemblerId;
        var factorySystem = window.factorySystem;
        var assemblers = factorySystem != null ? factorySystem.assemblerPool : null;
        if (assemblers == null || assemblerId < 0 || assemblerId >= assemblers.Length)
        {
            return;
        }

        ref var assembler = ref assemblers[assemblerId];
        if (assembler.id != assemblerId || assembler.recipeId == 0)
        {
            return;
        }

        var products = assembler.recipeExecuteData.products;
        var produced = assembler.produced;
        if (products == null || produced == null)
        {
            return;
        }

        var producedCount = index < produced.Length ? produced[index] : 0;
        if (!MultiProductLayout.CanTakeProduct(index, products.Length, produced.Length, producedCount))
        {
            return;
        }

        if (!MultiProductLayout.CanTakeFromHand(window.player.inhandItemId))
        {
            UIRealtimeTip.Popup(Localization.Translate(ManualTakeBlockedKey), true, 0);
            return;
        }

        var itemId = products[index];
        var count = produced[index];
        // 原版会把背包装不下的部分转入配送栏或手中，返回值只表示背包收到的数量，因此整叠产物直接清零。
        var packageAdded = window.player.TryAddItemToPackage(itemId, count, 0, false, 0, false);
        var plan = MultiProductLayout.PlanTakeOut(count, packageAdded);
        ref var refreshed = ref assemblers[assemblerId];
        if (refreshed.produced != null && index < refreshed.produced.Length)
        {
            refreshed.produced[index] = plan.RemainingProduced;
        }

        if (plan.ItemUpCount > 0)
        {
            UIItemup.Up(itemId, plan.ItemUpCount);
        }
    }

    /// <summary>
    /// 扩展配方提示条图标数组，覆盖超过原版 7 个图标上限的产物和原料。
    /// Expands recipe entry icon arrays to cover results and inputs beyond the vanilla seven-icon limit.
    /// </summary>
    internal static void RefreshRecipeEntry(UIRecipeEntry entry, RecipeProto? recipe)
    {
        if (entry == null || recipe == null)
        {
            return;
        }

        var results = recipe.Results;
        var inputs = recipe.Items;
        var resultCount = results != null ? results.Length : 0;
        var inputCount = inputs != null ? inputs.Length : 0;
        var required = MultiProductLayout.RecipeIconCount(inputCount, resultCount);
        var icons = entry.icons;
        var counts = entry.countTexts;
        if (icons == null || counts == null)
        {
            return;
        }

        var capacity = icons.Length < counts.Length ? icons.Length : counts.Length;
        if (!MultiProductLayout.NeedsRecipeEntryExtension(capacity, required))
        {
            return;
        }

        if (required > capacity && !EnsureRecipeEntryCapacity(entry, required))
        {
            return;
        }

        icons = entry.icons;
        counts = entry.countTexts;
        if (icons == null || counts == null)
        {
            return;
        }

        capacity = icons.Length < counts.Length ? icons.Length : counts.Length;
        var resultCounts = recipe.ResultCounts;
        var itemCounts = recipe.ItemCounts;
        var fractionate = recipe.Type == ERecipeType.Fractionate;
        for (var iconIndex = 0; iconIndex < capacity; iconIndex++)
        {
            var icon = icons[iconIndex];
            if (iconIndex >= required)
            {
                if (counts[iconIndex] != null) SetActive(counts[iconIndex].gameObject, false);
                if (icon != null && icon.gameObject.activeSelf)
                {
                    icon.gameObject.SetActive(false);
                }

                continue;
            }

            if (!MultiProductLayout.TryRecipeEntryCell(resultCount, inputCount, iconIndex, out var isResult, out var slotIndex))
            {
                continue;
            }

            var itemId = isResult ? results![slotIndex] : inputs![slotIndex];
            int count;
            if (isResult)
            {
                count = resultCounts != null && slotIndex < resultCounts.Length ? resultCounts[slotIndex] : 0;
            }
            else
            {
                count = fractionate ? 1 : itemCounts != null && slotIndex < itemCounts.Length ? itemCounts[slotIndex] : 0;
            }

            if (icon != null)
            {
                var proto = LDB.items.Select(itemId);
                icon.sprite = proto != null ? proto.iconSprite : null;
                icon.rectTransform.anchoredPosition = new Vector2(MultiProductLayout.RecipeIconX(resultCount, iconIndex), 0f);
                var tip = icon.GetComponent<UIButton>();
                if (tip != null)
                {
                    tip.tips.type = UIButton.ItemTipType.Item;
                    tip.tips.itemId = itemId;
                    tip.tips.itemCount = count;
                }
                if (!icon.gameObject.activeSelf)
                {
                    icon.gameObject.SetActive(true);
                }
            }

            var countText = counts[iconIndex];
            if (countText != null)
            {
                SetActive(countText.gameObject, true);
                if (icon != null && !countText.transform.IsChildOf(icon.transform))
                    countText.rectTransform.anchoredPosition = new Vector2(icon.rectTransform.anchoredPosition.x + MultiProductLayout.CountTextOffsetX, MultiProductLayout.CountTextOffsetY);
                countText.text = count.ToString();
            }
        }

        if (entry.arrow != null)
        {
            entry.arrow.anchoredPosition = new Vector2(MultiProductLayout.RecipeArrowX(resultCount), MultiProductLayout.RecipeArrowOffsetY);
        }
    }

    internal static void ReleaseAssembler(UIAssemblerWindow? window)
    {
        if (assemblerState != null && ReferenceEquals(assemblerState.Window, window))
        {
            assemblerState = null;
        }
    }

    internal static void ReleaseReplicator(UIReplicatorWindow? window)
    {
        if (replicatorState != null && ReferenceEquals(replicatorState.Window, window))
        {
            replicatorState = null;
        }
    }

    private static AssemblerState? GetAssemblerState(UIAssemblerWindow window)
    {
        var state = assemblerState;
        if (state != null && ReferenceEquals(state.Window, window))
        {
            return state;
        }

        var progress = window.productProgress1;
        var extraProgress = window.extraProductProgress1;
        var icon = window.productIcon1;
        var count = window.productCountText1;
        if (progress == null || extraProgress == null || icon == null || count == null)
        {
            return null;
        }

        state = new AssemblerState(window)
        {
            ProductGroup = window.productGroup,
            SpeedGroup = window.speedGroup,
            ServingGroup = window.servingGroup,
            ProgressPos = progress.rectTransform.anchoredPosition,
            ExtraProgressPos = extraProgress.rectTransform.anchoredPosition,
            IconPos = icon.rectTransform.anchoredPosition,
            CountPos = count.rectTransform.anchoredPosition
        };
        var buttonTemplate = window.productButton1;
        var buttonTransform = buttonTemplate != null ? buttonTemplate.transform as RectTransform : null;
        state.ButtonPos = buttonTransform != null ? buttonTransform.anchoredPosition : state.IconPos;
        assemblerState = state;
        return state;
    }

    internal static void ResetAssembler(UIAssemblerWindow window, bool restoreLayout, bool restoreWidth = true)
    {
        var state = assemblerState;
        if (state == null || !ReferenceEquals(state.Window, window))
        {
            return;
        }

        for (var i = 0; i < state.Slots.Count; i++)
        {
            DeactivateAssemblerSlot(state.Slots[i]);
        }

        if (state.LayoutApplied && restoreLayout)
        {
            if (state.ProductGroup != null)
            {
                state.ProductGroup.sizeDelta = new Vector2(MultiProductLayout.AssemblerProductGroupWidth(MultiProductLayout.VanillaResultSlots), MultiProductLayout.SlotHeight);
            }

            if (state.SpeedGroup != null)
            {
                state.SpeedGroup.anchoredPosition = new Vector2(MultiProductLayout.AssemblerSpeedGroupX(MultiProductLayout.VanillaResultSlots), state.SpeedGroup.anchoredPosition.y);
            }

            if (state.ServingGroup != null)
            {
                state.ServingGroup.anchoredPosition = new Vector2(MultiProductLayout.AssemblerServingGroupX(MultiProductLayout.VanillaResultSlots), state.ServingGroup.anchoredPosition.y);
            }
        }

        if (restoreWidth && state.ExpandedWidth > 0f)
        {
            ApplyAssemblerWindowWidth(state, 0f, 0);
        }

        state.LayoutApplied = false;
        state.AppliedResults = 0;
    }

    private static void EnsureAssemblerSlots(AssemblerState state, int extra)
    {
        while (state.Slots.Count < extra)
        {
            var index = state.Slots.Count + MultiProductLayout.VanillaResultSlots;
            var slot = CreateAssemblerSlot(state, index);
            if (slot == null)
            {
                return;
            }

            state.Slots.Add(slot);
        }
    }

    private static AssemblerSlot? CreateAssemblerSlot(AssemblerState state, int index)
    {
        var window = state.Window;
        var progressTemplate = window.productProgress1;
        var extraTemplate = window.extraProductProgress1;
        var iconTemplate = window.productIcon1;
        var countTemplate = window.productCountText1;
        if (progressTemplate == null || extraTemplate == null || iconTemplate == null || countTemplate == null)
        {
            return null;
        }

        var offset = MultiProductLayout.AssemblerSlotOffset(index);
        var slot = new AssemblerSlot(index);

        var progressGo = UnityEngine.Object.Instantiate(progressTemplate.gameObject, progressTemplate.transform.parent);
        progressGo.name = progressTemplate.gameObject.name;
        slot.Progress = progressGo.GetComponent<Image>();
        var progressRect = progressGo.GetComponent<RectTransform>();
        if (progressRect != null)
        {
            progressRect.anchoredPosition = new Vector2(state.ProgressPos.x + offset, state.ProgressPos.y);
        }

        progressGo.SetActive(false);

        var extraGo = UnityEngine.Object.Instantiate(extraTemplate.gameObject, extraTemplate.transform.parent);
        extraGo.name = extraTemplate.gameObject.name;
        slot.ExtraProgress = extraGo.GetComponent<Image>();
        var extraRect = extraGo.GetComponent<RectTransform>();
        if (extraRect != null)
        {
            extraRect.anchoredPosition = new Vector2(state.ExtraProgressPos.x + offset, state.ExtraProgressPos.y);
        }

        extraGo.SetActive(false);

        var countGo = UnityEngine.Object.Instantiate(countTemplate.gameObject, countTemplate.transform.parent);
        countGo.name = countTemplate.gameObject.name;
        slot.Count = countGo.GetComponent<Text>();
        var countRect = countGo.GetComponent<RectTransform>();
        if (countRect != null)
        {
            countRect.anchoredPosition = new Vector2(state.CountPos.x + offset, state.CountPos.y);
        }

        countGo.SetActive(false);

        var iconGo = UnityEngine.Object.Instantiate(iconTemplate.gameObject, iconTemplate.transform.parent);
        iconGo.name = iconTemplate.gameObject.name;
        slot.IconRoot = iconGo;
        slot.Icon = iconGo.GetComponent<Image>();
        var iconRect = iconGo.GetComponent<RectTransform>();
        if (iconRect != null)
        {
            iconRect.anchoredPosition = new Vector2(state.IconPos.x + offset, state.IconPos.y);
        }

        iconGo.SetActive(false);

        var button = iconGo.GetComponent<UIButton>();
        if (button == null)
        {
            var buttonTemplate = window.productButton1;
            if (buttonTemplate != null)
            {
                var buttonGo = UnityEngine.Object.Instantiate(buttonTemplate.gameObject, buttonTemplate.transform.parent);
                buttonGo.name = buttonTemplate.gameObject.name;
                var buttonRect = buttonGo.GetComponent<RectTransform>();
                if (buttonRect != null)
                {
                    buttonRect.anchoredPosition = new Vector2(state.ButtonPos.x + offset, state.ButtonPos.y);
                }

                buttonGo.SetActive(false);
                slot.ButtonRoot = buttonGo;
                button = buttonGo.GetComponent<UIButton>();
            }
        }

        if (button != null)
        {
            slot.Button = button;
            button.tips.itemInc = 0;
            button.tips.itemCount = 0;
            button.tips.type = UIButton.ItemTipType.Item;
            button.tips.corner = 2;
            button.tips.delay = 0.2f;
            if (button.button != null)
            {
                button.button.onClick = new Button.ButtonClickedEvent();
                button.button.onClick.AddListener(() => TakeAssemblerProduct(state.Window, index));
            }
        }

        return slot;
    }

    private static void ActivateAssemblerSlot(AssemblerSlot slot)
    {
        if (slot.Active)
        {
            return;
        }

        slot.Active = true;
        SetActive(slot.IconRoot, true);
        if (slot.ButtonRoot != null && !ReferenceEquals(slot.ButtonRoot, slot.IconRoot))
        {
            SetActive(slot.ButtonRoot, true);
        }

        if (slot.Progress != null)
        {
            SetActive(slot.Progress.gameObject, true);
        }

        if (slot.ExtraProgress != null)
        {
            SetActive(slot.ExtraProgress.gameObject, true);
        }

        if (slot.Count != null)
        {
            SetActive(slot.Count.gameObject, true);
        }
    }

    private static void DeactivateAssemblerSlot(AssemblerSlot slot)
    {
        if (!slot.Active)
        {
            return;
        }

        slot.Active = false;
        SetActive(slot.IconRoot, false);
        if (slot.ButtonRoot != null && !ReferenceEquals(slot.ButtonRoot, slot.IconRoot))
        {
            SetActive(slot.ButtonRoot, false);
        }

        if (slot.Progress != null)
        {
            SetActive(slot.Progress.gameObject, false);
        }

        if (slot.ExtraProgress != null)
        {
            SetActive(slot.ExtraProgress.gameObject, false);
        }

        if (slot.Count != null)
        {
            SetActive(slot.Count.gameObject, false);
        }

        slot.ItemId = -1;
        slot.Produced = -1;
        slot.InteractableState = -1;
        slot.ProgressFill = -1f;
        slot.ExtraProgressFill = -1f;
    }

    private static ReplicatorState? GetReplicatorState(UIReplicatorWindow window)
    {
        var state = replicatorState;
        if (state != null && ReferenceEquals(state.Window, window))
        {
            return state;
        }

        state = new ReplicatorState(window)
        {
            Box = window.treeMainBox,
            Icon0Rect = window.treeMainIcon0 != null ? window.treeMainIcon0.rectTransform : null,
            Icon1Rect = window.treeMainIcon1 != null ? window.treeMainIcon1.rectTransform : null,
            Count0Rect = window.treeMainCountText0 != null ? window.treeMainCountText0.rectTransform : null,
            Count1Rect = window.treeMainCountText1 != null ? window.treeMainCountText1.rectTransform : null
        };
        var buttonTemplate = window.treeMainButton1;
        var buttonTransform = buttonTemplate != null ? buttonTemplate.transform as RectTransform : null;
        state.ButtonY = buttonTransform != null ? buttonTransform.anchoredPosition.y : 0f;
        replicatorState = state;
        return state;
    }

    private static void RestoreReplicator(ReplicatorState state, int results)
    {
        for (var i = 0; i < state.Slots.Count; i++)
        {
            DeactivateReplicatorSlot(state.Slots[i]);
        }

        if (state.Box != null)
        {
            state.Box.sizeDelta = new Vector2(MultiProductLayout.VanillaReplicatorBoxWidth(results), MultiProductLayout.SlotHeight);
        }

        if (state.Icon0Rect != null)
        {
            state.Icon0Rect.anchoredPosition = new Vector2(MultiProductLayout.VanillaReplicatorMainIconX(results), 0f);
        }

        if (state.Count0Rect != null)
        {
            state.Count0Rect.anchoredPosition = new Vector2(MultiProductLayout.VanillaReplicatorMainCountX(results), MultiProductLayout.CountTextOffsetY);
        }

        var showSecond = results > 1;
        if (state.Icon1Rect != null)
        {
            state.Icon1Rect.anchoredPosition = state.Icon1BasePos;
            SetActive(state.Icon1Rect.gameObject, showSecond);
        }

        if (state.Count1Rect != null)
        {
            state.Count1Rect.anchoredPosition = state.Count1BasePos;
            SetActive(state.Count1Rect.gameObject, showSecond);
        }

        state.LayoutApplied = false;
        state.AppliedResults = 0;
    }

    private static void EnsureReplicatorSlots(ReplicatorState state, int extra)
    {
        while (state.Slots.Count < extra)
        {
            var index = state.Slots.Count + MultiProductLayout.VanillaResultSlots;
            var slot = CreateReplicatorSlot(state, index);
            if (slot == null)
            {
                return;
            }

            state.Slots.Add(slot);
        }
    }

    private static ReplicatorSlot? CreateReplicatorSlot(ReplicatorState state, int index)
    {
        var window = state.Window;
        var iconTemplate = window.treeMainIcon1;
        var countTemplate = window.treeMainCountText1;
        var buttonTemplate = window.treeMainButton1;
        if (iconTemplate == null || countTemplate == null)
        {
            return null;
        }

        var slot = new ReplicatorSlot(index);
        var iconGo = UnityEngine.Object.Instantiate(iconTemplate.gameObject, iconTemplate.transform.parent);
        iconGo.name = iconTemplate.gameObject.name;
        slot.IconRoot = iconGo;
        slot.Icon = iconGo.GetComponent<Image>();
        slot.IconRect = iconGo.GetComponent<RectTransform>();

        var button = iconGo.GetComponent<UIButton>();
        if (button != null)
        {
            slot.Button = button;
            slot.ButtonRoot = iconGo;
        }
        else
        {
            if (buttonTemplate != null)
            {
                var buttonGo = UnityEngine.Object.Instantiate(buttonTemplate.gameObject, buttonTemplate.transform.parent);
                buttonGo.name = buttonTemplate.gameObject.name;
                slot.ButtonRoot = buttonGo;
                slot.Button = buttonGo.GetComponent<UIButton>();
                slot.ButtonRect = buttonGo.GetComponent<RectTransform>();
            }
        }

        var hasDistinctButtonClone = slot.ButtonRoot != null && !ReferenceEquals(slot.ButtonRoot, iconGo);
        var countOrigin = MultiProductLayout.ResolveReplicatorCountOrigin(
            countTemplate.transform,
            iconTemplate.transform,
            buttonTemplate != null ? buttonTemplate.transform : null,
            hasDistinctButtonClone);
        if (countOrigin == MultiProductLayout.ReplicatorCountOrigin.IconClone)
        {
            slot.Count = ResolveClonedText(iconGo, countTemplate);
            slot.CountRoot = slot.Count != null ? slot.Count.gameObject : null;
            slot.CountFollowsIcon = true;
        }
        else if (countOrigin == MultiProductLayout.ReplicatorCountOrigin.ButtonClone && slot.ButtonRoot != null)
        {
            slot.Count = ResolveClonedText(slot.ButtonRoot, countTemplate);
            slot.CountRoot = slot.Count != null ? slot.Count.gameObject : null;
            slot.CountFollowsIcon = true;
        }
        else
        {
            var countGo = UnityEngine.Object.Instantiate(countTemplate.gameObject, countTemplate.transform.parent);
            countGo.name = countTemplate.gameObject.name;
            slot.CountRoot = countGo;
            slot.Count = countGo.GetComponent<Text>();
            slot.CountRect = countGo.GetComponent<RectTransform>();
        }

        if (slot.Button != null)
        {
            slot.Button.tips.type = UIButton.ItemTipType.IgnoreIncPoint;
            if (slot.Button.button != null)
            {
                slot.Button.button.onClick.RemoveAllListeners();
            }
        }

        iconGo.SetActive(false);
        if (slot.ButtonRoot != null && !ReferenceEquals(slot.ButtonRoot, iconGo))
        {
            slot.ButtonRoot.SetActive(false);
        }

        if (slot.CountRoot != null && !slot.CountFollowsIcon)
        {
            slot.CountRoot.SetActive(false);
        }

        return slot;
    }

    private static Text? ResolveClonedText(GameObject root, Text template)
    {
        var texts = root.GetComponentsInChildren<Text>(true);
        for (var i = 0; i < texts.Length; i++)
        {
            if (texts[i].name == template.name)
            {
                return texts[i];
            }
        }

        return texts.Length > 0 ? texts[0] : null;
    }

    private static void ActivateReplicatorSlot(ReplicatorSlot slot)
    {
        if (slot.Active)
        {
            return;
        }

        slot.Active = true;
        SetActive(slot.IconRoot, true);
        if (slot.ButtonRoot != null && !ReferenceEquals(slot.ButtonRoot, slot.IconRoot))
        {
            SetActive(slot.ButtonRoot, true);
        }

        if (slot.CountRoot != null && slot.CountShown)
        {
            SetActive(slot.CountRoot, true);
        }
    }

    private static void DeactivateReplicatorSlot(ReplicatorSlot slot)
    {
        if (!slot.Active)
        {
            return;
        }

        slot.Active = false;
        SetActive(slot.IconRoot, false);
        if (slot.ButtonRoot != null && !ReferenceEquals(slot.ButtonRoot, slot.IconRoot))
        {
            SetActive(slot.ButtonRoot, false);
        }

        if (slot.CountRoot != null)
        {
            SetActive(slot.CountRoot, false);
        }

        slot.ItemId = -1;
        slot.CountValue = -1;
        slot.CountShown = false;
    }

    private static bool EnsureRecipeEntryCapacity(UIRecipeEntry entry, int required)
    {
        var icons = entry.icons;
        var counts = entry.countTexts;
        if (icons == null || counts == null)
        {
            return false;
        }

        var current = icons.Length < counts.Length ? icons.Length : counts.Length;
        if (current == 0 || required <= current)
        {
            return current > 0;
        }

        var newIcons = new Image[required];
        var newCounts = new Text[required];
        Array.Copy(icons, newIcons, icons.Length < required ? icons.Length : required);
        Array.Copy(counts, newCounts, counts.Length < required ? counts.Length : required);
        for (var i = current; i < required; i++)
        {
            var templateIndex = current - 1;
            var templateIcon = icons[templateIndex];
            if (templateIcon == null)
            {
                return false;
            }

            var iconGo = UnityEngine.Object.Instantiate(templateIcon.gameObject, templateIcon.transform.parent);
            iconGo.name = templateIcon.gameObject.name;
            newIcons[i] = iconGo.GetComponent<Image>();
            var templateCount = counts[templateIndex];
            if (templateCount != null && templateCount.transform.IsChildOf(templateIcon.transform))
            {
                newCounts[i] = ResolveClonedText(iconGo, templateCount)!;
            }
            else if (templateCount != null)
            {
                var countGo = UnityEngine.Object.Instantiate(templateCount.gameObject, templateCount.transform.parent);
                countGo.name = templateCount.gameObject.name;
                newCounts[i] = countGo.GetComponent<Text>();
            }

            iconGo.SetActive(false);
        }

        entry.icons = newIcons;
        entry.countTexts = newCounts;
        return true;
    }

    private static void SetActive(GameObject? target, bool active)
    {
        if (target != null && target.activeSelf != active)
        {
            target.SetActive(active);
        }
    }

    private sealed class AssemblerState
    {
        public AssemblerState(UIAssemblerWindow window)
        {
            Window = window;
        }

        public UIAssemblerWindow Window { get; }

        public List<AssemblerSlot> Slots { get; } = new List<AssemblerSlot>();

        public RectTransform? ProductGroup { get; set; }

        public RectTransform? SpeedGroup { get; set; }

        public RectTransform? ServingGroup { get; set; }

        public Vector2 ProgressPos { get; set; }

        public Vector2 ExtraProgressPos { get; set; }

        public Vector2 IconPos { get; set; }

        public Vector2 CountPos { get; set; }

        public Vector2 ButtonPos { get; set; }

        public bool LayoutApplied { get; set; }

        public int AppliedResults { get; set; }

        public float BaseWindowWidth { get; set; }

        public float ExpandedWidth { get; set; }
    }

    private sealed class AssemblerSlot
    {
        public AssemblerSlot(int index)
        {
            Index = index;
            ItemId = -1;
            Produced = -1;
            InteractableState = -1;
            ProgressFill = -1f;
            ExtraProgressFill = -1f;
        }

        public int Index { get; }

        public GameObject? IconRoot { get; set; }

        public Image? Icon { get; set; }

        public Image? Progress { get; set; }

        public Image? ExtraProgress { get; set; }

        public Text? Count { get; set; }

        public UIButton? Button { get; set; }

        public GameObject? ButtonRoot { get; set; }

        public bool Active { get; set; }

        public int ItemId { get; set; }

        public int Produced { get; set; }

        public int InteractableState { get; set; }

        public float ProgressFill { get; set; }

        public float ExtraProgressFill { get; set; }
    }

    private sealed class ReplicatorState
    {
        public ReplicatorState(UIReplicatorWindow window)
        {
            Window = window;
        }

        public UIReplicatorWindow Window { get; }

        public List<ReplicatorSlot> Slots { get; } = new List<ReplicatorSlot>();

        public RectTransform? Box { get; set; }

        public RectTransform? Icon0Rect { get; set; }

        public RectTransform? Icon1Rect { get; set; }

        public RectTransform? Count0Rect { get; set; }

        public RectTransform? Count1Rect { get; set; }

        public Vector2 Icon1BasePos { get; set; }

        public Vector2 Count1BasePos { get; set; }

        public float ButtonY { get; set; }

        public bool BaselineCaptured { get; set; }

        public bool LayoutApplied { get; set; }

        public int AppliedResults { get; set; }

        public float BaseWindowWidth { get; set; }

        public bool WidthExpanded { get; set; }
    }

    private sealed class ReplicatorSlot
    {
        public ReplicatorSlot(int index)
        {
            Index = index;
            ItemId = -1;
            CountValue = -1;
        }

        public int Index { get; }

        public GameObject? IconRoot { get; set; }

        public Image? Icon { get; set; }

        public RectTransform? IconRect { get; set; }

        public GameObject? CountRoot { get; set; }

        public Text? Count { get; set; }

        public RectTransform? CountRect { get; set; }

        public bool CountFollowsIcon { get; set; }

        public UIButton? Button { get; set; }

        public GameObject? ButtonRoot { get; set; }

        public RectTransform? ButtonRect { get; set; }

        public bool Active { get; set; }

        public int ItemId { get; set; }

        public int CountValue { get; set; }

        public bool CountShown { get; set; }
    }
}

/// <summary>
/// 多产物配方 UI 适配的 Harmony 补丁入口。
/// Harmony patch entry points for multi-product recipe UI adaptation.
/// </summary>
internal static class MultiProductRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIAssemblerWindow), "_OnUpdate")]
    private static void UIAssemblerWindow_OnUpdate_Postfix(UIAssemblerWindow __instance)
    {
        MultiProductRuntime.RefreshAssembler(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIAssemblerWindow), "_OnClose")]
    private static void UIAssemblerWindow_OnClose_Postfix(UIAssemblerWindow __instance)
    {
        MultiProductRuntime.ResetAssembler(__instance, restoreLayout: true);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIAssemblerWindow), "_OnDestroy")]
    private static void UIAssemblerWindow_OnDestroy_Postfix(UIAssemblerWindow __instance)
    {
        MultiProductRuntime.ReleaseAssembler(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIReplicatorWindow), "OnSelectedRecipeChange")]
    private static void UIReplicatorWindow_OnSelectedRecipeChange_Postfix(UIReplicatorWindow __instance, List<UIButton> ___treeUpList)
    {
        MultiProductRuntime.RefreshReplicator(__instance, ___treeUpList);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIReplicatorWindow), "_OnDestroy")]
    private static void UIReplicatorWindow_OnDestroy_Postfix(UIReplicatorWindow __instance)
    {
        MultiProductRuntime.ReleaseReplicator(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIRecipeEntry), nameof(UIRecipeEntry.SetRecipe))]
    private static void UIRecipeEntry_SetRecipe_Postfix(UIRecipeEntry __instance, RecipeProto recipe)
    {
        MultiProductRuntime.RefreshRecipeEntry(__instance, recipe);
    }
}
