using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

[HarmonyLib.HarmonyPatch(typeof(IconSet), nameof(IconSet.Create))]
internal static class CargoIconColors
{
    private static readonly Dictionary<ItemProto, (Color Face, Color Side)> Colors = new();

    internal static void Register(ItemProto item, Color face, Color side) => Colors[item] = (face, side);

    private static void Postfix(IconSet __instance) => Apply(__instance);

    internal static void Apply(IconSet atlas)
    {
        if (Colors.Count == 0 || atlas.itemDescArr == null || atlas.itemIconIndex == null) return;
        var values = atlas.itemDescArr;
        foreach (var entry in Colors)
        {
            int id = entry.Key.ID;
            if (id <= 0 || id >= atlas.itemIconIndex.Length || LDB.items.Select(id) != entry.Key) continue;
            // 原版 IconSet 每个图标占 40 个浮点数，前七组为 RGBA，随后是材质参数。
            int start = (int)atlas.itemIconIndex[id] * 40;
            if (start <= 0 || start > values.Length - 40) continue;
            for (int i = 0; i < 4; i++)
            {
                values[start + i] = entry.Value.Face[i];
                values[start + 4 + i] = entry.Value.Side[i];
                values[start + 16 + i] = i == 3 ? 1f : 0.2f;
            }
            values[start + 11] = values[start + 15] = 1f;
            values[start + 28] = 0.8f;
            values[start + 29] = 0.5f;
            values[start + 30] = values[start + 31] = 1f;
        }
        atlas.itemIconDescBuffer?.SetData(values);
    }
}
