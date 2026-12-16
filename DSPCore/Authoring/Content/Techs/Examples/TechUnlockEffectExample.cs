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
    private const string Owner = "com.example.my-mod";
    private const int SlotEffectKey = 1701;

    public static void Register(TechProto slotTech)
    {
        Techs.OnUnlockEffect(SlotEffectKey, Owner, (history, value, level) =>
        {
            // 科技解锁生效后调用，效果键与 level 来自 UnlockTechFunction。
            // Runs after the tech unlock applies, with the effect key and level from UnlockTechFunction.
        });
        Techs.SetUnlockEffectText(SlotEffectKey, Owner, (tech, value) =>
            "自定义栏位数量".Translate() + " +" + (int)(value > 0.0 ? value + 0.5 : value - 0.5));

        slotTech.UnlockFunctions = new[] { SlotEffectKey };
        slotTech.UnlockValues = new[] { 1.0 };
    }
}
