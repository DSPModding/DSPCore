using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧选择器入口。
/// Author-facing picker entry point.
/// </summary>
public static class Pickers
{
    /// <summary>在指定位置立即打开物品选择器。Opens the item picker immediately at the requested position.</summary>
    public static void OpenItem(UnityEngine.Vector2 position, System.Action<ItemProto> onReturn, bool showLocked = false)
    {
        var picker = UIRoot.instance?.uiGame?.itemPicker;
        if (picker != null && picker.inited && !picker.active) UIItemPicker.showAll = showLocked;
        UIItemPicker.Popup(position, onReturn);
    }

    /// <summary>立即打开配方选择器，保留原始回调以便调用方定位和关闭窗口。Opens the recipe picker immediately and preserves callback identity for positioning and closing.</summary>
    public static void OpenRecipe(UnityEngine.Vector2 position, System.Action<RecipeProto> onReturn,
        System.Func<RecipeProto, bool> filter, string ownerModGuid)
    {
        PickerRuntime.OpenRecipe(position, onReturn, new PickerRequest(PickerKind.Recipe, ownerModGuid,
            value => value is RecipeProto recipe && filter(recipe)));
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
