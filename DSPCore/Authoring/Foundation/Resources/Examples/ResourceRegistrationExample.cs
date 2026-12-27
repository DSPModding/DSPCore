using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("example.resources", "Independent Resources", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class ResourceRegistrationExample : BaseUnityPlugin
{
    private static ModContext mod = null!;

    private void Awake()
    {
        // 只绑定一次。本插件的其他方法直接使用这个 mod。
        mod = DspCore.Bind(this);
        RegisterItems();
    }

    private static void RegisterItems()
    {
        // Awake 当场打开插件旁的两个文件。a 和 b 分别记住自己的来源。
        var a = mod.Resources.FromAssembly("A.dll");
        var b = mod.Resources.FromAssetBundle("B.bundle");
        var page = TabSlot.Vanilla(1);

        // 这里先登记回调。等原版基础数据就绪，DSPCore 才在 CreateProtos 阶段执行下面的代码。
        mod.CreateProtos(data =>
        {
            // 新增两个组件，每格最多堆叠 100 个。wp1 和 wp2 是文本图标标签。
            // 同写 icons/chip，a 取 DLL 内的 PNG，b 取包内 assets/icons/chip.png。
            data.CreateItem("物品一", EItemType.Component, 100, a.Path("icons/chip"), "wp1", page.GridIndex(1, 1));
            data.CreateItem("物品二", EItemType.Component, 100, b.Path("icons/chip"), "wp2", page.GridIndex(1, 2));
        });
    }
}
