using System;
using UnityEngine;

namespace DSPCore.Examples;

/// <summary>用标准控件编辑配方预览倍率。Edits a recipe preview multiplier with standard controls.</summary>
public static class StandardControlsExample
{
    /// <summary>在设置行中编辑默认预览名称，提交或外部修改后刷新预览。Edits the default name in a settings row and refreshes the preview after submitted or external changes.</summary>
    public static UiInputField BuildNameSetting(RectTransform parent, OptionEntry<string> name, Action<string> refresh)
    {
        var input = Ui.InputField(parent, 8, 5, 250, name, refresh, placeholder: "Preview.Name");
        input.Root.gameObject.name = "preview-name";
        return input;
    }

    /// <summary>在另一行用下拉框选择模式、用侧边标签滑条调整倍率。Uses a corner dropdown and side-labeled slider in a separate row.</summary>
    public static void BuildDisplayRow(RectTransform parent, OptionEntry<int> mode, OptionEntry<int> multiplier)
    {
        Ui.ComboBox(parent, 8, 20, corner: true).WithItems("Preview.Single", "Preview.Batch").BindOption(mode);
        Ui.Slider(parent, 250, 20, multiplier, new[] { 1, 2, 5, 10 }, width: 160, sideLabelWidth: 48);
    }

    /// <summary>在窗口内容区创建预览，确认后交给模组处理。Creates the preview and delegates confirmed edits to the mod.</summary>
    public static void Build(RectTransform parent, ItemProto item, RecipeProto recipe, SignalProto signal,
        Action<string, double> apply)
    {
        var view = Ui.ScrollView(parent, 0, 0, 300, 120);
        var root = view.Content;
        var stack = Ui.ItemSlot(root, 8, 8, item, count: 12, inc: 24);
        Ui.IconSlot(root, 60, 8, recipe);
        Ui.IconSlot(root, 112, 8, signal);
        var label = Ui.InputField(root, 8, 56, 250, placeholder: "Preview.Name");
        var factor = Ui.NumberField(root, 8, 92, 250, value: 1, min: 0.1, max: 10);
        view.SetContentHeight(130);

        stack.OnRightClick += _ => factor.SetNumber(1);
        stack.OnClick += keys =>
        {
            if (keys.Shift)
            {
                view.ScrollToTop();
                return;
            }
            string name = label.Field.text;
            if (factor.Number is not double value) return;
            UiDialogs.Confirm("Preview.Apply", "Preview.Confirm", () =>
            {
                apply(name, value);
                UiTips.Popup("Preview.Saved");
            });
        };
    }
}
