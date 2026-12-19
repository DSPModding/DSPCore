using System;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 选择器会话的归属与生命周期运行时。
/// Runtime that tracks picker session ownership and lifetime.
/// </summary>
internal static class PickerSessionRuntime
{
    private static readonly PickerSessionTracker Tracker = new();
    private static readonly Action<UIItemPicker, int>? ItemTypeClick = CreateClick<UIItemPicker>();
    private static readonly Action<UIRecipePicker, int>? RecipeTypeClick = CreateClick<UIRecipePicker>();

    internal static PickerSessionTracker Sessions => Tracker;

    internal static void OpenItem(
        ModContext context,
        Component? anchor,
        string? tabId,
        Func<ItemProto, bool>? filter,
        Action<ItemProto?>? onSelected)
    {
        if (PickerRuntime.ClosingItem)
        {
            PickerRuntime.Reopen.Enqueue(() => OpenItem(context, anchor, tabId, filter, onSelected));
            return;
        }
        var page = ResolvePage(context.Guid, tabId);
        var owner = ResolveOwnerRoot(anchor);
        var picker = UIRoot.instance?.uiGame?.itemPicker;
        if (picker == null || !picker.inited || picker.active || !IsAlive(anchor))
        {
            Notify(context, onSelected, null);
            return;
        }
        Tracker.Item.Begin(PickerKind.Item, owner, anchor, tabId, page);

        var request = new PickerRequest(PickerKind.Item, context.Guid,
            filter == null ? null : value => value is ItemProto item && Matches(context, filter, item));
        var position = ResolvePosition(anchor, UIRoot.instance?.uiGame?.itemPicker?.pickerTrans);
        PickerRuntime.OpenItem(position, item => CompleteItem(context, item, filter, onSelected), false, request);
    }

    internal static void OpenRecipe(
        ModContext context,
        Component? anchor,
        string? tabId,
        Func<RecipeProto, bool>? filter,
        Action<RecipeProto?>? onSelected)
    {
        if (PickerRuntime.ClosingRecipe)
        {
            PickerRuntime.Reopen.Enqueue(() => OpenRecipe(context, anchor, tabId, filter, onSelected));
            return;
        }
        var page = ResolvePage(context.Guid, tabId);
        var owner = ResolveOwnerRoot(anchor);
        var picker = UIRoot.instance?.uiGame?.recipePicker;
        if (picker == null || !picker.inited || picker.active || !IsAlive(anchor))
        {
            Notify(context, onSelected, null);
            return;
        }
        Tracker.Recipe.Begin(PickerKind.Recipe, owner, anchor, tabId, page);

        var request = new PickerRequest(PickerKind.Recipe, context.Guid,
            filter == null ? null : value => value is RecipeProto recipe && Matches(context, filter, recipe),
            OnReturn: _ => Notify(context, onSelected, null));
        var position = ResolvePosition(anchor, UIRoot.instance?.uiGame?.recipePicker?.pickerTrans);
        PickerRuntime.OpenRecipe(position, recipe => CompleteRecipe(context, recipe, filter, onSelected), request);
    }

    internal static void ApplyInitialTab(PickerKind kind, UIItemPicker? picker)
    {
        var session = Tracker.Item;
        if (picker == null || ItemTypeClick == null || !session.Active || session.InitialPage <= 0)
        {
            return;
        }

        ItemTypeClick(picker, session.InitialPage);
    }

    internal static void ApplyInitialTab(PickerKind kind, UIRecipePicker? picker)
    {
        var session = Tracker.Recipe;
        if (picker == null || RecipeTypeClick == null || !session.Active || session.InitialPage <= 0)
        {
            return;
        }

        RecipeTypeClick(picker, session.InitialPage);
    }

    private static Action<TPicker, int>? CreateClick<TPicker>()
        where TPicker : Component
    {
        var method = AccessTools.Method(typeof(TPicker), "OnTypeButtonClick");
        if (method == null)
        {
            return null;
        }

        try
        {
            return (Action<TPicker, int>)Delegate.CreateDelegate(typeof(Action<TPicker, int>), method);
        }
        catch (Exception)
        {
            return null;
        }
    }

    internal static void OnPickerClosed(PickerKind kind)
    {
        Tracker.For(kind).Clear();
    }

    internal static void Tick()
    {
        if (!Tracker.AnyActive)
        {
            return;
        }

        Evaluate(Tracker.Item, PickerKind.Item);
        Evaluate(Tracker.Recipe, PickerKind.Recipe);
    }

    internal static void Reset()
    {
        Tracker.Reset();
    }

    private static void Evaluate(PickerSessionState session, PickerKind kind)
    {
        if (!session.Active)
        {
            return;
        }

        var ownerAlive = IsAlive(session.Owner);
        var anchorAlive = IsAlive(session.Anchor);
        var end = session.Observe(ownerAlive, anchorAlive);
        if (end == PickerSessionEnd.None)
        {
            return;
        }

        ClosePicker(kind);
        if (end == PickerSessionEnd.OwnerClosed)
        {
            PickerRuntime.ClearActiveRequest(kind);
        }
    }

    private static bool IsAlive(object? token)
    {
        if (token == null)
        {
            return true;
        }

        if (token is Component component)
        {
            return component != null && component.gameObject.activeInHierarchy;
        }

        return false;
    }

    private static Transform? ResolveOwnerRoot(Component? anchor)
    {
        if (anchor == null)
        {
            return null;
        }

        var cursor = anchor.transform;
        while (cursor.parent != null && cursor.parent.GetComponent<Canvas>() == null)
        {
            cursor = cursor.parent;
        }

        return cursor;
    }

    private static int ResolvePage(string? ownerModGuid, string? tabId)
    {
        if (string.IsNullOrWhiteSpace(tabId))
        {
            return 0;
        }

        if (!string.IsNullOrWhiteSpace(ownerModGuid) && DspCore.Tabs.TryGetSlot(ownerModGuid!, tabId!, out var ownerSlot))
        {
            return ownerSlot.Value;
        }

        return Tabs.TryGetSlot(tabId!, out var slot) ? slot.Value : 0;
    }

    private static Vector2 ResolvePosition(Component? anchor, RectTransform? pickerParent)
    {
        if (anchor == null || pickerParent == null)
        {
            return Vector2.zero;
        }

        if (!(pickerParent.parent is RectTransform parent)) return Vector2.zero;
        var canvas = parent.GetComponentInParent<Canvas>();
        var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var screen = RectTransformUtility.WorldToScreenPoint(camera, anchor.transform.position);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, camera, out var local)
            ? local
            : Vector2.zero;
    }

    private static void ClosePicker(PickerKind kind)
    {
        switch (kind)
        {
            case PickerKind.Item:
                var itemPicker = UIRoot.instance?.uiGame?.itemPicker;
                if (itemPicker != null && itemPicker.active)
                {
                    UIItemPicker.Close();
                }
                break;
            case PickerKind.Recipe:
                var recipePicker = UIRoot.instance?.uiGame?.recipePicker;
                if (recipePicker != null && recipePicker.active)
                {
                    UIRecipePicker.Close();
                }
                break;
        }
    }

    private static void CompleteItem(
        ModContext context,
        ItemProto? item,
        Func<ItemProto, bool>? filter,
        Action<ItemProto?>? onSelected)
    {
        if (item != null && filter != null && !Matches(context, filter, item))
        {
            item = null;
        }

        Tracker.Item.Complete(item != null);
        Notify(context, onSelected, item);
    }

    private static void CompleteRecipe(
        ModContext context,
        RecipeProto? recipe,
        Func<RecipeProto, bool>? filter,
        Action<RecipeProto?>? onSelected)
    {
        if (recipe != null && filter != null && !Matches(context, filter, recipe))
        {
            recipe = null;
        }

        Tracker.Recipe.Complete(recipe != null);
        Notify(context, onSelected, recipe);
    }

    private static bool Matches<T>(ModContext context, Func<T, bool> filter, T value)
    {
        try
        {
            return filter(value);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(context.Guid, ex);
            return false;
        }
    }

    private static void Notify<T>(ModContext context, Action<T?>? onSelected, T? value)
    {
        if (onSelected == null)
        {
            return;
        }

        try
        {
            onSelected(value);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(context.Guid, ex);
        }
    }
}
