using DSPCore;

internal static class ResearchHubExample
{
    internal static void Register(ModContext mod, int alternateRocketId, int alternateSailId)
    {
        mod.RegisterMegaStructure(new MegaStructureDescriptor("hub", "hub.name")
        {
            RocketItemIds = new[] { 1503, alternateRocketId },
            SailItemIds = new[] { 1501, alternateSailId },
            LegacyTypeId = 1,
            MaxPerGalaxy = 1,
            IconId = 6006,
            AllowPowerMode = false,
            ReceiverProducts = new[] { new MegaStructureReceiverProduct(6006, 1200000000L, true) },
            FormatOverview = sphere => sphere.starData.displayName
        });
    }
}
