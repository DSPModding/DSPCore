using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("com.example.virtual-icons", "Virtual Icon Mounts", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class VirtualIconMountsExample : BaseUnityPlugin
{
    private static ModContext mod = null!;

    private void Awake()
    {
        mod = DspCore.Bind(this);

        // 发行时把资源 DLL 或资源包放在插件旁。切换来源时只替换下面的 source 声明。
        var source = mod.Resources.FromAssembly("Example.Icons.dll");
        // var source = mod.Resources.FromAssetBundle("example.bundle");
        // var source = mod.Resources.FromDirectory("本地开发目录");

        // 现有 JSON 已写入 Assets/Example/chip。在导入前把 icons/chip.png 映射到这个路径。
        source.Mount("icons", "Assets/Example/");
    }
}
