using System;
using System.Collections.Generic;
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

    private static readonly HashSet<PickerHandle> Deferred = new();

    internal static PickerHandle Open<T>(ModContext context, PickerKind kind, Component? anchor, string? tabId,
        int vanillaPage, bool showAll, bool draggable, Func<T, bool>? filter, Action<T?>? onSelected) where T : class
    {
        var handle = new PickerHandle();
        var session = Tracker.For(kind);
        bool isItem = kind == PickerKind.Item;
        bool Closing() => isItem ? PickerRuntime.ClosingItem : PickerRuntime.ClosingRecipe;

        void Complete(T? value)
        {
            if (!handle.IsPending || session.Handle != handle) return;
            session.Complete(value != null);
            if (value != null && filter != null && !Matches(context, filter, value)) value = null;
            Notify(context, onSelected, value);
        }

        void Show()
        {
            Deferred.Remove(handle);
            if (!handle.IsPending) return;
            if (Closing())
            {
                Deferred.Add(handle);
                PickerRuntime.Reopen.Enqueue(Show);
                return;
            }

            var game = UIRoot.instance?.uiGame;
            var item = game?.itemPicker;
            var recipe = game?.recipePicker;
            if (!IsAlive(anchor) || (isItem ? item == null || !item.inited || item.active
                                           : recipe == null || !recipe.inited || recipe.active))
            {
                handle.Cancel();
                return;
            }

            var root = isItem ? item!.pickerTrans : recipe!.pickerTrans;
            var page = vanillaPage != 0 ? vanillaPage : ResolvePage(context.Guid, tabId);
            var position = ResolvePosition(anchor, root);
            var request = new PickerRequest(kind, context.Guid,
                filter == null ? null : value => value is T candidate && Matches(context, filter, candidate),
                ShowAll: showAll);
            session.Begin(kind, PickerSessionTracker.ResolveOwnerRoot(anchor), anchor, tabId, page, handle);
            bool OwnsRequest() => ReferenceEquals(request, isItem ? PickerRuntime.ActiveItemRequest : PickerRuntime.ActiveRecipeRequest);
            handle.OnCancel = () =>
            {
                if (session.Handle != handle) return;
                session.Clear();
                try
                {
                    // A different scene may already own the global picker.
                    if (!Closing() && OwnsRequest() && (isItem ? UIRoot.instance?.uiGame?.itemPicker == item
                                              : UIRoot.instance?.uiGame?.recipePicker == recipe))
                        ClosePicker(kind);
                }
                finally
                {
                    if (OwnsRequest())
                    {
                        PickerRuntime.ClearActiveRequest(kind);
                        if (isItem) UIItemPicker.showAll = false;
                    }
                    Notify(context, onSelected, null);
                }
            };
            try
            {
                if (isItem) PickerRuntime.OpenItem(position, value => Complete(value as T), showAll, request);
                else PickerRuntime.OpenRecipe(position, value => Complete(value as T), request);
                if (!handle.IsPending) return;
                if (isItem ? !item!.active : !recipe!.active) handle.Cancel();
                else if (draggable && root != null) PickerDrag.Attach(root, handle);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(context.Guid, ex);
                handle.Cancel();
            }
        }

        handle.OnCancel = () => Notify(context, onSelected, null);
        Show();
        return handle;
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
        // Recipe pickers do not invoke their vanilla callback on cancellation.
        Tracker.For(kind).Handle?.Cancel();
    }

    internal static void Tick()
    {
        if (!Tracker.AnyActive)
        {
            return;
        }

        Evaluate(Tracker.Item);
        Evaluate(Tracker.Recipe);
    }

    internal static void Reset()
    {
        foreach (var handle in Deferred) handle.Release();
        Deferred.Clear();
        Tracker.Reset();
    }

    private static void Evaluate(PickerSessionState session)
    {
        if (session.Active) session.Observe(IsAlive(session.Owner), IsAlive(session.Anchor));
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
