using HarmonyLib;

namespace DSPCore;

internal static class FactoryIdPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(InserterComponent), nameof(InserterComponent.Import))]
    private static void Inserter(ref InserterComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.filter = map.MapItem(__instance.filter);
        __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SplitterComponent), nameof(SplitterComponent.Import))]
    private static void Splitter(ref SplitterComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.outFilter = map.MapItem(__instance.outFilter);
        __instance.outFilterPreset = map.MapItem(__instance.outFilterPreset);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MonitorComponent), nameof(MonitorComponent.Import))]
    private static void Monitor(ref MonitorComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.cargoFilter = map.MapItem(__instance.cargoFilter);
        __instance.systemWarningSignalId = map.MapEncodedSignal(__instance.systemWarningSignalId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MarkerComponent), nameof(MarkerComponent.Import))]
    private static void Marker(MarkerComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.icon = map.MapEncodedSignal(__instance.icon);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PilerComponent), nameof(PilerComponent.Import))]
    private static void Piler(ref PilerComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.cacheItemId1 = (short)map.MapItem(__instance.cacheItemId1);
        __instance.cacheItemId2 = (short)map.MapItem(__instance.cacheItemId2);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SpraycoaterComponent), nameof(SpraycoaterComponent.Import))]
    private static void Spray(ref SpraycoaterComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.incItemId = map.MapItem(__instance.incItemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(FractionatorComponent), nameof(FractionatorComponent.Import))]
    private static void Fractionator(ref FractionatorComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.fluidId = map.MapItem(__instance.fluidId);
        __instance.productId = map.MapItem(__instance.productId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(MinerComponent), nameof(MinerComponent.Import))]
    private static void Miner(ref MinerComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.productId = map.MapItem(__instance.productId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(TankComponent), nameof(TankComponent.Import))]
    private static void Tank(ref TankComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.fluidId = map.MapItem(__instance.fluidId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PowerExchangerComponent), nameof(PowerExchangerComponent.Import))]
    private static void Exchanger(ref PowerExchangerComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        __instance.emptyId = map.MapItem(__instance.emptyId);
        __instance.fullId = map.MapItem(__instance.fullId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(EjectorComponent), nameof(EjectorComponent.Import))]
    private static void Ejector(ref EjectorComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.bulletId = map.MapItem(__instance.bulletId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SiloComponent), nameof(SiloComponent.Import))]
    private static void Silo(ref SiloComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.bulletId = map.MapItem(__instance.bulletId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(TurretComponent), nameof(TurretComponent.Import))]
    private static void Turret(ref TurretComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = (short)map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CargoContainer), nameof(CargoContainer.Import))]
    private static void CargoPool(CargoContainer __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        var pool = __instance.cargoPool;
        for (int i = 0; i < __instance.cursor; i++) pool[i].item = (short)map.MapItem(pool[i].item);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(StationStore), nameof(StationStore.Import))]
    private static void Store(ref StationStore __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(StationComponent), nameof(StationComponent.Import))]
    private static void Station(StationComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map == null) return;
        RemapCollections.Values(__instance.collectionIds, map.MapItem);
        if (__instance.storage != null && __instance.needs != null) __instance.UpdateNeeds();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(DroneData), nameof(DroneData.Import))]
    private static void Drone(ref DroneData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ShipData), nameof(ShipData.Import))]
    private static void Ship(ref ShipData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CourierData), nameof(CourierData.Import))]
    private static void Courier(ref CourierData __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(LocalLogisticOrder), nameof(LocalLogisticOrder.Import))]
    private static void LocalOrder(ref LocalLogisticOrder __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(RemoteLogisticOrder), nameof(RemoteLogisticOrder.Import))]
    private static void RemoteOrder(ref RemoteLogisticOrder __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(DeliveryLogisticOrder), nameof(DeliveryLogisticOrder.Import))]
    private static void DeliveryOrder(ref DeliveryLogisticOrder __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(DispenserStore), nameof(DispenserStore.Import))]
    private static void DispenserStorage(ref DispenserStore __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.itemId = map.MapItem(__instance.itemId);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(DispenserComponent), nameof(DispenserComponent.Import))]
    private static void Dispenser(DispenserComponent __instance)
    {
        var map = ProtoIdLoadContext.Current;
        if (map != null) __instance.filter = map.MapItem(__instance.filter);
    }
}
