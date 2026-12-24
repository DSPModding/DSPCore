using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

internal static class PickerSessionRuntime
{
    internal static readonly PickerSessionTracker Tracker = new();
    private static readonly Action<UIItemPicker, int>? ItemTypeClick = CreateClick<UIItemPicker>();
    private static readonly Action<UIRecipePicker, int>? RecipeTypeClick = CreateClick<UIRecipePicker>();
    private static readonly Action<UISignalPicker, int>? SignalTypeClick = CreateClick<UISignalPicker>();
    private static readonly HashSet<PickerHandle> Deferred = new();

    internal static PickerHandle Open<T>(string ownerModGuid, PickerKind kind, Component? anchor, Vector2? position,
        string? tabId, int initialPage, bool showLocked, bool draggable, Func<T, bool>? filter, Action<T?>? onSelected)
    {
        var handle = new PickerHandle();
        var session = Tracker.For(kind);

        bool Matches(object value)
        {
            if (value is not T candidate) return false;
            try { return filter == null || filter(candidate); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(ownerModGuid, ex);
                return false;
            }
        }

        void Notify(T? value)
        {
            try { onSelected?.Invoke(value); }
            catch (Exception ex) { DspCore.Errors.ReportException(ownerModGuid, ex); }
        }

        void Complete(object? value)
        {
            if (!handle.IsPending || session.Handle != handle) return;
            session.Complete(value != null);
            Notify(value != null && Matches(value) ? (T)value : default);
        }

        void Show()
        {
            Deferred.Remove(handle);
            if (!handle.IsPending) return;
            // ManualBehaviour hides the old popup after the vanilla callback returns.
            if (session.Closing)
            {
                Deferred.Add(handle);
                DspCore.Pickers.Enqueue(Show);
                return;
            }

            try
            {
                var picker = CurrentPicker(kind);
                if (!IsAlive(anchor) || picker == null || picker.active || session.Active)
                {
                    handle.Cancel();
                    return;
                }

                var root = picker switch
                {
                    UIItemPicker item => item.pickerTrans,
                    UIRecipePicker recipe => recipe.pickerTrans,
                    UISignalPicker signal => signal.pickerTrans,
                    _ => throw new InvalidOperationException("Unsupported picker.")
                };
                var page = initialPage != 0 ? initialPage : ResolvePage(ownerModGuid, tabId);
                var popupPosition = position ?? PickerRuntime.ResolvePosition(anchor, root);
                session.Begin(kind, PickerSessionTracker.ResolveOwnerRoot(anchor), anchor, tabId, page,
                    handle, picker, showLocked, filter == null ? null : Matches);
                handle.OnCancel = () =>
                {
                    if (session.Handle != handle) return;
                    session.Clear();
                    try
                    {
                        if (!session.Closing && picker != null && picker == CurrentPicker(kind))
                        {
                            if (kind == PickerKind.Item) UIItemPicker.showAll = false;
                            if (picker.active) ClosePicker(kind);
                        }
                    }
                    finally { Notify(default); }
                };
                switch (kind)
                {
                    case PickerKind.Item:
                        UIItemPicker.showAll = showLocked;
                        UIItemPicker.Popup(popupPosition, Complete);
                        break;
                    case PickerKind.Recipe:
                        UIRecipePicker.Popup(popupPosition, Complete);
                        break;
                    case PickerKind.Signal:
                        UISignalPicker.Popup(popupPosition, id => Complete(id == 0 ? null : id));
                        break;
                }
                if (!handle.IsPending) return;
                if (!picker.active) handle.Cancel();
                else if (draggable && root != null) PickerDrag.Attach(root, handle);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(ownerModGuid, ex);
                handle.Cancel();
            }
        }

        handle.OnCancel = () => Notify(default);
        Show();
        return handle;
    }

    private static ManualBehaviour? CurrentPicker(PickerKind kind)
    {
        var game = UIRoot.instance?.uiGame;
        return kind switch
        {
            PickerKind.Item => game?.itemPicker is { inited: true } itemPicker ? itemPicker : null,
            PickerKind.Recipe => game?.recipePicker is { inited: true } recipePicker ? recipePicker : null,
            PickerKind.Signal => game?.signalPicker is { inited: true } signalPicker ? signalPicker : null,
            _ => null
        };
    }

    internal static void ApplyInitialTab(PickerKind kind, ManualBehaviour picker)
    {
        var session = Tracker.For(kind);
        if (!session.Active || session.Picker != picker || session.InitialPage <= 0) return;
        switch (picker)
        {
            case UIItemPicker item: ItemTypeClick?.Invoke(item, session.InitialPage); break;
            case UIRecipePicker recipe: RecipeTypeClick?.Invoke(recipe, session.InitialPage); break;
            case UISignalPicker signal: SignalTypeClick?.Invoke(signal, PickerTabRouting.SignalType(session.InitialPage)); break;
        }
    }

    private static Action<TPicker, int>? CreateClick<TPicker>() where TPicker : Component
    {
        var method = AccessTools.Method(typeof(TPicker), "OnTypeButtonClick");
        if (method == null) return null;
        try { return (Action<TPicker, int>)Delegate.CreateDelegate(typeof(Action<TPicker, int>), method); }
        catch (Exception) { return null; }
    }

    internal static void OnPickerClosed(PickerKind kind, ManualBehaviour picker)
    {
        var session = Tracker.For(kind);
        try
        {
            if (kind == PickerKind.Item && picker == CurrentPicker(kind)) UIItemPicker.showAll = false;
            // Vanilla recipe cancellation skips onReturn entirely.
            if (session.Picker == picker) session.Handle?.Cancel();
        }
        finally { session.Closing = false; }
    }

    internal static void Tick()
    {
        foreach (var open in DspCore.Pickers.ConsumeAll())
        {
            try { open(); }
            catch (Exception ex) { DspCore.Errors.ReportException("DSPCore.Pickers", ex); }
        }
        if (!Tracker.AnyActive) return;
        Evaluate(Tracker.Item);
        Evaluate(Tracker.Recipe);
        Evaluate(Tracker.Signal);
    }

    internal static void Reset()
    {
        DspCore.Pickers.ConsumeAll();
        foreach (var handle in Deferred) handle.Release();
        Deferred.Clear();
        if (Tracker.Item.Active) UIItemPicker.showAll = false;
        Tracker.Reset();
    }

    private static void Evaluate(PickerSessionState session)
    {
        if (!session.Active) return;
        if (session.Picker == null || session.Picker != CurrentPicker(session.Kind)) session.Handle?.Cancel();
        else session.Observe(IsAlive(session.Owner), IsAlive(session.Anchor));
    }

    private static bool IsAlive(object? token) => token == null ||
        token is Component component && component != null && component.gameObject.activeInHierarchy;

    private static int ResolvePage(string ownerModGuid, string? tabId)
    {
        if (string.IsNullOrWhiteSpace(tabId)) return 0;
        if (!tabId!.Contains(":") && DspCore.Tabs.TryGetSlot(ownerModGuid, tabId, out var local)) return local.Value;
        return TabSlot.TryGet(tabId, out var slot) ? slot.Value : 0;
    }

    private static void ClosePicker(PickerKind kind)
    {
        switch (kind)
        {
            case PickerKind.Item: UIItemPicker.Close(); break;
            case PickerKind.Recipe: UIRecipePicker.Close(); break;
            case PickerKind.Signal: UISignalPicker.Close(); break;
        }
    }
}
