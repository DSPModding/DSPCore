using BepInEx;
using HarmonyLib;

namespace DSPCore;

/// <summary>
/// DSPCore 的 BepInEx 插件入口，负责启动运行时桥接。
/// BepInEx plugin entry point for DSPCore, responsible for starting runtime bridges.
/// </summary>
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(NebulaBridgeLoader.NebulaApiGuid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(LegacyPluginGuids.CommonApi, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(LegacyPluginGuids.LdbTool, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(LegacyPluginGuids.DspModSave, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(LegacyPluginGuids.BuildBarTool, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class DSPCorePlugin : BaseUnityPlugin
{
    /// <summary>
    /// DSPCore 的 BepInEx GUID。
    /// BepInEx GUID for DSPCore.
    /// </summary>
    public const string PluginGuid = "org.dspmodding.dspcore";

    /// <summary>
    /// DSPCore 的 BepInEx 名称。
    /// BepInEx name for DSPCore.
    /// </summary>
    public const string PluginName = "DSPCore";

    /// <summary>
    /// DSPCore 的插件版本。
    /// Plugin version for DSPCore.
    /// </summary>
    public const string PluginVersion = DspCore.Version;

    private Harmony? harmony;

    private void Awake()
    {
        DspCore.InitializeRuntime(Logger);
        OptionRuntime.Initialize(Config);
        StackRuntime.Initialize();
        ProliferatorRuntime.Initialize();
        MultiplayerRuntime.Initialize();
        ErrorRuntime.Initialize();
        BuildBarRuntime.Initialize();
        EntityLifecycleRuntime.Initialize();
        PlanetLifecycleRuntime.Initialize();
        GalaxyLifecycleRuntime.Initialize();
        VirtualStatsRuntime.Initialize();
        BirthResourcePointSave.Initialize();
        GlobalSaveRuntime.BindGameThread();
        StableProtoIdRuntime.Initialize();
        LocalizationRuntime.Initialize();
        harmony = new Harmony(PluginGuid);
        harmony.PatchAll(typeof(ProtoRegistrationRuntimePatches));
        harmony.PatchAll(typeof(PowerNodeCapacityPatches));
        harmony.PatchAll(typeof(RecipeProjectionPatches));
        harmony.PatchAll(typeof(MatrixRuntimePatches));
        harmony.PatchAll(typeof(UILabWindowMatrixPatches));
        harmony.PatchAll(typeof(NewGamePatches));
        harmony.PatchAll(typeof(MultiProductRuntimePatches));
        harmony.PatchAll(typeof(RecipeSlotRuntimePatches));
        harmony.PatchAll(typeof(TechPagePatches));
        CombatHooks.OnFirstRegistration(() => harmony.PatchAll(typeof(CombatPatches)));
        ContentPresentationRuntime.OnFirstRegistration(() => harmony.PatchAll(typeof(ContentPresentationPatches)));
        TechPageRuntime.OnFirstPredicate(() => harmony.PatchAll(typeof(TechVisibilityPatch)));
        TechPageRuntime.OnFirstPrerequisiteOverride(() => harmony.PatchAll(typeof(TechPrerequisitePatch)));
        TechPageRuntime.OnFirstNodeRefresh(() => harmony.PatchAll(typeof(TechNodeRefreshPatch)));
        harmony.PatchAll(typeof(VeinRuntimePatches));
        harmony.PatchAll(typeof(VirtualIconRuntimePatches));
        harmony.PatchAll(typeof(IconSetAtlasPatches));
        harmony.PatchAll(typeof(CargoIconColors));
        harmony.PatchAll(typeof(ModelCapacityPatches));
        StackRuntimePatches.Install(harmony);
        harmony.PatchAll(typeof(LogisticsRuntimePatches));
        harmony.PatchAll(typeof(MegaAmmoPatches));
        harmony.PatchAll(typeof(MegaEnergyPatches));
        harmony.PatchAll(typeof(MegaStructureUi));
        harmony.PatchAll(typeof(ReceiverPatches));
        harmony.PatchAll(typeof(VirtualStatsPatches));
        harmony.PatchAll(typeof(VirtualStatsPatches.Production));
        harmony.PatchAll(typeof(VirtualStatsView));
        harmony.PatchAll(typeof(VirtualStatsView.Projection));
        harmony.PatchAll(typeof(BuildBarRuntimePatches));
        harmony.PatchAll(typeof(SaveRuntimePatches));
        ImportIdTranspiler.Install(harmony);
        harmony.PatchAll(typeof(AchievementRuntimePatches));
        harmony.PatchAll(typeof(ErrorRuntimePatches));
        harmony.PatchAll(typeof(ConflictAlertRuntime));
        harmony.PatchAll(typeof(LocalizationRuntimePatches));
        harmony.PatchAll(typeof(ProfilerRuntimePatches));
        harmony.PatchAll(typeof(TabRuntimePatches));
        harmony.PatchAll(typeof(PickerRuntimePatches));
        harmony.PatchAll(typeof(PickerSurfaceUpgrade));
        harmony.PatchAll(typeof(RecipeTypeRuntimePatches));
        harmony.PatchAll(typeof(UiWindowRuntimePatches));
        harmony.PatchAll(typeof(OptionPageRuntimePatches));
        harmony.PatchAll(typeof(KeyBindRuntimePatches));
        harmony.PatchAll(typeof(EntityLifecycleRuntimePatches));
        harmony.PatchAll(typeof(PlanetLifecycleRuntimePatches));
        harmony.PatchAll(typeof(BuildingParameterRuntimePatches));
        harmony.PatchAll(typeof(BlueprintIdentityPatches));
        harmony.PatchAll(typeof(GalaxyLifecycleRuntimePatches));
        LegacyTakeoverPatches.Install(harmony);
        PatchRuntime.ApplyRegisteredPatches(harmony);
        DiagnosticRuntime.Initialize();
        LayoutSnapshotExporter.Initialize();
        NebulaBridgeLoader.TryActivate(Logger);
        Lifecycle.RaiseStarted();
        Logger.LogInfo("DSPCore runtime bridges are initialized.");
    }

    private void Start()
    {
        if (harmony != null)
        {
            LegacyTakeoverPatches.Install(harmony);
            PatchRuntime.ApplyRegisteredPatches(harmony);
        }
        NebulaBridgeLoader.TryActivate(Logger);
    }

    private void OnDestroy()
    {
        NebulaBridgeLoader.TryDeactivate();
        VeinShader.Restore();
        MultiplayerRuntime.ClearPlanetLoads();
        MultiplayerRuntime.ClearJoinStates();
        Lifecycle.RaiseDestroyed();
        BgmOverrideRuntime.RestoreActive();
        VirtualIconRegistry.ReleaseAll();
        LegacyTakeoverPatches.Dispose();
        harmony?.UnpatchSelf();
        ErrorRuntime.Dispose();
    }

    private void Update()
    {
        BgmOverrideRuntime.Update();
        LocalizationRuntime.ApplyPendingChanges();
        KeyBindRuntime.Update();
        TabRuntime.Update();
        PickerRuntime.Update();
        MultiplayerRuntime.Update();
        Lifecycle.RaiseUpdate();
    }
}
