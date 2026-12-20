using System;
using UnityEngine;

namespace DSPCore;

public sealed partial class UIGame
{
    internal readonly UIItemPicker itemPicker = new();
    internal readonly UIRecipePicker recipePicker = new();
    internal readonly UISignalPicker signalPicker = new();
}

internal static class PickerRuntime
{
    internal static Vector2 ResolvePosition(Component? anchor, RectTransform? root) => Vector2.zero;
}

internal static class PickerDrag
{
    internal static RectTransform? Root { get; private set; }
    internal static void Attach(RectTransform root, PickerHandle handle)
    {
        Root = root;
        handle.OnRelease = () => Root = null;
    }
}

internal abstract class PickerStub<T>(PickerKind kind) : ManualBehaviour
{
    internal readonly RectTransform pickerTrans = new();
    internal bool inited = true;
    internal int InitialType { get; private set; }
    private Action<T>? onReturn;

    protected void OnTypeButtonClick(int type) => InitialType = type;

    protected void Open(Vector2 position, Action<T> callback)
    {
        onReturn = callback;
        _Open();
        PickerSessionRuntime.ApplyInitialTab(kind, this);
        pickerTrans.anchoredPosition = position;
    }

    internal void Select(T value)
    {
        if (!active) return;
        PickerSessionRuntime.Tracker.For(kind).Closing = true;
        _Close();
        if (kind != PickerKind.Recipe || value != null) onReturn?.Invoke(value);
        onReturn = null;
        PickerSessionRuntime.OnPickerClosed(kind, this);
    }
}

internal sealed class UIItemPicker() : PickerStub<ItemProto>(PickerKind.Item)
{
    internal static bool showAll;
    internal static void Popup(Vector2 position, Action<ItemProto> callback) => UIRoot.instance.uiGame.itemPicker.Open(position, callback);
    internal static void Close() => UIRoot.instance.uiGame.itemPicker.Select(null!);
}

internal sealed class UIRecipePicker() : PickerStub<RecipeProto>(PickerKind.Recipe)
{
    internal static void Popup(Vector2 position, Action<RecipeProto> callback) => UIRoot.instance.uiGame.recipePicker.Open(position, callback);
    internal static void Close() => UIRoot.instance.uiGame.recipePicker.Select(null!);
}

internal sealed class UISignalPicker() : PickerStub<int>(PickerKind.Signal)
{
    internal static void Popup(Vector2 position, Action<int> callback) => UIRoot.instance.uiGame.signalPicker.Open(position, callback);
    internal static void Close() => UIRoot.instance.uiGame.signalPicker.Select(0);
}
