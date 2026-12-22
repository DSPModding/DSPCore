using DSPCore;

namespace ExampleMod;

public static class VirtualIconMountsExample
{
    public static void FromResourceDll(ModContext mod)
    {
        mod.UseResourceAssembly("Example.Icons.dll");
        mod.Resources.MountResourceAssembly("Example.Icons", "Assets/example/dll/");
    }

    public static void FromBundle(ModContext mod)
    {
        mod.Resources.MountAssetBundle("example-icons", "Assets/example/bundle/", "assets/icons/");
    }

    public static void FromDirectory(ModContext mod)
    {
        mod.Resources.MountIconDirectory("icons", "Assets/example/png/");
    }
}
