namespace DSPCore;

internal static class VirtualIconMountsExample
{
    private static string MachineName(ModContext mod)
    {
        const string key = "example.machine";
        mod.Resources.Text(key, "zhCN", "示例机器");
        mod.Resources.Text(key, "enUS", "Example Machine");
        return key;
    }

    internal static void FromResourceDll(ModContext mod)
    {
        mod.Resources.MountResourceAssembly("Example.Icons.dll", "Example.Icons.", "Assets/example/dll/");
        mod.Data(data => data.CreateItem("dll-machine", EItemType.Production, 50, "Assets/example/dll/machine", "dll", GridIndexes.From(2, 8, 1)).Name(MachineName(mod)));
    }

    internal static void FromBundle(ModContext mod)
    {
        mod.Resources.MountAssetBundle("example-icons", "Assets/example/bundle/", "assets/icons/");
        mod.Data(data => data.CreateItem("bundle-machine", EItemType.Production, 50, "Assets/example/bundle/machine", "bundle", GridIndexes.From(2, 8, 1)).Name(MachineName(mod)));
    }

    internal static void FromDirectory(ModContext mod)
    {
        mod.Resources.MountIconDirectory("icons", "Assets/example/png/");
        mod.Data(data => data.CreateItem("png-machine", EItemType.Production, 50, "Assets/example/png/machine", "png", GridIndexes.From(2, 8, 1)).Name(MachineName(mod)));
    }
}
