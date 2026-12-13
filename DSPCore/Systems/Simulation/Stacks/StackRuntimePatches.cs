using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

[HarmonyPatch]
internal static class StackRuntimePatches
{
    internal static void Install(Harmony harmony)
    {
        harmony.PatchAll(typeof(StackRuntimePatches));
        harmony.PatchAll(typeof(StaticTablePatch));
        harmony.PatchAll(typeof(StorageImportPatch));
        harmony.PatchAll(typeof(SortGuard));
        harmony.PatchAll(typeof(DeliveryGridPatch));
        harmony.PatchAll(typeof(DeliveryRefreshPatch));
        harmony.PatchAll(typeof(TransferRollbackPatch));
    }

    private static IEnumerable<MethodBase> TargetMethods()
    {
        var names = new HashSet<string>
        {
            nameof(StorageComponent.SetFilter), nameof(StorageComponent.AddCargo), nameof(StorageComponent.AddItem),
            nameof(StorageComponent.AddItemStacked), nameof(StorageComponent.AddItemFiltered),
            nameof(StorageComponent.AddItemFilteredBanOnly), "AddItemForSort", nameof(StorageComponent.AddItemBanGridFirst),
            nameof(StorageComponent.Sort)
        };
        foreach (var method in AccessTools.GetDeclaredMethods(typeof(StorageComponent)).Where(m => names.Contains(m.Name))) yield return method;
        yield return AccessTools.Method(typeof(DeliveryPackage), nameof(DeliveryPackage.Import));
        yield return AccessTools.Method(typeof(DeliveryPackage), nameof(DeliveryPackage.SetDeliveryItem));
        foreach (var method in AccessTools.GetDeclaredMethods(typeof(DeliveryPackage)).Where(m => m.Name == nameof(DeliveryPackage.AddItem))) yield return method;
        yield return AccessTools.Method(typeof(PlayerPackageUtility), nameof(PlayerPackageUtility.AddItemToAllPackages));
        yield return AccessTools.Method(typeof(DispenserComponent), nameof(DispenserComponent.InsertIntoStoragePrecalc));
        yield return AccessTools.Method(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject));
        yield return AccessTools.Method(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity));
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var type = __originalMethod.DeclaringType;
        var storage = type == typeof(StorageComponent);
        var delivery = type == typeof(DeliveryPackage);
        var playerUtility = type == typeof(PlayerPackageUtility);
        var dispenser = type == typeof(DispenserComponent);
        var protectInsert = dispenser || __originalMethod.Name.StartsWith("Add", System.StringComparison.Ordinal) && !playerUtility;
        var stackField = AccessTools.Field(typeof(StorageComponent), nameof(StorageComponent.itemStackCount));
        var gridCount = delivery
            ? AccessTools.Field(typeof(DeliveryPackage.GRID), nameof(DeliveryPackage.GRID.count))
            : AccessTools.Field(typeof(StorageComponent.GRID), nameof(StorageComponent.GRID.count));
        var route = AccessTools.Method(typeof(StackRuntime), storage ? nameof(StackRuntime.GetStackCountsForStorage) :
            delivery ? nameof(StackRuntime.GetDeliveryStackCounts) : playerUtility ? nameof(StackRuntime.GetPlayerStackCounts) : nameof(StackRuntime.GetBoxStackCounts));
        var freeSpace = AccessTools.Method(typeof(StackRuntime), nameof(StackRuntime.FreeSpace));
        var setCount = AccessTools.Method(typeof(StackRuntime), delivery ? nameof(StackRuntime.SetDeliveryCount) : nameof(StackRuntime.SetStorageCount));
        var sumCapacity = AccessTools.Method(typeof(StackRuntime), nameof(StackRuntime.SumCapacity));
        var previousWasCount = false;
        var afterStackLoad = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Ldsfld && Equals(instruction.operand, stackField))
            {
                instruction.opcode = storage ? OpCodes.Ldarg_0 : OpCodes.Call;
                instruction.operand = storage ? null : route;
                yield return instruction;
                if (storage) yield return new CodeInstruction(OpCodes.Call, route);
                afterStackLoad = 3;
                previousWasCount = false;
                continue;
            }

            var readsCount = instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, gridCount);
            if (protectInsert && instruction.opcode == OpCodes.Sub && previousWasCount)
            {
                // The original insert paths use the signed free space as the amount moved.
                instruction.opcode = OpCodes.Call;
                instruction.operand = freeSpace;
            }
            else if (protectInsert && !dispenser && instruction.opcode == OpCodes.Stfld && Equals(instruction.operand, gridCount))
            {
                // Vanilla's full-grid branch writes capacity into count even when the grid already holds more.
                instruction.opcode = OpCodes.Call;
                instruction.operand = setCount;
            }
            else if (playerUtility && instruction.opcode == OpCodes.Add && (afterStackLoad == 1 || previousWasCount))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = sumCapacity;
            }

            if (afterStackLoad > 0) afterStackLoad--;
            previousWasCount = readsCount;
            yield return instruction;
        }
    }

    [HarmonyPatch]
    private static class TransferRollbackPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var method in AccessTools.GetDeclaredMethods(typeof(StorageComponent)).Where(m => m.Name == nameof(StorageComponent.TransferTo))) yield return method;
            yield return AccessTools.Method(typeof(UIStorageGrid), nameof(UIStorageGrid.TransferToOther));
            yield return AccessTools.Method(typeof(UIStorageGrid), "OnGridMouseDown");
            yield return AccessTools.Method(typeof(UIStorageGrid), "HandTake");
            yield return AccessTools.Method(typeof(UIStorageGrid), "HandPut");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code = instructions.ToList();
            var add = AccessTools.Method(typeof(StorageComponent), nameof(StorageComponent.AddItem), new[]
            {
                typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int).MakeByRefType()
            });
            var restore = AccessTools.Method(typeof(TransferRollbackPatch), nameof(Restore));
            for (var i = 0; i < code.Count; i++)
            {
                var instruction = code[i];
                if (!Equals(instruction.operand, add)) continue;
                // Only the rollback in HandPut asserts that the entire amount returned to the source grid.
                if (__originalMethod.Name == "HandPut" && (i + 4 >= code.Count || code[i + 4].opcode != OpCodes.Ceq)) continue;
                instruction.opcode = OpCodes.Call;
                instruction.operand = restore;
            }

            return code;
        }

        private static int Restore(StorageComponent storage, int itemId, int count, int start, int length, int inc, out int remainInc)
        {
            if (StackRuntime.TryRestoreOverflow(storage, itemId, count, start, inc))
            {
                remainInc = 0;
                return count;
            }

            return storage.AddItem(itemId, count, start, length, inc, out remainInc);
        }
    }

    [HarmonyPatch(typeof(StorageComponent), "LoadStatic")]
    private static class StaticTablePatch
    {
        private static void Postfix() => StackRuntime.OnLoadStatic();
    }

    [HarmonyPatch(typeof(StorageComponent), nameof(StorageComponent.Import))]
    private static class StorageImportPatch
    {
        private static void Postfix(StorageComponent __instance) => StackRuntime.SynchronizeStorage(__instance);
    }

    [HarmonyPatch(typeof(StorageComponent), nameof(StorageComponent.Sort))]
    private static class SortGuard
    {
        private static bool Prefix(StorageComponent __instance) => StackRuntime.CanSort(__instance);
    }

    [HarmonyPatch(typeof(DeliveryPackage), nameof(DeliveryPackage.SetDeliveryItem))]
    private static class DeliveryGridPatch
    {
        private static void Postfix(DeliveryPackage __instance, int gridIndex) =>
            StackRuntime.SynchronizeDeliveryGrid(ref __instance.grids[gridIndex]);
    }

    [HarmonyPatch]
    private static class DeliveryRefreshPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(DeliveryPackage), nameof(DeliveryPackage.Import));
            yield return AccessTools.PropertySetter(typeof(DeliveryPackage), nameof(DeliveryPackage.stackSizeMultiplier));
        }

        private static void Postfix(DeliveryPackage __instance) => StackRuntime.SynchronizeDelivery(__instance);
    }
}
