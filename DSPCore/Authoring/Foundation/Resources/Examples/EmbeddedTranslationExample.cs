using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("example.embedded", "Embedded Translations", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class EmbeddedTranslationExample : BaseUnityPlugin
{
    private static ModContext mod = null!;

    private void Awake()
    {
        // 只绑定一次。本插件的其他方法直接使用这个 mod。
        mod = DspCore.Bind(this);
        RegisterTranslations();
    }

    private static void RegisterTranslations()
    {
        // 按清单名前缀读取插件里的语言文件，例如 Example.Locale.en-US.json。
        mod.Localization.Load("Example.Locale");

        // 少量词条也可以直接写在代码里。未提供译文的语言会显示键本身，例如“电磁奖券”。
        mod.Localization.Add("电磁奖券", en: "Electromagnetic Ticket", ja: "電磁チケット");
        mod.Localization.Add("example.count", en: "{0} machines", zh: "{0} 台机器");
    }

    // 游戏载入语言表后，界面直接用原版 Translate() 读取当前语言。
    public static string TicketLabel() => "电磁奖券".Translate();

    // 界面需要文字时调用 CountLabel(3)。第一个参数 3 会替换 {0}，中文显示“3 台机器”。
    public static string CountLabel(int count) => "example.count".Translate(count);
}
