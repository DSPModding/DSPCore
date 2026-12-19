using System;
using System.IO;
using HarmonyLib;

namespace DSPCore;

internal static class WorldIdPatches
{
    private static void Building(ProtoIdRemapTable map, ref short item, ref short model)
    {
        if (!map.TryMapBuildingModel(item, model, out int current)) throw new InvalidDataException($"Missing model {model} for item {item}.");
        model = checked((short)current);
        item = checked((short)map.MapItem(item));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(EntityData), nameof(EntityData.Import))]
    private static void Entity(ref EntityData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) Building(map, ref __instance.protoId, ref __instance.modelIndex);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PrebuildData), nameof(PrebuildData.Import))]
    private static void Prebuild(ref PrebuildData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        Building(map, ref __instance.protoId, ref __instance.modelIndex);
        __instance.recipeId = map.MapRecipe(__instance.recipeId);
        __instance.filterId = map.MapItem(__instance.filterId);
        var p = __instance.parameters;
        if (p == null || __instance.paramCount == 0) return;
        if ((uint)__instance.paramCount > (uint)p.Length) throw new InvalidDataException("Invalid prebuild parameters.");
        if (p.Length != __instance.paramCount) Array.Resize(ref p, __instance.paramCount);
        // 用已解析的真实模型查布局。旧数字在当前数据库中可能已属于另一种建筑。
        var layout = BuildingParameterIdRemapper.From(__instance.protoId, __instance.modelIndex);
        var tagged = BuildingParameterRuntime.DetachBlocks(ref p);
        p ??= Array.Empty<int>();
        layout.Map(p, map.Map);
        if (tagged != null)
        {
            Array.Copy(p, tagged, p.Length);
            p = BuildingParameterIdRemapper.MapBlocks(tagged, map.Map);
        }
        Array.Copy(p, __instance.parameters, p.Length);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.Import))]
    private static void Signs(PlanetFactory __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        var signs = __instance.entitySignPool;
        for (int i = 1; i < __instance.entityCursor; i++)
        {
            ref var sign = ref signs[i];
            if (sign.iconType is < 1 or > 4) continue;
            sign.iconId0 = Icon(map, sign.iconType, sign.iconId0);
            sign.iconId1 = Icon(map, sign.iconType, sign.iconId1);
            sign.iconId2 = Icon(map, sign.iconType, sign.iconId2);
            sign.iconId3 = Icon(map, sign.iconType, sign.iconId3);
        }
    }

    private static uint Icon(ProtoIdRemapTable map, uint type, uint id) => id == 0 ? 0 : type switch
    {
        1 => (uint)map.MapItem((int)id), 2 => (uint)map.MapRecipe((int)id),
        3 => (uint)map.MapTech((int)id), 4 => (uint)map.MapEncodedSignal((int)id), _ => id
    };

    [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.Import))]
    private static void Hand(Player __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null && __instance.inhandItemId > 0) __instance.SetHandItemId_Unsafe(map.MapItem(__instance.inhandItemId));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Mecha), nameof(Mecha.Import))]
    private static void MechaItems(Mecha __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.reactorItemId = map.MapItem(__instance.reactorItemId);
        __instance.ammoItemId = map.MapItem(__instance.ammoItemId);
        if (__instance.diyItems?.items != null) __instance.diyItems.items = RemapCollections.Keys(__instance.diyItems.items, map.MapItem);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MechaLab), nameof(MechaLab.Import))]
    private static void Lab(MechaLab __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemPoints.items = RemapCollections.Keys(__instance.itemPoints.items, map.MapItem);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ForgeTask), nameof(ForgeTask.Import))]
    private static void Forge(ForgeTask __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.recipeId = map.MapRecipe(__instance.recipeId);
        RemapCollections.Values(__instance.itemIds, map.MapItem);
        RemapCollections.Values(__instance.productIds, map.MapItem);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ItemChecklistPage), nameof(ItemChecklistPage.Import))]
    private static void Checklist(ItemChecklistPage __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        var items = __instance.itemRequirements;
        for (int i = 0; i < __instance.cursor; i++) items[i].id = map.MapItem(items[i].id);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ModuleFleet), nameof(ModuleFleet.Import))]
    private static void Fleet(ref ModuleFleet __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null || __instance.fighters == null) return;
        var fighters = __instance.fighters;
        for (int i = 0; i < fighters.Length; i++) fighters[i].itemId = map.MapItem(fighters[i].itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(TrashObject), nameof(TrashObject.Import))]
    private static void Trash(ref TrashObject __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.item = map.MapItem(__instance.item);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CraftData), nameof(CraftData.Import))]
    private static void Craft(ref CraftData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        if (__instance.prototype == ECraftProto.Item) Building(map, ref __instance.protoId, ref __instance.modelIndex);
        else __instance.modelIndex = (short)map.MapModel(__instance.modelIndex);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(EnemyData), nameof(EnemyData.Import))]
    private static void Enemy(ref EnemyData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.modelIndex = (short)map.MapModel(__instance.modelIndex);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(VegeData), nameof(VegeData.Import))]
    private static void Vegetation(ref VegeData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.modelIndex = (short)map.MapModel(__instance.modelIndex);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(VeinData), nameof(VeinData.Import))]
    private static void Vein(ref VeinData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.productId = map.MapItem(__instance.productId);
        __instance.modelIndex = (short)map.MapModel(__instance.modelIndex);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(RuinData), nameof(RuinData.Import))]
    private static void Ruin(ref RuinData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.modelIndex = (short)map.MapModel(__instance.modelIndex);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GeneralMissile), nameof(GeneralMissile.Import))]
    private static void Missile(ref GeneralMissile __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.modelIndex = map.MapModel(__instance.modelIndex);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(WarningData), nameof(WarningData.Import))]
    private static void Warning(ref WarningData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.signalId = map.MapEncodedSignal(__instance.signalId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(JournalData), nameof(JournalData.Import))]
    private static void Journal(JournalData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        var types = LDB.journalPatterns?.Select(__instance.patternId)?.dataTypes;
        var p = __instance.parameters;
        if (types == null || p == null) return;
        for (int i = 0; i < types.Length && i < p.Length; i++)
            if (types[i] == EJournalDataType.ItemName && p[i] is > 0 and <= int.MaxValue) p[i] = map.MapItem((int)p[i]);
    }
}
