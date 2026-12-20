namespace DSPCore;

using BepInEx.Logging;

/// <summary>
/// 提供 DSPCore 版本和模组绑定入口。
/// Provides the DSPCore version and mod binding entry point.
/// </summary>
public static partial class DspCore
{
    /// <summary>
    /// 当前 DSPCore 标准版本。
    /// Current DSPCore standard version.
    /// </summary>
    public const string Version = "0.2.0";

    /// <summary>
    /// 全局模块注册表。
    /// Global module registry.
    /// </summary>
    internal static ModuleRegistry Modules { get; } = new();

    /// <summary>
    /// 全局补丁注册表。
    /// Global patch registry.
    /// </summary>
    internal static PatchRegistry Patches { get; } = new();

    /// <summary>
    /// 全局跨模组互操作与事件总线注册表。
    /// Global cross-mod interop and event bus registry.
    /// </summary>
    internal static InteropRegistry Interop { get; } = new();

    /// <summary>
    /// 全局存档注册表。
    /// Global save registry.
    /// </summary>
    internal static SaveRegistry Saves { get; } = new();

    /// <summary>
    /// 全局跨存档注册表。
    /// Global cross-save state registry.
    /// </summary>
    internal static SaveRegistry GlobalSaves { get; } = new();

    /// <summary>
    /// 全局原型注册门面。
    /// Global proto registration facade.
    /// </summary>
    internal static ProtoRegistryFacade ProtoRegistration { get; } = new();

    /// <summary>
    /// 全局建造栏注册表。
    /// Global build bar registry.
    /// </summary>
    internal static BuildBarRegistry BuildBar { get; } = new();

    /// <summary>
    /// 全局资源和本地化注册表。
    /// Global resource and localization registry.
    /// </summary>
    internal static ResourceRegistry Resources { get; } = new();

    /// <summary>
    /// 全局图标注册表。
    /// Global icon set registry.
    /// </summary>
    internal static IconSetRegistry Icons { get; } = new();

    /// <summary>全局堆叠修饰器注册表。 Holds the global stack modifier registry.</summary>
    internal static StackRegistry Stacks { get; } = new();

    /// <summary>全局增产修饰器注册表。 Holds the global proliferator modifier registry.</summary>
    internal static ProliferatorRegistry Proliferators { get; } = new();

    /// <summary>全局生产过程注册表。 Holds the global production process registry.</summary>
    internal static ProductionRegistry Production { get; } = new();

    /// <summary>
    /// 全局分页注册表。
    /// Global tab registry.
    /// </summary>
    internal static TabRegistry Tabs { get; } = new();

    /// <summary>
    /// 全局选择器注册表。
    /// Global picker registry.
    /// </summary>
    internal static PickerRegistry Pickers { get; } = new();

    /// <summary>
    /// 全局游戏枚举扩展注册表。
    /// Global game enum extension registry.
    /// </summary>
    internal static GameEnumRegistry GameEnums { get; } = new();

    /// <summary>
    /// 全局按键注册表。
    /// Global key binding registry.
    /// </summary>
    internal static KeyBindRegistry KeyBinds { get; } = new();

    /// <summary>
    /// 全局成就策略注册表。
    /// Global achievement policy registry.
    /// </summary>
    internal static AchievementPolicyRegistry Achievements { get; } = new();

    /// <summary>
    /// 全局错误报告器。
    /// Global error reporter.
    /// </summary>
    internal static ErrorReporter Errors { get; } = new();

    /// <summary>
    /// 全局作者声明诊断注册表。
    /// Global author declaration diagnostic registry.
    /// </summary>
    internal static DiagnosticRegistry Diagnostics { get; } = new();

    /// <summary>
    /// 全局实体组件注册表。
    /// Global entity component registry.
    /// </summary>
    internal static ComponentRegistry Components { get; } = new();

    /// <summary>
    /// 全局星球系统注册表。
    /// Global planet system registry.
    /// </summary>
    internal static PlanetSystemRegistry PlanetSystems { get; } = new();

    /// <summary>
    /// 全局建筑参数和蓝图参数注册表。
    /// Global building and blueprint parameter registry.
    /// </summary>
    internal static BuildingParameterRegistry Blueprints { get; } = new();

    /// <summary>
    /// 全局模型和预制体注册表。
    /// Global model and prefab registry.
    /// </summary>
    internal static ModelRegistry Models { get; } = new();

    /// <summary>
    /// 全局自定义矿脉注册表。
    /// Global custom vein registry.
    /// </summary>
    internal static VeinRegistry Veins { get; } = new();

    /// <summary>
    /// 全局星球主题与矿脉分布修改器注册表。
    /// Global planet theme and vein distribution modifier registry.
    /// </summary>
    internal static PlanetThemeRegistry PlanetThemes { get; } = new();

    /// <summary>
    /// 全局配置项注册表。
    /// Global option registry.
    /// </summary>
    internal static OptionRegistry Options { get; } = new();

    /// <summary>
    /// 全局可选联机桥注册表。
    /// Global optional multiplayer bridge registry.
    /// </summary>
    internal static MultiplayerRegistry Multiplayer { get; } = new();

    /// <summary>
    /// 全局恒星系统注册表。
    /// Global star system registry.
    /// </summary>
    internal static StarSystemRegistry StarSystems { get; } = new();

    /// <summary>
    /// 全局银河系统注册表。
    /// Global galaxy system registry.
    /// </summary>
    internal static GalaxySystemRegistry GalaxySystems { get; } = new();

    /// <summary>
    /// 初始化 DSPCore 的模块注册表。
    /// Initializes the DSPCore module registry.
    /// </summary>
    internal static void Initialize()
    {
        InitializeRuntime(null);
    }

    /// <summary>
    /// 指示 DSPCore 是否已经初始化。
    /// Indicates whether DSPCore has been initialized.
    /// </summary>
    internal static bool IsInitialized { get; private set; }

    internal static ManualLogSource? Logger { get; private set; }

    internal static void InitializeRuntime(ManualLogSource? logger)
    {
        if (IsInitialized)
        {
            Logger ??= logger;
            return;
        }

        Logger = logger;
        RegisterBuiltInModules();
        OptionText.RegisterBuiltInLocalizations();
        Options.RegisterPage(BuiltInSettings.Descriptor);
        IsInitialized = true;
        Modules.InitializeAll();
    }

    private static void RegisterBuiltInModules()
    {
        RegisterModule("core.lifecycle", "Module lifecycle / 模块生命周期", 0);
        RegisterModule("core.proto-registration", "Proto registration runtime bridge / 原型注册运行时桥接", 10);
        RegisterModule("core.resources", "Resource registry / 资源注册", 20);
        RegisterModule("core.build-bar", "Build bar placement / 建造栏位置", 30);
        RegisterModule("core.saves", "Save sidecar bridge / 存档桥接", 40);
        RegisterModule("core.achievements", "Achievement policy / 成就策略", 50);
        RegisterModule("core.errors", "Error diagnostics / 错误诊断", 60);
        RegisterModule("core.diagnostics", "Author declaration diagnostics / 作者声明诊断", 65);
        RegisterModule("core.components", "Entity component lifecycle / 实体组件生命周期", 70);
        RegisterModule("core.planet-systems", "Planet system lifecycle / 星球系统生命周期", 80);
        RegisterModule("core.blueprint-parameters", "Blueprint parameter blocks / 蓝图参数块", 90);
        RegisterModule("core.models", "Model and prefab augmentation / 模型和预制体扩展", 95);
        RegisterModule("core.options", "Config and option descriptors / 配置项描述", 96);
        RegisterModule("core.multiplayer", "Optional multiplayer bridge / 可选联机桥", 97);
        RegisterModule("core.networks", "Factory network queries / 工厂网络查询", 98);
        RegisterModule("core.galaxy-systems", "Star and galaxy lifecycle / 恒星和银河生命周期", 99);
        RegisterModule("core.stacks", "Stack capacity modifiers / 堆叠修饰器", 99);
        RegisterModule("core.proliferators", "Proliferator modifiers / 增产修饰器", 99);
        RegisterModule("core.production", "Production rates / 量化生产过程", 99);
        RegisterModule("core.interop", "Cross-mod interop and event bus / 跨模组互操作与事件总线", 99);
        RegisterModule("core.compat", "Compatibility / 兼容性", 100);
    }

    private static void RegisterModule(string id, string displayName, int priority)
    {
        if (!Modules.TryGet(id, out _))
        {
            Modules.Register(new ModuleDescriptor(id, displayName, null, priority));
        }
    }

    internal static OptionPage BuiltInSettings { get; } =
        new(new OptionPageDescriptor("dspcore.settings", DSPCorePlugin.PluginGuid, "DSPCore", -1000));
}
