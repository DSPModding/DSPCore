namespace DSPCore;

internal static class VirtualIconMountsExample
{
    internal static void FromResourceDll(ModContext mod)
    {
        mod.MountResourceAssembly("Example.Icons.dll", "Example.Icons.", "Assets/example/dll/");
        mod.Data(data => data.CreateItem("dll-machine", "示例机器", "Example Machine").Icon("Assets/example/dll/machine"));
    }

    internal static void FromBundle(ModContext mod)
    {
        mod.MountAssetBundle("example-icons", "Assets/example/bundle/", "assets/icons/");
        mod.Data(data => data.CreateItem("bundle-machine", "示例机器", "Example Machine").Icon("Assets/example/bundle/machine"));
    }

    internal static void FromDirectory(ModContext mod)
    {
        mod.MountIconDirectory("icons", "Assets/example/png/");
        mod.Data(data => data.CreateItem("png-machine", "示例机器", "Example Machine").Icon("Assets/example/png/machine"));
    }
}
