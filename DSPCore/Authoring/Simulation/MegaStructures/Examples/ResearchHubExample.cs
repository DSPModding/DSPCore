using DSPCore;

internal static class ResearchHubExample
{
    internal static MegaStructureDescriptor Register(ModContext mod, int alternateRocketId, int alternateSailId)
    {
        return mod.CreateMegaStructure("hub", "hub.name")
            .Rockets(1503, alternateRocketId)
            .Sails(1501, alternateSailId)
            .MaxPerGalaxy(1)
            .Icon(6006)
            .AllowPowerMode(false)
            .AddReceiverProduct(6006, 1200000000L, allowAutoPile: true)
            .FormatPowerLabels(_ => new MegaStructurePowerLabels { Label1 = "hub.research".Translate() })
            .FormatOverview(sphere => sphere.starData.displayName)
            .Register();
    }
}
