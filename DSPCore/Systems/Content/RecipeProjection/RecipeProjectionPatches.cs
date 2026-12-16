using System.Collections.Generic;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

internal static class RecipeProjectionPatches
{
    private static readonly StringBuilder PrefixBuilder = new(16);
    private static string? cachedPrefix;
    private static int cachedFactor;
    private static int cachedSpeed;
    private static int cachedRatio;
    private static string? lastState;
    private static string? lastPrefix;
    private static string? lastDisplay;

    [HarmonyPrefix]
    [HarmonyPatch(typeof(AssemblerComponent), nameof(AssemblerComponent.SetPCState))]
    private static bool SetPCStatePrefix(ref AssemblerComponent __instance, PowerConsumerComponent[] pcPool)
    {
        if (pcPool == null || (uint)__instance.pcId >= (uint)pcPool.Length)
        {
            return true;
        }

        ref var consumer = ref pcPool[__instance.pcId];
        if (!RecipeProjectionRuntime.TryComputeRequiredEnergy(
                __instance.recipeId,
                __instance.replicating,
                __instance.speedOverride,
                __instance.extraPowerRatio,
                consumer.workEnergyPerTick,
                out var requiredEnergy))
        {
            return true;
        }

        consumer.requiredEnergy = requiredEnergy;
        return false;
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(AssemblerComponent), nameof(AssemblerComponent.InternalUpdate))]
    private static IEnumerable<CodeInstruction> InternalUpdateTranspiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code = new List<CodeInstruction>(instructions);
        var recipeTypeField = AccessTools.Field(typeof(AssemblerComponent), nameof(AssemblerComponent.recipeType));
        var extraSpeedField = AccessTools.Field(typeof(AssemblerComponent), nameof(AssemblerComponent.extraSpeed));
        var tryProduce = AccessTools.Method(typeof(RecipeProjectionPatches), nameof(ProduceProducts));

        var insertAt = -1;
        for (var i = 0; i + 3 < code.Count; i++)
        {
            if (code[i].opcode == OpCodes.Ldarg_0
                && code[i + 1].opcode == OpCodes.Ldfld && Equals(code[i + 1].operand, recipeTypeField)
                && code[i + 2].opcode == OpCodes.Ldc_I4_3
                && (code[i + 3].opcode == OpCodes.Bne_Un_S || code[i + 3].opcode == OpCodes.Bne_Un))
            {
                insertAt = i;
                break;
            }
        }

        if (insertAt < 0)
        {
            return code;
        }

        var targetIndex = -1;
        for (var i = 0; i + 2 < code.Count; i++)
        {
            if (code[i].opcode == OpCodes.Ldarg_0
                && code[i + 1].opcode == OpCodes.Ldc_I4_0
                && code[i + 2].opcode == OpCodes.Stfld && Equals(code[i + 2].operand, extraSpeedField))
            {
                targetIndex = i;
                break;
            }
        }

        if (targetIndex < 0)
        {
            return code;
        }

        var target = code[targetIndex];
        Label label;
        if (target.labels.Count > 0)
        {
            label = target.labels[0];
        }
        else
        {
            label = generator.DefineLabel();
            target.labels.Add(label);
        }

        var vanilla = generator.DefineLabel();
        var inserted = new List<CodeInstruction>
        {
            new(OpCodes.Ldarg_0),
            new(OpCodes.Ldfld, AccessTools.Field(typeof(AssemblerComponent), nameof(AssemblerComponent.recipeId))),
            new(OpCodes.Call, AccessTools.Method(typeof(RecipeProjectionRuntime), nameof(RecipeProjectionRuntime.GetOverflowMask), new[] { typeof(int) })),
            new(OpCodes.Brfalse, vanilla),
            new(OpCodes.Ldarg_0),
            new(OpCodes.Ldarg_2),
            new(OpCodes.Call, tryProduce),
            new(OpCodes.Brtrue, label),
            new(OpCodes.Ldc_I4_0),
            new(OpCodes.Ret),
        };

        if (code[insertAt].labels.Count > 0)
        {
            inserted[0].labels.AddRange(code[insertAt].labels);
            code[insertAt].labels.Clear();
        }

        code[insertAt].labels.Add(vanilla);
        code.InsertRange(insertAt, inserted);
        return code;
    }

    internal static bool ProduceProducts(ref AssemblerComponent component, int[] productRegister)
    {
        var data = component.recipeExecuteData;
        if (data == null || data.products == null || data.productCounts == null || component.produced == null)
        {
            return false;
        }

        return RecipeProjectionRuntime.TryProduceProducts(
            component.recipeType,
            RecipeProjectionRuntime.GetOverflowMask(component.recipeId),
            data.products,
            data.productCounts,
            component.produced,
            productRegister);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIAssemblerWindow), "_OnUpdate")]
    private static void AssemblerWindowUpdatePostfix(UIAssemblerWindow __instance)
    {
        if (__instance.powerIcon == null || __instance.powerIcon.color == Color.clear)
        {
            return;
        }

        var factorySystem = __instance.factorySystem;
        var assemblerId = __instance.assemblerId;
        if (factorySystem == null || factorySystem.assemblerPool == null || (uint)assemblerId >= (uint)factorySystem.assemblerPool.Length)
        {
            return;
        }

        var assembler = factorySystem.assemblerPool[assemblerId];
        if (assembler.id != assemblerId || !assembler.replicating)
        {
            return;
        }

        var factor = RecipeProjectionRuntime.GetPowerFactor(assembler.recipeId);
        if (factor < 2 || __instance.stateText == null)
        {
            return;
        }

        var prefix = GetExtraPowerPrefix(factor, assembler.recipeId, assembler.speedOverride, assembler.extraPowerRatio);
        if (prefix != null)
        {
            var state = __instance.stateText.text;
            if (state == lastDisplay) state = lastState;
            if (state != lastState || prefix != lastPrefix)
            {
                lastState = state;
                lastPrefix = prefix;
                lastDisplay = prefix + state;
            }
            __instance.stateText.text = lastDisplay;
        }
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIItemTip), nameof(UIItemTip.SetTip))]
    private static IEnumerable<CodeInstruction> SetTipTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var getter = AccessTools.PropertyGetter(typeof(RecipeProto), nameof(RecipeProto.description));
        var replacement = AccessTools.Method(typeof(RecipeProjectionPatches), nameof(ResolveRecipeDescription));
        for (var i = 0; i < code.Count; i++)
        {
            if ((code[i].opcode == OpCodes.Callvirt || code[i].opcode == OpCodes.Call) && Equals(code[i].operand, getter))
            {
                code[i].opcode = OpCodes.Call;
                code[i].operand = replacement;
            }
        }

        return code;
    }

    internal static string ResolveRecipeDescription(RecipeProto recipe)
    {
        return RecipeProjectionRuntime.ResolveRecipeDescription(recipe, recipe.description);
    }

    private static string? GetExtraPowerPrefix(int factor, int recipeId, int speedOverride, int extraPowerRatio)
    {
        if (cachedPrefix != null && cachedFactor == factor && cachedSpeed == speedOverride && cachedRatio == extraPowerRatio)
        {
            return cachedPrefix;
        }

        var watts = RecipeProjectionRuntime.ComputeExtraPowerWatts(recipeId, speedOverride, extraPowerRatio);
        PrefixBuilder.Length = 0;
        StringBuilderUtility.WriteKMGPower(PrefixBuilder, 7, watts);
        cachedFactor = factor;
        cachedSpeed = speedOverride;
        cachedRatio = extraPowerRatio;
        cachedPrefix = "[+" + PrefixBuilder.ToString().Trim() + " ]";
        return cachedPrefix;
    }
}
