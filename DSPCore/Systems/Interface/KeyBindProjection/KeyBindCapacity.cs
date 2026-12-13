using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class KeyBindCapacity
{
    internal static IEnumerable<CodeInstruction> ReplaceFirstI4(IEnumerable<CodeInstruction> instructions, int oldValue, int newValue)
    {
        var replaced = false;
        foreach (var instruction in instructions)
        {
            if (!replaced && instruction.LoadsConstant(oldValue))
            {
                // 保留原指令上的分支目标与异常块边界。
                instruction.opcode = OpCodes.Ldc_I4;
                instruction.operand = newValue;
                replaced = true;
            }

            yield return instruction;
        }
    }
}
