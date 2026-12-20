namespace DSPCore;

internal static class MegaStructureUiText
{
    internal const string RequestFailedKey = "DSPCore.MegaStructures.RequestFailed";
    internal const string IncompatibleModeKey = "DSPCore.MegaStructures.IncompatibleMode";
    internal const string PowerModeKey = "DSPCore.MegaStructures.PowerMode";
    internal const string ApplyPlanetKey = "DSPCore.MegaStructures.ApplyPlanet";
    internal const string VanillaKey = "DSPCore.MegaStructures.Vanilla";

    internal static string RequestFailed => Translate(RequestFailedKey, "Request failed");
    internal static string IncompatibleMode => Translate(IncompatibleModeKey, "Incompatible mode");
    internal static string PowerMode => Translate(PowerModeKey, "Power");
    internal static string ApplyPlanet => Translate(ApplyPlanetKey, "Apply to whole planet");
    internal static string Vanilla => Translate(VanillaKey, "Dyson Sphere");

    internal static void RegisterBuiltInLocalizations()
    {
        Register(RequestFailedKey, "zh-CN", "请求失败");
        Register(RequestFailedKey, "en-US", "Request failed");
        Register(IncompatibleModeKey, "zh-CN", "模式不匹配");
        Register(IncompatibleModeKey, "en-US", "Incompatible mode");
        Register(PowerModeKey, "zh-CN", "直接发电");
        Register(PowerModeKey, "en-US", "Power");
        Register(ApplyPlanetKey, "zh-CN", "应用至全星球");
        Register(ApplyPlanetKey, "en-US", "Apply to whole planet");
        Register(VanillaKey, "zh-CN", "戴森球");
        Register(VanillaKey, "en-US", "Dyson Sphere");
    }

    private static void Register(string key, string language, string value)
    {
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, language, value, DSPCorePlugin.PluginGuid));
    }

    private static string Translate(string key, string fallback)
    {
        try { return ModResources.Translate(key, fallback: fallback); }
        catch { return fallback; }
    }
}
