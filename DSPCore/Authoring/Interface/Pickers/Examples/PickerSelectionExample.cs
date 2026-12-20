using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - ModContext.PickItem()/PickRecipe() 链式配置一次选择器调用。
// - Anchor 负责定位与归属窗口识别，父窗口关闭销毁会话，切页取消会话。
//
// Usage:
// - Call PickItem from your window button callback.
// - The callback receives null when the picker is closed or cancelled.
public static class PickerSelectionExample
{
    public static PickerHandle OpenItemPicker(ModContext context, UnityEngine.Component triggerButton)
    {
        return context.PickItem()
            .Anchor(triggerButton)
            .InitialTab("items")
            .ShowAll()
            .Draggable()
            .Filter(item => item.ID >= 9000)
            .OnSelected(OnItemSelected)
            .OpenCancelable();
    }

    public static void OpenRecipePicker(ModContext context, UnityEngine.Component triggerButton)
    {
        context.PickRecipe()
            .InitialTab(2)
            .Anchor(triggerButton)
            .Filter(recipe => recipe.ID > 0)
            .OnSelected(recipe => { /* 取消时 recipe 为 null。null when cancelled. */ })
            .Open();
    }

    private static void OnItemSelected(ItemProto? item)
    {
        // 把 item?.ID 保存到你的配置、UI 状态或功能声明中。
        // Store item?.ID in your config, UI state, or feature declaration.
    }
}
