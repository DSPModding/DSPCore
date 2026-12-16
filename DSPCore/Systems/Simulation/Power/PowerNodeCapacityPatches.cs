using HarmonyLib;
using PowerNetworkStructures;

namespace DSPCore;

internal static class PowerNodeCapacityPatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(PowerSystem), nameof(PowerSystem.line_arragement_for_add_node))]
    private static void EnsureCapacity(ref int[] ___tmp_state, Node node)
    {
        PowerNodeCapacity.Grow(ref ___tmp_state, node.conns.Count);
    }
}
