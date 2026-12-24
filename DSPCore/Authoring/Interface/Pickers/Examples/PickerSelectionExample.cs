using System;
using DSPCore;
using UnityEngine;

namespace ExampleMod;

// 从主线程按钮回调打开，每次调用拥有独立的取消句柄。
// Open from a UI button callback. Each call has its own cancellation handle.
public static class PickerSelectionExample
{
    public static PickerHandle ChooseItem(ModContext mod, Component button, Action<int> saveItem) =>
        mod.PickItem()
            .Anchor(button)
            .InitialTab("items")
            .ShowLocked()
            .Draggable()
            .Filter(item => item.ID >= 9000)
            .OnSelected(item => { if (item != null) saveItem(item.ID); })
            .Open();

    public static void ChooseRecipe(ModContext mod, Component button, Action<int> saveRecipe) =>
        mod.PickRecipe()
            .Anchor(button)
            .InitialTab(TabSlot.Vanilla(2))
            .OnSelected(recipe => { if (recipe != null) saveRecipe(recipe.ID); })
            .Open();

    public static void ChooseSignal(ModContext mod, Component button, Action<int> saveSignal) =>
        mod.PickSignal()
            .Anchor(button)
            .Position(new Vector2(50f, 350f))
            .OnSelected(id => { if (id.HasValue) saveSignal(id.Value); })
            .Open();
}
