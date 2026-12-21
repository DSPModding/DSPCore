using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - 用自定义效果键让科技在解锁时执行模组逻辑，并在科技面板显示对应文本。
//
// Usage:
// - Register a custom effect key so the tech runs mod logic on unlock and shows its own panel text.
public static class TechUnlockEffectExample
{
    private const int SlotEffectKey = 1701;

    public static void Register(ModContext mod, TechProto slotTech, System.Action<int> addSlots)
    {
        if (!mod.RegisterTechUnlockEffect(SlotEffectKey,
            (history, value, level) => addSlots((int)value),
            text: (tech, value) => "自定义栏位数量".Translate() + " +" + (int)value)) return;

        slotTech.UnlockFunctions = new[] { SlotEffectKey };
        slotTech.UnlockValues = new[] { 1.0 };
    }
}
