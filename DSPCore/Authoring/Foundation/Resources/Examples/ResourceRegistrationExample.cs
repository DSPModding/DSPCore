using DSPCore;

namespace ExampleMod;

public static class ResourceRegistrationExample
{
    public static void Register(ModContext mod)
    {
        mod.Assets("assets").UseResourceAssembly("Example.Resource.dll");
        mod.Resources.MountResourceAssembly("Example.Icons", "Assets/example/icons/");
        mod.Localization.SetDefaultLanguage("zh-CN").Load("Example.Locale");
    }
}
