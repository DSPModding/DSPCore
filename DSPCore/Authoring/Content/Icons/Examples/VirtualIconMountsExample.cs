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
        mod.Data(data => data.CreateItem("dll-machine").Name(MachineName(mod)).Icon("Assets/example/dll/machine"));
    }

    internal static void FromBundle(ModContext mod)
    {
        mod.Resources.MountAssetBundle("example-icons", "Assets/example/bundle/", "assets/icons/");
        mod.Data(data => data.CreateItem("bundle-machine").Name(MachineName(mod)).Icon("Assets/example/bundle/machine"));
    }

    internal static void FromDirectory(ModContext mod)
    {
        mod.Resources.MountIconDirectory("icons", "Assets/example/png/");
        mod.Data(data => data.CreateItem("png-machine").Name(MachineName(mod)).Icon("Assets/example/png/machine"));
    }
}
