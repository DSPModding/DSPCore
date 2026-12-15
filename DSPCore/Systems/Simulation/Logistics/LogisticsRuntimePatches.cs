using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class LogisticsRuntimePatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(StationComponent), nameof(StationComponent.CalcTripEnergyCost))]
    private static void TripEnergy(StationComponent __instance, double trip, float maxSpeed, bool canWarp, ref long __result)
    {
        if (LogisticsRuntime.HasTripEnergyModifiers)
            __result = LogisticsRuntime.ResolveTripEnergy(__instance, trip, maxSpeed, canWarp, __result);
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(StationComponent), nameof(StationComponent.InternalTickRemote))]
    internal static IEnumerable<CodeInstruction> Remote(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code = instructions.ToList();
        var ship = code.FindIndex(i => i.opcode == OpCodes.Ldelema && Equals(i.operand, typeof(ShipData)));
        var setup = code.FindIndex(i => i.operand is float f && f == 600f) - 1;
        var end = code.FindIndex(i => i.operand is float f && f == 1e-5f) + 3;
        var speed = AccessTools.Field(typeof(ShipData), nameof(ShipData.uSpeed));
        var step = code.FindIndex(i => i.operand is double d && d == 1.0 / 60 && i.opcode == OpCodes.Ldc_R8);
        while (step >= 2 && !code[step - 2].LoadsField(speed))
            step = code.FindIndex(step + 1, i => i.operand is double d && d == 1.0 / 60);
        // V_39 is the distance to the destination, before obstacle avoidance computes its own norms.
        var distance = code.FindIndex(i => i.IsStloc() && i.operand is LocalBuilder local && local.LocalIndex == 39);
        if (setup < 6 || end <= setup || ship <= end || !code[ship - 1].IsLdloc() || !code[ship + 1].IsStloc()
            || distance <= ship || step <= distance || !code[distance - 1].Calls(AccessTools.Method(typeof(Math), nameof(Math.Sqrt))))
            throw new InvalidOperationException("Unexpected ship speed or distance calculation");

        var sail = generator.DeclareLocal(typeof(float));
        var warp = generator.DeclareLocal(typeof(float));
        var active = generator.DeclareLocal(typeof(bool));
        var clamp = generator.DeclareLocal(typeof(bool));
        var resume = generator.DefineLabel();
        code[ship + 2].labels.Add(resume);
        var body = new List<CodeInstruction>
        {
            new(OpCodes.Ldloc, active), new(OpCodes.Brfalse, resume),
            new(OpCodes.Ldarg_0), code[ship - 1].Clone(), new(OpCodes.Ldloc, sail), new(OpCodes.Ldloc, warp),
            new(OpCodes.Ldarga_S, (byte)3), new(OpCodes.Ldarga_S, (byte)4),
            CodeInstruction.Call(typeof(LogisticsRuntime), nameof(LogisticsRuntime.BeginShip)), new(OpCodes.Stloc, clamp)
        };
        // Repeat the game's warp eligibility and acceleration calculations with private branch labels.
        var derived = code.Take(6).Concat(code.GetRange(setup, end - setup)).ToArray();
        var labels = new Dictionary<Label, Label>();
        foreach (var i in derived)
            if (i.operand is Label target) labels[target] = generator.DefineLabel();
        foreach (var i in derived)
        {
            var copy = i.Clone();
            foreach (var label in i.labels)
                if (labels.TryGetValue(label, out var mapped)) copy.labels.Add(mapped);
            if (i.operand is Label target) copy.operand = labels[target];
            body.Add(copy);
        }
        var integrate = generator.DefineLabel();
        code[step - 1].labels.Add(integrate);
        code.InsertRange(step - 1, new[]
        {
            new CodeInstruction(OpCodes.Ldloc, clamp), new CodeInstruction(OpCodes.Brfalse, integrate),
            new CodeInstruction(OpCodes.Ldloc, code[distance].operand), new CodeInstruction(OpCodes.Ldc_I4_1),
            CodeInstruction.Call(typeof(LogisticsRuntime), nameof(LogisticsRuntime.ClampStepSpeed))
        });
        code.InsertRange(ship + 2, body);
        code.InsertRange(0, new[]
        {
            CodeInstruction.Call(typeof(LogisticsRuntime), nameof(LogisticsRuntime.HasShipSpeedModifiers)),
            new CodeInstruction(OpCodes.Stloc, active), new CodeInstruction(OpCodes.Ldarg_3), new CodeInstruction(OpCodes.Stloc, sail),
            new CodeInstruction(OpCodes.Ldarg_S, (byte)4), new CodeInstruction(OpCodes.Stloc, warp)
        });
        return code;
    }
}
