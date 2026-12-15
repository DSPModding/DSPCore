using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

[HarmonyLib.HarmonyPatch(typeof(IconSet), nameof(IconSet.Create))]
internal static class CargoIconColors
{
    private static readonly Dictionary<ItemProto, (float[] Values, bool ColorsOnly, int Order)> Materials = new();
    private static int order;
    private static readonly Dictionary<int, (float[] Values, int Order)> ById = new();

    internal static void Register(int itemId, IconToolNew.IconDesc desc)
    {
        if (itemId <= 0 || itemId >= 12000) throw new ArgumentOutOfRangeException(nameof(itemId));
        ById[itemId] = (Snapshot(desc), ++order);
    }

    internal static void Register(ItemProto item, Color face, Color side)
    {
        Materials[item] = (Snapshot(CreateDefault(face, side)), true, ++order);
    }

    internal static void Register(ItemProto item, IconToolNew.IconDesc material)
    {
        if (item == null) throw new ArgumentNullException(nameof(item));
        if (material == null) throw new ArgumentNullException(nameof(material));
        Materials[item] = (Snapshot(material), false, ++order);
    }

    private static void Postfix(IconSet __instance) => Apply(__instance);

    internal static void Apply(IconSet atlas)
    {
        if ((ById.Count == 0 && Materials.Count == 0) || atlas.itemDescArr == null || atlas.itemIconIndex == null) return;
        var values = atlas.itemDescArr;
        foreach (var pair in ById)
        {
            if (pair.Key >= atlas.itemIconIndex.Length) continue;
            var offset = (int)atlas.itemIconIndex[pair.Key] * 40;
            if (offset > 0 && offset <= values.Length - 40) pair.Value.Values.CopyTo(values, offset);
        }
        foreach (var entry in Materials)
        {
            int id = entry.Key.ID;
            if (id <= 0 || id >= atlas.itemIconIndex.Length || LDB.items.Select(id) != entry.Key) continue;
            // 原版 IconSet 每个图标占 40 个浮点数：七组 RGBA，随后是十二个材质标量。
            int start = (int)atlas.itemIconIndex[id] * 40;
            if (start <= 0 || start > values.Length - 40) continue;
            if (ById.TryGetValue(id, out var byId) && byId.Order > entry.Value.Order) continue;
            var material = entry.Value.Values;
            if (!entry.Value.ColorsOnly) material.CopyTo(values, start);
            else
            {
                // The original color helper only touches these fields. Keep the atlas's other material settings.
                Array.Copy(material, 0, values, start, 8);
                values[start + 11] = values[start + 15] = 1f;
                Array.Copy(material, 16, values, start + 16, 4);
                Array.Copy(material, 28, values, start + 28, 4);
            }
        }
        atlas.itemIconDescBuffer?.SetData(values);
    }

    private static IconToolNew.IconDesc CreateDefault(Color face, Color side)
    {
        return new IconToolNew.IconDesc
        {
            faceColor = face,
            sideColor = side,
            faceEmission = new Color(0f, 0f, 0f, 1f),
            sideEmission = new Color(0f, 0f, 0f, 1f),
            iconEmission = new Color(0.2f, 0.2f, 0.2f, 1f),
            metallic = 0.8f,
            smoothness = 0.5f,
            solidAlpha = 1f,
            iconAlpha = 1f
        };
    }

    private static float[] Snapshot(IconToolNew.IconDesc material)
    {
        if (material == null) throw new ArgumentNullException(nameof(material));
        var values = new float[40];
        WriteColor(material.faceColor, values, 0);
        WriteColor(material.sideColor, values, 4);
        WriteColor(material.faceEmission, values, 8);
        WriteColor(material.sideEmission, values, 12);
        WriteColor(material.iconEmission, values, 16);
        WriteColor(material.reserved0, values, 20);
        WriteColor(material.reserved1, values, 24);
        values[28] = material.metallic;
        values[29] = material.smoothness;
        values[30] = material.solidAlpha;
        values[31] = material.iconAlpha;
        values[32] = material.iconVari;
        values[33] = material.liquidity;
        values[34] = material.prop0;
        values[35] = material.prop1;
        values[36] = material.prop2;
        values[37] = material.prop3;
        values[38] = material.prop4;
        values[39] = material.prop5;
        return values;
    }

    private static void WriteColor(Color color, float[] values, int offset)
    {
        for (int i = 0; i < 4; i++)
        {
            values[offset + i] = color[i];
        }
    }
}
