using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧选择器入口。
/// Author-facing picker entry point.
/// </summary>
public static class Pickers
{
    /// <summary>将当前模组的选择器请求加入队列。Queues a picker request for this mod.</summary>
    public static void QueuePicker(this ModContext mod, PickerKind kind, System.Func<object, bool>? filter = null,
        bool showLocked = false, bool showAll = false, System.Action<object?>? onReturn = null) =>
        Open(new PickerRequest(kind, mod.Guid, filter, showLocked, showAll, onReturn));

    /// <summary>为当前模组立即打开物品选择器。Opens the item picker immediately for this mod.</summary>
    public static void OpenItemPicker(this ModContext mod, UnityEngine.Vector2 position, System.Action<ItemProto> onReturn,
        System.Func<ItemProto, bool>? filter = null, bool showLocked = false) =>
        OpenItem(position, onReturn, filter, mod.Guid, showLocked);

    /// <summary>为当前模组立即打开配方选择器。Opens the recipe picker immediately for this mod.</summary>
    public static void OpenRecipePicker(this ModContext mod, UnityEngine.Vector2 position, System.Action<RecipeProto> onReturn,
        System.Func<RecipeProto, bool>? filter = null) => OpenRecipe(position, onReturn, filter, mod.Guid);

    /// <summary>在指定位置立即打开物品选择器。Opens the item picker immediately at the requested position.</summary>
    public static void OpenItem(UnityEngine.Vector2 position, System.Action<ItemProto> onReturn, bool showLocked = false)
    {
        PickerRuntime.OpenItem(position, onReturn, showLocked, null);
    }

    /// <summary>在指定位置立即打开带自定义过滤谓词的物品选择器。Opens the item picker immediately at the requested position with a custom item filter predicate.</summary>
    public static void OpenItem(
        UnityEngine.Vector2 position,
        System.Action<ItemProto> onReturn,
        System.Func<ItemProto, bool>? filter,
        string ownerModGuid = "",
        bool showLocked = false)
    {
        var request = filter == null
            ? null
            : new PickerRequest(
                PickerKind.Item,
                ownerModGuid ?? string.Empty,
                value => value is ItemProto item && filter(item),
                ShowLocked: showLocked);
        PickerRuntime.OpenItem(position, onReturn, showLocked, request);
    }

    /// <summary>立即打开配方选择器，保留原始回调以便调用方定位和关闭窗口；传入 null 过滤器时不筛选配方。Opens the recipe picker immediately and preserves callback identity for positioning and closing; a null filter leaves recipes unfiltered.</summary>
    public static void OpenRecipe(UnityEngine.Vector2 position, System.Action<RecipeProto> onReturn,
        System.Func<RecipeProto, bool>? filter, string ownerModGuid)
    {
        System.Func<object, bool>? predicate = filter == null
            ? null
            : value => value is RecipeProto recipe && filter(recipe);
        PickerRuntime.OpenRecipe(position, onReturn, new PickerRequest(PickerKind.Recipe, ownerModGuid ?? string.Empty, predicate));
    }

    /// <summary>
    /// 请求打开一个选择器，真实 UI 弹出由运行时适配层完成。
    /// Requests opening a picker; the runtime adapter opens the real UI.
    /// </summary>
    public static void Open(PickerRequest request)
    {
        DspCore.Pickers.Enqueue(request);
    }

    /// <summary>
    /// 获取所有选择器请求。
    /// Gets all picker requests.
    /// </summary>
    public static IReadOnlyList<PickerRequest> GetAll()
    {
        return DspCore.Pickers.GetAll();
    }
}
