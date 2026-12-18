using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class KeyBindCapacity
{
    internal static int Current = 512;

    internal static IEnumerable<CodeInstruction> ReplaceFirstI4(IEnumerable<CodeInstruction> instructions, int oldValue)
    {
        var replaced = false;
        foreach (var instruction in instructions)
        {
            if (!replaced && instruction.LoadsConstant(oldValue))
            {
                // 保留原指令上的分支目标与异常块边界。
                instruction.opcode = OpCodes.Ldsfld;
                instruction.operand = typeof(KeyBindCapacity).GetField(nameof(Current),
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                replaced = true;
            }

            yield return instruction;
        }
    }
}
