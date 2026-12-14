using System.Collections.Generic;
using HarmonyLib;

namespace DSPCore;

internal static class StatisticIdPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.Import))]
    private static void History(GameHistoryData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        int Feature(int key) => RemapCollections.Feature(key, map);
        __instance.featureKeys = RemapCollections.Set(__instance.featureKeys, Feature);
        __instance.featureValues = RemapCollections.Keys(__instance.featureValues, Feature);
        var property = __instance.propertyData;
        if (property == null) return;
        void Items(List<IDCNT> entries)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var item = entries[i];
                item.id = map.MapItem(item.id);
                entries[i] = item;
            }
        }
        Items(property.totalProduction);
        Items(property.totalConsumption);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GamePrefsData), nameof(GamePrefsData.Import))]
    private static void Prefs(GamePrefsData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.pickFilters = RemapCollections.Keys(__instance.pickFilters, map.MapItem);
        __instance.globalEnemyDropBans = RemapCollections.Set(__instance.globalEnemyDropBans, map.MapItem);
        __instance.customEnemyDropSettings = RemapCollections.Keys(__instance.customEnemyDropSettings, key => RemapCollections.DropKey(key, map));
        __instance.replicatorMultipliers = RemapCollections.Keys(__instance.replicatorMultipliers, map.MapRecipe);
        __instance.tutorialShowing = RemapCollections.Set(__instance.tutorialShowing, map.MapTutorial);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(FactoryProductionStat), nameof(FactoryProductionStat.Import))]
    private static void ProductIndices(FactoryProductionStat __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.productIndices = RemapCollections.Indexed(__instance.productIndices, 12000, map.MapItem);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AstroTrafficStat), nameof(AstroTrafficStat.Import))]
    private static void TrafficIndices(AstroTrafficStat __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.itemIndices = RemapCollections.Indexed(__instance.itemIndices, 12000, map.MapItem);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AstroKillStat), nameof(AstroKillStat.Import))]
    private static void KillPool(AstroKillStat __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        var pool = RemapCollections.Indexed(__instance.killStatPool, ModelProto.MAX_ARRAY_SIZE, map.MapModel);
        for (int i = 0; i < pool.Length; i++)
            if (pool[i] != null) pool[i].modelIndex = i;
        __instance.killStatPool = pool;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ProductStat), nameof(ProductStat.Import))]
    private static void Product(ProductStat __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(TrafficStat), nameof(TrafficStat.Import))]
    private static void Traffic(TrafficStat __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AstroItemProductionStatPlan), nameof(AstroItemProductionStatPlan.Import))]
    private static void ProductionPlan(AstroItemProductionStatPlan __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AstroStorageStatPlan), nameof(AstroStorageStatPlan.Import))]
    private static void StoragePlan(AstroStorageStatPlan __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ProductionStatistics), nameof(ProductionStatistics.Import))]
    private static void FavoriteItems(ProductionStatistics __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null && __instance.favoriteIds != null)
            __instance.favoriteIds = RemapCollections.Indexed(__instance.favoriteIds, 12000, map.MapItem);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(KillStatistics), nameof(KillStatistics.Import))]
    private static void FavoriteModels(KillStatistics __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null && __instance.favoriteIds != null)
            __instance.favoriteIds = RemapCollections.Indexed(__instance.favoriteIds, ModelProto.MAX_ARRAY_SIZE, map.MapModel);
    }
}
