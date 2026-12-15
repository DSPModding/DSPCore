using DSPCore;

internal static class ResearchHubExample
{
    internal static void Register(ModContext mod)
    {
        mod.RegisterMegaStructure(new MegaStructureDescriptor("hub", mod.Guid, "hub.name")
        {
            LegacyTypeId = 1,
            MaxPerGalaxy = 1,
            IconId = 6006,
            AllowPowerMode = false,
            ReceiverProducts = new[] { new MegaStructureReceiverProduct(6006, 1200000000L, true) },
            FormatOverview = sphere => sphere.starData.displayName
        });
    }
}
