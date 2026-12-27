using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static readonly List<string> Failures = new();

    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--vein-shaders") { VerifyVeinShaders(args[1]); return 0; }
        if (args.Length == 2 && args[0] == "--installed-content")
        {
            InstalledContent(Path.GetFullPath(args[1]));
            VerifyIconSetShaders(Path.GetFullPath(Path.Combine(args[1], "..", "resources.assets")));
            Console.WriteLine("[PASS] Installed game translations and icon tags");
            return 0;
        }
        var cases = new List<(string Name, Action Test)>();
        void Run(string name, Action test) => cases.Add((name, test));
        Run("Legacy tab projection", LegacyTabRouting);
        Run("Legacy key projection", LegacyKeyRouting);
        Run("Legacy proto injection", LegacyProtoRouting);
        Run("HUD lifecycle and input", HudTests);
        Run("File content, stable references and layout", ContentFileTests);
        Run("Building, components, recipes and research through LDB projection", ContentWorkflow);
        Run("Invalid declarations cannot consume IDs or alter existing content", InvalidContent);
        Run("Entity upgrade reconciliation", EntityUpgrades);
        Run("Factory worker completion and serial isolation", ParallelFactoryTicks);
        Run("KeysConflictAndPatchRegressionTests", KeysConflictAndPatchRegressionTests);
        Run("KeyBindValidationAndPersistenceTests", KeyBindValidationAndPersistenceTests);
        Run("BuildBarPlayerInteractionRegressionTests", BuildBarPlayerInteractionRegressionTests);
        Run("Technology example publishes valid rewards and text icon", TechExampleRegistration);
        Run("Prepared recipe registers in Data", RecipeExampleRegistration);
        Run("Prepared tutorial registers in Data", TutorialExampleRegistration);
        Run("ProtoPipelinePhaseTests", ProtoPipelinePhaseTests);
        Run("ProtoPipelineRejectedRangeTests", ProtoPipelineRejectedRangeTests);
        Run("ProtoPipelineInvalidUnlockTests", ProtoPipelineInvalidUnlockTests);
        Run("ProtoPipelineLegacyTimingTests", ProtoPipelineLegacyTimingTests);
        Run("ProtoPipelineLegacyLifecycleTests", ProtoPipelineLegacyLifecycleTests);
        Run("World projection boundaries", WorldProjectionBoundaries);
        Run("Resource lifecycle regression", ResourceLifecycleRegression);
        Run("RecipeCategoryTests", RecipeCategoryTests);
        Run("RecipeContentFileTests", RecipeContentFileTests);
        Run("RecipeTypeAuthoringTests", RecipeTypeAuthoringTests);
        Run("RecipePickerBoundaryTests", RecipePickerBoundaryTests);
        Run("MultiplayerDeliveryOwnership", MultiplayerDeliveryOwnership);
        Run("NebulaCloseReasonBudget", NebulaCloseReasonBudget);
        Run("NebulaScopedClientDelivery", NebulaScopedClientDelivery);
        Run("NebulaBridgeFallbackAndEarlyPackets", NebulaBridgeFallbackAndEarlyPackets);
        Run("MenuWindowUpdateAndDialogEscape", MenuWindowUpdateAndDialogEscape);
        Run("OptionPreviewAndSliderPositions", OptionPreviewAndSliderPositions);
        Run("GridFormFieldGeometry", GridFormFieldGeometry);
        Run("ReleaseOnlyOwnedInputFocus", ReleaseOnlyOwnedInputFocus);
        Run("ReinspectClosedBuildingWindow", ReinspectClosedBuildingWindow);
        Run("OptionRangePrecisionAndValidation", OptionRangePrecisionAndValidation);
        Run("VirtualStatsPendingRoundTrip", VirtualStatsPendingRoundTrip);
        Run("VirtualStatsMutationBoundary", VirtualStatsMutationBoundary);
        Run("MegaReceiverAuthority", MegaReceiverAuthority);
        Run("MegaTickIsolation", MegaTickIsolation);
        Run("BlueprintVetoAndCount", BlueprintVetoAndCount);
        Run("BlueprintStrictMap", BlueprintStrictMap);
        Run("Entity upgrade notifications", EntityUpgradeLifecycle);
        Run("Scoped building windows and inspector ownership", BuildingWindowTests);
        Run("Input isolation and settings actions", KeyBindAndOptionActionTests);
        Run("Builder phase authoring", BuilderPhaseAuthoringTests.Run);
        Run("SaveAuto typed remapping and damaged collections", AutoProtoRemapTests);
        Run("Enum ownership and validation", EnumBoundaryTests.Run);
        Run("Registry validation, snapshots and null lifecycle factories", RegistryBoundaryTests.Run);
        Run("System registration boundaries", SystemBoundaryTests);
        Run("Grid and display registration", DisplayBoundaryTests);
        Run("Build bar deferred failures", BuildBarBoundaryTests.Run);
        Run("Key bind and build bar category 9", KeyBindBuildBarOrderTests);
        Run("Grouped build bar layout", GroupedBuildBarTests);
        Run("Scoped authoring ownership", ScopedAuthoringTests);
        Run("Scoped interface ownership", ScopedInterfaceTests);
        Run("Scoped interop and multiplayer ownership", ScopedInteropMultiplayerTests);
        Run("Scoped proto ownership", ScopedProtoTests);
        Run("Scoped simulation ownership", ScopedSimulationTests);
        Run("Vanilla achievement policy", AchievementPolicyTests);
        Run("Vein identity", VeinIdentityTests);
        Run("Model pipeline", ModelPipelineTests);
        Run("Interface convenience", InterfaceConvenienceTests);
        Run("Research chain", ResearchChainTests);
        Run("MegaStructure presets", MegaPresetTests);
        Run("MegaStructures multi-ammo routing", MultiAmmoTests);
        Run("New game option reentry", NewGameBoundaryTests.Run);
        Run("Patch registration and retry", PatchBoundaryTests);
        Run("Audio overrides and recovery", AudioBankTests.Run);
        Run("Virtual empty queries and snapshots", VirtualEmptyQueriesAndSnapshots);
        Run("Virtual reference speed filtering", VirtualReferenceSpeedFiltering);
        Run("Virtual corrupt history isolation", VirtualCorruptHistoryIsolation);
        Run("Power node capacity and scratch buffer reuse", () =>
        {
            var buffer = new int[2048];
            var initial = buffer;
            PowerNodeCapacity.Grow(ref buffer, 2048);
            True(ReferenceEquals(initial, buffer), "reuse at capacity");
            PowerNodeCapacity.Grow(ref buffer, 2049);
            Equal(4096, buffer.Length, "double on overflow");
            PowerNodeCapacity.Grow(ref buffer, 9000);
            Equal(9000, buffer.Length, "large jump");
        });
        Run("Recipe power and overflow", RecipeProjectionTests);
        Run("Recipe projection regressions", RecipeProjectionRegressions);
        Run("New games and birth points", NewGameTests);
        Run("Research matrices", MatrixTests);
        Run("Matrix registry conflicts", MatrixRegistryConflictTests);
        Run("Matrix ordering and runtime caches", MatrixOrderAndRuntimeCacheTests);
        Run("Multi-product layout", MultiProductTests);
        Run("Extended recipe ingredient slots", RecipeSlotTests);
        Run("Fixed vein registrations", VeinRegistrationTests);
        Run("Tech page without tech database", TechPageWithoutDatabaseRegression);
        Run("Matrix late registration and lab window init regressions", MatrixLateRegistrationRegression);
        Run("Vein slot order and normalization regressions", VeinSlotOrderAndNormalizationRegression);
        Run("Vein animation vanilla isolation regressions", VeinAnimationVanillaIsolationRegression);
        Run("Theme rare vein final projection regressions", ThemeRareVeinProjectionRegression);
        Run("Production mask rebuild after vein and theme projection", ProductionMaskRebuildRegression);
        Run("Atomic theme declarations", AtomicThemeDeclarations);
        Run("Blueprint block ownership", BlueprintOwnership);
        Run("Logistics predicate reentry", LogisticsReentry);
        Run("Custom item types and matcher composition", GameEnumCompositionTests);
        Run("Translation tables", TranslationTableTests);
        Run("Named save recovery", NamedSaveTests);
        Run("Automatic text and comparer compatibility", AutoTextRoundTrip);
        Run("Picker lifetime", PickerLifetimeTests);
        Run("Paging and selection", PagingTests);
        Run("UI controls, paging detail and reentry", UiControlsReentryTests);
        Run("Standard UI controls and focus isolation", StandardControlsTests);
        Run("Option metadata", OptionMetadataTests);
        Run("Exclusive domains, diagnostics and headless alert guard", ExclusiveDomainsTests);
        Run("Default mod type and conflict gates", DefaultModKindAndConflictGate);
        Run("Vanilla proto field mutation audit and adapter ordering", VanillaMutationTests);
        Run("Harmony collision classification and diagnostic snapshot", HarmonyCollisionTests);
        Run("Stellar depth, rotation, sphere indexing and steady draws", StellarMappingTests);
        Run("Verta frame layout and pose baking", VertaFrameTests);
        Run("Ship speed, clamp, energy and modifier disposal", LogisticsTests);
        Run("Stellar assignments, constraints and legacy migration", StellarAssignments);
        Run("Silo and ejector priorities and steady allocation", StellarRoutes);
        Run("Receiver product, heat, piling and blueprint blocks", ReceiverProducts);
        Run("MegaStructure editor refresh and localization", MegaStructureUiTests.Run);
        Run("Receiver output validation, leftover and full pile", ReceiverOutputRegression);
        Run("Legacy structure import uses loading semantics without sync", LegacyImportLoading);
        Run("Client receiver requests do not write local or host state", ReceiverClientRequestDoesNotWriteHost);
        Run("Host authority, join table and receiver broadcasts", StellarNetwork);
        Run("Receiver snapshot applies pending assignments before the first tick", EarlyReceiverSnapshot);
        Run("Dynamic virtual source removal and compact slots", VirtualRemoval);
        Run("Virtual history before registration and save isolation", VirtualDeferredImport);
        Run("Virtual factory tails, storage and keyed save round-trip", VirtualFactories);
        Run("Virtual index partitioning and steady lookup", VirtualPartition);
        Run("Key capacity preserves branch targets", KeyCapacityTargets);
        Run("Translations before vanilla validation", LanguageValidation);
        Run("Inventory Display Lifecycle", InventoryDisplayLifecycle);
        Run("Stable builder declarations", StableBuilderDeclarations);
        Run("Bound simulation operations", SimulationContextTests);
        Run("Cargo Color Projection", CargoColorProjection);
        Run("Localization Tables", LocalizationTables);
        Run("Tech page defaults, overrides and remapped IDs", TechPages);
        Run("Tech visibility and allocation-free lookups", TechVisibility);
        Run("Tech prerequisites and cost alignment", TechRequirements);
        Run("Tech connections and derived costs after phase edits", TechDependencies);
        Run("Tech page branch rewriting", TechBranches);
        Run("Cargo material, 40 floats and buffer upload", CargoMaterialTests);
        Run("Mod-scoped option values and snapshots", OptionScopeTests);
        Run("Bundle mounts and model material overrides", BundleTests);
        Run("Loot tabs and wide grids", GridUpgradeTests);
        Run("Composite recipe machines", CompositeTests);
        Run("Profiler samples and reset", ProfilerTests);
        Run("Localization awake and explicit fallback", LocalizationAwakeAndExplicitFallback);
        Run("Profiler localized labels", ProfilerLocalizedLabels);
        Run("Pager localized labels", PagerLocalizedLabels);
        Run("Research result localization refresh", ResearchResultLocalizationRefresh);
        Run("Virtual stats localization refresh", VirtualStatsLocalizationRefresh);
        Run("Session Subscriptions", SessionSubscriptions);
        Run("Simulation registration", SimulationRegistrationTests);
        Run("Content phase registration", ContentPhaseRegistrationTests);
        Run("Interface subscriptions", InterfaceSubscriptionTests);
        Run("Multiplayer authoring", MultiplayerAuthoringTests);
        Run("Multiplayer Context Dispatch", MultiplayerContextDispatch);
        Run("Nebula envelope routing before role publication", EnvelopeRouting);
        Run("Nebula Routing", NebulaRouting);
        Run("Nebula strict identity handshake", NebulaIdentity);
        Run("Sorted mod sync digest and isolated join state", ModSyncHandshake);
        Run("Join version mismatch, malformed frames and callback errors", ModSyncErrors);
        Run("Automatic planet sync, retries and teardown", PlanetSync);
        Run("Binary sends and host relay context", BinaryPackets);
        Run("Multiplayer registry validation, ownership and reentry", MultiplayerRegistryBoundaries);
        Run("Legacy Native Precedence", LegacyNativePrecedence);
        Run("Legacy Inspection And Limits", LegacyInspectionAndLimits);
        Run("Legacy Malformed Files", LegacyMalformedFiles);
        Run("BuildBar conflicts and overrides", BuildBarConflictsAndOverrides);
        Run("Stable proto ID mapping", StableProtoIdMapping);
        Run("Proto registration phase boundaries", ProtoRegistrationPhases);
        Run("Stable model reuse across facades", StableModelReuse);
        Run("Stable ID load recovery", StableIdLoadRecovery);
        Run("Stable ID write rollback and batch retry", StableIdWriteFailures);
        Run("Stable legacy rule validation and immutable snapshots", StableLegacyRulesAndSnapshots);
        Run("Cross-module legacy remap scoping", CrossModuleLegacyRemap);
        Run("Proto snapshot and remap null validation", ProtoSnapshotNullValidation);
        Run("Stable model range shrink and no-op reload", StableModelRanges);
        Run("Active proto metadata limits", ActiveProtoMetadata);
        Run("Proto group validation isolation", ProtoGroupIsolation);
        Run("Stable model segment validation", StableModelSegmentValidation);
        Run("Save identity footer and preflight gate", SaveIdGate);
        Run("Remap cycles, features and indexed statistics", RemapCollectionTests);
        Run("Scoped legacy buildings and remap callback order", LegacyRemapScope);
        Run("Legacy building aliases, variants and overlapping rules", LegacyBuildingRules);
        Run("Legacy inspection failures by owner and activation", LegacyInspectionFailures);
        Run("Hash allocation and model ranges", AllocationPolicy);
        Run("Stable buildings, signals and tutorials", StableContent);
        Run("Snapshot and one-step remap", SnapshotAndRemap);
        Run("Options import and export", OptionsImportAndExport);
        Run("SaveBlock and AutoSave", SaveBlockAndAutoSave);
        Run("Global data legacy migration", GlobalSaveOverview);
        Run("Localization fallback and overrides", LocalizationFallbackAndOverrides);
        Run("Resource roots resolve and read files", ResourceRootsResolveAndReadFiles);
        Run("Icon runtime loading and binding", IconRuntimeLoadingAndBinding);
        Run("Independent DLL and bundle resources", IndependentResources);
        Run("Virtual icon mounts and normalized PNGs", MountedIconTests.Run);
        Run("Icon mount integrity and corrupted icon data", IconMountIntegrityTests.Run);
        Run("Stack scopes, aggregation, and overfilled grids", StackTests.Run);
        Run("Proliferator aggregation and Cargo table synchronization", ProliferatorTests.Run);
        Run("Production recipe rates, machines and net flows", ProductionRecipes);
        Run("Production custom recipe restrictions and invalidation", ProductionRecipeTypes);
        Run("Production live Cargo tables and power", ProductionModifiers);
        Run("Production fractionation throughput and probability", ProductionFractionation);
        Run("Post-load calculator routes for vanilla and custom towers", TowerCalculatorRoutes);
        Run("Production parameters and scenario overrides", ProductionParameters);
        Run("Production registration and fault isolation", ProductionProviders);
        Run("Game enum type declarations", GameEnumTypeDeclarations);
        Run("Proto cache rebuild continues after failed step", ProtoCacheRebuildContinuesAfterFailedStep);
        Run("Proto cache rebuild filters items without prefab desc", ProtoCacheRebuildFiltersItemsWithoutPrefabDesc);
        Run("Picker layout fallback", PickerLayoutFallback);
        Run("Blueprint tagged parameter blocks", BlueprintTaggedParameterBlocks);
        Run("Sparse blueprint identity round trip", BlueprintRoundTrip);
        Run("Building parameter ID layouts", BlueprintLayouts);
        Run("Blueprint parameter detach defaults", BlueprintParameterDetachDefaults);
        Run("Blueprint parameter miner reused buffer", BlueprintParameterMinerReusedBuffer);
        Run("Blueprint parameter descriptor failure isolation", BlueprintParameterDescriptorFailureIsolation);
        Run("Blueprint parameter prebuild copy merge", BlueprintParameterPrebuildCopyMerge);
        Run("Local inventory and reconnect identity", InventoryLocalAccessAndReconnectIdentity);
        Run("Save contexts and replacement", SaveContextRegistrations);
        Run("Independent remap subscriptions", SaveRemapSubscriptions);
        Run("Mod-local registration isolation", LocalRegistrationIsolation);
        Run("Reject incomplete content", CompleteRecipeOrNothing);
        Run("Tab ownership and position", TabOwnershipAndPosition);
        Run("Other buildings require explicit same-item paste approval", BlueprintOtherPaste);
        Run("Blueprint parameter target validation", BlueprintParameterTargetValidation);
        Run("Blueprint parameter prebuild component ordering", BlueprintParameterPrebuildComponentOrdering);
        Run("Component and planet lifecycle callbacks", ComponentAndPlanetLifecycleCallbacks);
        Run("Galaxy and star lifecycle callbacks", GalaxyAndStarLifecycleCallbacks);
        Run("Model clone projection", ModelCloneProjection);
        Run("CommonAPI RegisterTranslation routing", CommonApiTranslationRouting);
        Run("LDBTool and BuildBarTool slot routing", LegacyBuildBarRouting);
        Run("DSPModSave callback ownership", LegacySaveRouting);
        Run("Legacy plugin takeover diagnostics", LegacyPluginTakeoverDiagnostics);
        Run("Legacy plugin takeover policy validation", LegacyPluginTakeoverPolicyValidation);
        Run("Registered proto preload and post-load diagnostics", RegisteredProtoPreloadAndPostLoadDiagnostics);
        Run("Model clone deep copies arrays and rebuilds modelArray", ModelCloneDeepCopiesArraysAndRebuildsModelArray);
        Run("Model clone registration validation and late rejection", ModelCloneRegistrationValidation);
        Run("Model clone private paths, material isolation and Unity identity", ModelCloneIsolationAndUnityIdentity);
        Run("Model clone apply failure isolation and late registration", ModelCloneFailureAndLateRegistration);
        Run("Unloaded lifecycle records survive sidecar saves", LifecycleSidecarRecords);
        Run("Recipe type cross-planet resolution via signPool", RecipeTypeCrossPlanetResolutionViaSignPool);
        Run("Sparse entity lookup without EntityData bloat", SparseEntityLookupWithoutEntityDataBloat);
        Run("Hot-path caches and batch proto scaling", HotPathCachesAndBatchProtoScaling);
        Run("Cross-mod StableId lookup and save mismatch diagnostics", CrossModStableIdLookupAndSaveSnapshot);
        Run("Cross-mod Interop services, commands, and events", CrossModInteropServicesCommandsAndEvents);
        Run("Data phase ordering across bound mods", DataPhaseOrdering);
        Run("Deferred chaining order for Icons and BuildBar", DeferredChainingForIconsAndBuildBar);
        Run("Fluent Proto builders with cross-mod string references", FluentBuildersWithCrossModStringReferences);
        Run("Option entry isolation, non-finite guards and presentation", OptionInteractionTests);
        Run("Builder declaration boundaries", BuilderDeclarationBoundaryTests.Run);
        Run("Reactive OptionEntry and AutoSave collections", ReactiveOptionsAndAutoSaveCollections);
        Run("Sidecar load failure, range isolation, and deletion", SidecarLoadFailures);
        Run("Load completion after BeforeLoad", LoadCompletion);
        Run("SaveImportRejectedException through nested fields and list items", StrictSaveFields);
        Run("SaveImportRejectedException through native and legacy loads", StrictSaveImports);
        Run("SaveImportRejectedException in reflected auto-save setter", StrictAutoSave);
        Run("New game reset precedes author callbacks", NewGameReset);
        Run("Early birth factory survives new game", BirthFactory);
        Run("Save rotation and atomic file replacement", SaveFileRecovery);
        Run("BuildBar optional save and legacy fallback", BuildBarOptionalSave);
        Run("Optional built-in saves and third-party empty blocks", OptionalSidecarBlocks);
        Run("Global save retention across missing and failing handlers", GlobalSaveRetention);
        Run("Auto save recursive schemas and invalid block lengths", SaveSchemaValidation);
        Run("Pending components and game teardown", SessionCleanup);
        Run("Stable ID reservation, reverse lookup, and batch insertion", StableIdReservation);
        Run("Icon cycles, replacement, and registry snapshots", IconFallbackCycles);
        Run("Loaded language arrays and late localization keys", LateLocalizationKeys);
        Run("Model chain and shared builder recipe type", SharedContentDeclarations);
        Run("Multiplayer export failures and adapter snapshots", MultiplayerExports);
        Run("Incomplete Cargo tables and recovery", IncompleteCargoTables);
        Run("OnProtosLoaded ordering and vanilla proto refresh", OnProtosLoadedAndVanillaRefresh);
        Run("Mounted AssetBundle handle and TryGetAssetBundle lookup", MountedAssetBundleHandleLookup);
        Run("BuildingParameters recipe-type matcher transpiler", BuildingParameterRecipeMatcherTranspiler);
        Run("MegaStructure receiver product update and power label overrides", MegaStructureReceiverProductUpdateAndPowerLabels);
        Run("Multiplayer RegisterStateChange and SendStateChange relay", MultiplayerStateChangeRelay);
        Run("Multiplayer join-sync deferral and client IntoOtherSave guard", MultiplayerJoinSyncAndClientIntoOtherSave);
        Run("Multiplayer read-only player state and location query", MultiplayerPlayerStateQuery);
        Run("Options typed ConfigEntry coexistence, BindExisting and Double precision", OptionTypedCoexistenceAndBindExisting);
        Run("Options opt-in ShowInSettings default-false and fluent toggles", OptionOptInSettingsVisibility);
        Run("Multiplayer remote player inventory, snapshots and reconnect pending deliveries", MultiplayerRemoteInventoryAndPendingDeliveries);
        Run("Inventory delivery retries keep stable tokens across fresh request ids", InventoryRetryIdempotency);
        Run("Delivery saves retain in-flight grants", () => DeliveryWorldBoundary(0));
        Run("Online delivery after import", () => DeliveryWorldBoundary(1));
        Run("Delivery timeout reentry cannot cross worlds", () => DeliveryWorldBoundary(2));
        Run("Delivery receipt survives unrelated traffic", () => DeliveryWorldBoundary(3));
        Run("Delivery receipt follows restored inventory", () => DeliveryWorldBoundary(4));
        Run("Delivery disconnect reentry", () => DeliveryWorldBoundary(5));
        Run("Delivery session end reentry", () => DeliveryWorldBoundary(6));
        Run("Delivery receipt and Nebula inventory snapshot", DeliverySnapshotRoundTrip);
        Run("Delivery send and confirmation failure isolation", DeliverySendFailures);
        Run("Inventory partial, rejected and not-ready deliveries preserve remainders", InventoryNotReadyAndPartialRetries);
        Run("Nebula client All broadcast forwarding and zero-match targeting", NebulaClientAllBroadcastAndZeroMatches);
        Run("MegaStructure join snapshot ordering and targeted rejections", MegaStructureJoinOrderingAndRejections);
        Run("Control reentry, paging and placement boundaries", ControlsBoundaryTests);
        Run("Layout value limits", LayoutPrimitiveBoundaries);
        Run("Grid descriptor boundaries", GridDslBoundaryCases);
        Run("Page layout metrics and hover cleanup", PageLayoutMetricBoundaries);
        Run("Tooltip binding failure boundaries", TooltipBindingFailureBoundaries);
        Run("Paging wheel threshold boundaries", PagingWheelThresholdBoundaries);
        Run("New game vanilla group reentry", NewGameGroupVisibilityReentry);
        Run("Replacement snapshot during assignment", MegaStructureSyncReentrantJoinReplay);
        Run("World replacement during snapshot replay", MegaStructureSyncSceneSwitchReplay);
        Run("Bounded join queue recovery", MegaStructureSyncOverflowRecovery);
        Run("Replacement snapshot during live queue drain", MegaStructureSyncDeferredJoinOrder);
        Run("Recovered assignments survive save and restore", MegaStructureSyncCrossModuleRecovery);
        Run("Lifecycle binary contracts, reentry and unsubscribe", LifecycleSubscriptions);
        Run("Combat callbacks and authority", CombatCallbacks);
        Run("Custom tech effects and item property display", ContentPresentation);
        Run("Multiplayer pragmatic low-code AutoSync, SyncValue and HostCommand", MultiplayerPragmaticLowCodeSync);
        Run("Multiplayer sync ordering, handshake buffering and stale-send cutoffs", MultiplayerSyncOrderingAndFailures);
        Run("Veins, PlanetThemes and TechTree prerequisite/refresh hooks", VeinsPlanetThemesAndTechHooks);
        Run("IconSet dynamic atlas expansion, LZ4 codec, DXBC patcher and UnityFS builder", IconSetAtlasExpansionAndDxbcPatching);
        Run("Button clone cleanup and fatal window buttons", ButtonCloneAndErrorWindowTests);
        Run("Tab identity, ModContext guards and key bind validation", TabContextBoundaryTests.Run);
        Run("Handshake queue isolation, transport availability and long-version matching", HandshakeTransportRegressionTests);
        Run("Nebula bridge rollback and unregistration", NebulaBridgePluginLifecycleRegression);
        Run("Nebula lazy activation ownership and retry", NebulaBridgeLoaderRetryRegression);
        Run("Proliferator and stack restoration boundaries", ProliferatorStackBoundaryTests.Run);

        Run("Option choice metadata, formatting and replicator counts", OptionChoiceRegressionTests.Run);
        Run("Window lifecycle, escape routing and dialog cancellation", WindowLifecycleTests);
        Run("Foundation registry ownership and retries", FoundationRegistryBoundaryTests.Run);
        Run("Stellar mapping input validation and readable mesh guard", StellarMappingValidationTests);
        Run("Galaxy lifecycle null stars, reentry and save counts", GalaxyLifecycleBoundaryTests);

        // Expose leaked static state by exercising the same entry points in reverse registration order.
        if (args is ["--reverse"]) cases.Reverse();
        else if (args.Length != 0) throw new ArgumentException("Expected --reverse or --installed-content <managed directory>.");
        foreach (var scenario in cases) Execute(scenario.Name, scenario.Test);
        if (Failures.Count == 0)
        {
            Console.WriteLine("DSPCore logic tests passed.");
            return 0;
        }

        Console.Error.WriteLine("DSPCore logic tests failed:");
        foreach (var failure in Failures)
        {
            Console.Error.WriteLine("- " + failure);
        }

        return 1;
    }

    private static void Execute(string name, Action test)
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "logic-" + Guid.NewGuid().ToString("N"));
        BepInEx.Paths.ConfigPath = directory;
        GlobalSaveRuntime.BindGameThread();
        try
        {
            DspCore.ResetForTests();
            test();
            Console.WriteLine("[PASS] " + name);
        }
        catch (Exception ex)
        {
            Failures.Add(name + ": " + ex);
        }
        finally
        {
            SaveRuntime.CloseLoadStream();
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    private static void LegacyPluginTakeoverDiagnostics()
    {
        var defaults = TakeoverRegistry.Default.GetDiagnostics(new[] { "dsp.common-api.CommonAPI" });
        SequenceEqual(new[]
        {
            new TakeoverDiagnostic("Gnimaerd.DSP.plugin.BuildBarTool", false, TakeoverStatus.PluginMissing),
            new TakeoverDiagnostic("crecheng.DSPModSave", false, TakeoverStatus.PluginMissing),
            new TakeoverDiagnostic("dsp.common-api.CommonAPI", true, TakeoverStatus.Pending),
            new TakeoverDiagnostic("me.xiaoye97.plugin.Dyson.LDBTool", false, TakeoverStatus.PluginMissing)
        }, defaults, "detection alone is never a successful route");

        var registry = new TakeoverRegistry(new[]
        {
            new TakeoverPolicy("legacy.zeta", Enabled: true),
            new TakeoverPolicy("legacy.alpha", Enabled: true)
        });
        var diagnostics = registry.GetDiagnostics(new[] { "legacy.zeta", "legacy.Alpha", "unrelated.plugin" });
        SequenceEqual(new[]
        {
            new TakeoverDiagnostic("legacy.alpha", false, TakeoverStatus.PluginMissing),
            new TakeoverDiagnostic("legacy.zeta", true, TakeoverStatus.Pending)
        }, diagnostics, "only exact plugin GUIDs are matched and results are sorted");

        var refreshed = registry.GetDiagnostics(new[] { "legacy.alpha" });
        Equal(TakeoverStatus.Pending, refreshed[0].Status, "a newly detected plugin is pending");
        Equal(TakeoverStatus.PluginMissing, refreshed[1].Status, "a removed plugin is missing");
        Equal(TakeoverStatus.Pending, diagnostics[1].Status, "earlier snapshot is unchanged");
    }

    private static void LegacyPluginTakeoverPolicyValidation()
    {
        RejectTakeoverPolicies(new TakeoverPolicy(" "));
        RejectTakeoverPolicies(new TakeoverPolicy("legacy.alpha"), new TakeoverPolicy("legacy.alpha", Enabled: true));
    }

    private static void RejectTakeoverPolicies(params TakeoverPolicy[] policies)
    {
        try
        {
            _ = new TakeoverRegistry(policies);
        }
        catch (ArgumentException)
        {
            return;
        }

        throw new InvalidOperationException("Expected invalid takeover policies to be rejected.");
    }

    private static void BuildBarConflictsAndOverrides()
    {
        var slot = new BuildBarSlot(3, 2, 5);
        var first = DspCore.BuildBar.BindQuickBarWithResult(slot, 1001);
        Equal(BuildBarBindStatus.Applied, first.Status, "first bind status");
        True(first.Applied, "first bind applied");

        var duplicate = DspCore.BuildBar.BindQuickBarWithResult(slot, 1001);
        Equal(BuildBarBindStatus.AlreadyBound, duplicate.Status, "duplicate bind status");
        True(duplicate.Applied, "duplicate bind applied");

        var occupied = DspCore.BuildBar.BindQuickBarWithResult(slot, 1002);
        Equal(BuildBarBindStatus.Occupied, occupied.Status, "occupied status");
        False(occupied.Applied, "occupied applied");
        Equal(1001, occupied.ExistingItemId, "occupied existing item");

        var replaced = DspCore.BuildBar.BindQuickBarWithResult(slot, 1002, BuildBarConflictPolicy.ReplaceExisting);
        Equal(BuildBarBindStatus.Replaced, replaced.Status, "replaced status");
        Equal(1002, DspCore.BuildBar.GetAll()[slot], "replaced item");

        True(DspCore.BuildBar.SetPlayerOverride(slot, 0), "empty override accepted");
        False(DspCore.BuildBar.GetEffectiveBindings().ContainsKey(slot), "empty override removes effective binding");

        True(DspCore.BuildBar.SetPlayerOverride(slot, 2001), "item override accepted");
        Equal(2001, DspCore.BuildBar.GetEffectiveBindings()[slot], "item override wins");
    }

    private static void StableProtoIdMapping()
    {
        ResetStableProtoIds();
        var collision = StableProtoIdRuntime.ResolveForRegistration(ProtoKind.Item, "mod.alpha",
            new ProtoStableId("signal-collision", 42), 0, Array.Empty<int>());
        True(collision >= 1000, "standalone signals reserve 1..999");
        var preferred = StableProtoIdRuntime.ResolveForRegistration(
            ProtoKind.Item,
            "mod.alpha",
            new ProtoStableId("item-a", preferredId: 9042),
            currentId: 0,
            registeredIds: Array.Empty<int>());
        Equal(9042, preferred, "preferred id is accepted");

        var reused = StableProtoIdRuntime.ResolveForRegistration(
            ProtoKind.Item,
            "mod.alpha",
            new ProtoStableId("item-a", preferredId: 77),
            currentId: 0,
            registeredIds: Array.Empty<int>());
        Equal(9042, reused, "existing mapping wins over new preferred id");

        var allocated = StableProtoIdRuntime.ResolveForRegistration(
            ProtoKind.Item,
            "mod.alpha",
            new ProtoStableId("item-b", preferredId: 9042),
            currentId: 0,
            registeredIds: new[] { 9042 });
        True(allocated >= StableProtoIdRuntime.SafeCustomIdStart, "occupied preferred id allocates in safe <12000 range");
        True(allocated < 12000, "item id must remain strictly below vanilla 12000 limit");
        True(StableProtoIdRuntime.TryResolveId(ProtoKind.Item, "mod.alpha", "item-b", out var resolvedForward), "forward stable id lookup succeeds");
        Equal(allocated, resolvedForward, "forward stable id lookup matches");
        True(StableProtoIdRuntime.TryGetStableKey(ProtoKind.Item, allocated, out var revOwner, out var revKey), "reverse stable id lookup succeeds");
        Equal("mod.alpha", revOwner, "reverse lookup owner matches");
        Equal("item-b", revKey, "reverse lookup key matches");

        ResetStableProtoIds();
        Directory.CreateDirectory(Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore"));
        File.WriteAllText(
            Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore", "StableProtoIds.tsv"),
            "# kind\townerModGuid\tstableKey\truntimeId\nItem\tmod.alpha\told-key\t9500\nItem\tmod.alpha\tstale-oob\t13000\n",
            Encoding.UTF8);
        var migrated = StableProtoIdRuntime.ResolveForRegistration(
            ProtoKind.Item,
            "mod.alpha",
            new ProtoStableId("new-key", aliases: ["old-key"]),
            currentId: 0,
            registeredIds: Array.Empty<int>());
        Equal(9500, migrated, "alias migrates existing safe id");
        Contains(
            File.ReadAllText(Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore", "StableProtoIds.tsv"), Encoding.UTF8),
            "Item\tmod.alpha\tnew-key\t9500",
            "alias writes current key mapping");

        var reallocated = StableProtoIdRuntime.ResolveForRegistration(
            ProtoKind.Item,
            "mod.alpha",
            new ProtoStableId("stale-oob"),
            currentId: 0,
            registeredIds: new[] { 9500 });
        True(reallocated >= StableProtoIdRuntime.SafeCustomIdStart && reallocated < 12000, "stale out-of-range id >=12000 is reallocated into safe range");
    }

    private static void OptionsImportAndExport()
    {
        var section = DspCore.Bind("options", ModKind.Standard).OptionsSection("Alpha");
        var entry = section.BindString("Text", "default", "description");
        var number = section.BindInt("Number", 2, "description");
        Equal("default", entry.Value, "unbound default value");
        Equal(2, number.Value, "unbound int default");

        OptionRuntime.BindForTests();
        var report = Options.ImportValues(new[]
        {
            new OptionValueSnapshot("Alpha", "Text", "changed"),
            new OptionValueSnapshot("Missing", "Key", "value")
        });
        Equal(1, report.AppliedCount, "applied import count");
        Equal(1, report.SkippedCount, "skipped import count");
        Equal("changed", entry.Value, "imported value");

        var text = Options.ExportText();
        Contains(text, Convert.ToBase64String(Encoding.UTF8.GetBytes("Alpha")), "export contains encoded section");

        var malformed = Options.ImportText("not-base64\tbad\tline\n");
        Equal(0, malformed.AppliedCount, "malformed applied count");
        Equal(1, malformed.SkippedCount, "malformed skipped count");
    }

    private static void SaveBlockAndAutoSave()
    {
        var data = NamedSaveBuild(w => w.WriteBlocks(("unknown", b => b.Write("ignored")), ("known", b => b.Write(42))));
        using (var reader = new BinaryReader(new MemoryStream(data)))
        {
            int value = 0;
            SaveBlockFormat.ReadBlocks(reader, [new SaveBlock("known", _ => { }, r => value = r.ReadInt32())]);
            Equal(42, value, "known block after unknown block");
        }

        var state = new TestState { Count = 7, Name = "before", Mode = TestMode.Second };
        var migratedFrom = -1;
        var handler = new AutoSaveHandler<TestState>("logic.test", state, version: 3, migrate: (version, target) =>
        {
            migratedFrom = version;
            target.Name += ":migrated";
        }, intoOtherSave: target => target.Name = "initialized");

        byte[] save;
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                handler.Export(writer);
            }

            save = stream.ToArray();
        }

        state.Count = 0;
        state.Name = "mutated";
        state.Mode = TestMode.First;
        using (var stream = new MemoryStream(save))
        using (var reader = new BinaryReader(stream, Encoding.UTF8))
        {
            handler.Import(reader);
        }

        Equal(7, state.Count, "auto save count");
        Equal("before:migrated", state.Name, "auto save name and migration");
        Equal(TestMode.Second, state.Mode, "auto save enum");
        Equal(3, migratedFrom, "auto save migration version");

        handler.IntoOtherSave();
        Equal("initialized", state.Name, "into other save callback");
    }

    private static void GlobalSaveOverview()
    {
        var path = Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore", "GlobalSaves.dspcore");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write('D');
            writer.Write('S');
            writer.Write('P');
            writer.Write('G');
            writer.Write(1);
            writer.Write(1);
            writer.Write("mod.fileonly");
            writer.Write(3);
            writer.Write(new byte[] { 1, 2, 3 });
        }

        var old = File.ReadAllBytes(path);
        var mod = DspCore.Bind("mod.fileonly", ModKind.Standard);
        var absent = DspCore.Bind("mod.absent", ModKind.Standard);
        int value = -1;
        absent.GlobalData.Load(reader => value = reader == null ? 0 : 1);
        Equal(0, value, "missing owner never sees another mod's bytes");
        mod.GlobalData.Load(reader => value = reader!.ReadByte());
        Equal(1, value, "legacy GUID block decoded");
        mod.GlobalData.Save(writer => writer.Write((byte)7));
        mod.GlobalData.Load(reader => value = reader!.ReadByte());
        Equal(7, value, "new file takes precedence");
        SequenceEqual(old, File.ReadAllBytes(path), "shared file unchanged");
    }

    private static void LocalizationFallbackAndOverrides()
    {
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("hello", "zhCN", "你好", "mod"));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("hello", "enUS", "hello", "mod"));
        Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;

        True(DspCore.Resources.TryTranslate("hello", out var value), "zh translation exists");
        Equal("你好", value, "zh translation");
        Equal("hello", DspCore.Resources.Translate("hello", "enUS"), "explicit en translation");
        Equal("fallback", DspCore.Resources.Translate("missing", fallback: "fallback"), "missing fallback");

        DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry("hello", "zhCN", "玩家覆盖", "override"));
        Equal("玩家覆盖", DspCore.Resources.Translate("hello"), "override wins");
        Equal(Localization.LCID_ZHCN.ToString(), LocalizationLanguages.Normalize("zhCN"), "language normalization");
    }

    private static void ResourceRootsResolveAndReadFiles()
    {
        var root = Path.Combine(BepInEx.Paths.ConfigPath, "ExampleMod", "assets");
        Directory.CreateDirectory(root);
        var filePath = Path.Combine(root, "icons", "machine.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllBytes(filePath, Encoding.UTF8.GetBytes("resource bytes"));

        DspCore.Resources.RegisterResource(new ResourceDescriptor(
            "example-assets",
            "mod.example",
            "assets",
            root,
            "bundles/icons"));

        True(DspCore.Resources.TryGetResource("example-assets", out var descriptor), "resource root is registered");
        Equal(
            Path.Combine(root, "icons", "machine.txt").Replace('\\', '/'),
            descriptor.ResolvePath("icons/machine.txt"),
            "descriptor resolves relative path");

        True(
            DspCore.Resources.TryResolvePath("mod.example", "assets", "icons/machine.txt", out var resolved),
            "owner keyword path resolves");
        Equal(Path.Combine(root, "icons", "machine.txt").Replace('\\', '/'), resolved, "registry resolved path");

        True(
            DspCore.Resources.TryReadBytes("mod.example", "icons/machine.txt", out var data, out var readPath),
            "resource bytes are read through owner root");
        Equal("resource bytes", Encoding.UTF8.GetString(data), "resource bytes content");
        Equal(Path.Combine(root, "icons", "machine.txt").Replace('\\', '/'), readPath, "resource bytes resolved path");

        True(
            DspCore.Resources.TryResolveExistingFile("mod.example", "icons/machine.txt", out var existingPath),
            "existing resource file resolves");
        Equal(Path.Combine(root, "icons", "machine.txt").Replace('\\', '/'), existingPath, "existing resource file path");

        True(DspCore.Resources.TryResolveBundlePath("example-assets", out var bundlePath), "bundle path resolves");
        Equal(Path.Combine(root, "bundles", "icons").Replace('\\', '/'), bundlePath, "bundle path");

        var absolute = Path.Combine(root, "absolute.txt").Replace('\\', '/');
        Equal(absolute, descriptor.ResolvePath(absolute), "absolute path stays absolute");
        False(
            DspCore.Resources.TryReadBytes("mod.example", "icons/missing.txt", out _, out _),
            "missing resource file returns false");
    }

    private static void IconRuntimeLoadingAndBinding()
    {
        ResetIconRuntime();
        var root = Path.Combine(BepInEx.Paths.ConfigPath, "IconMod", "assets");
        Directory.CreateDirectory(Path.Combine(root, "icons"));
        File.WriteAllBytes(Path.Combine(root, "icons", "machine.png"), Encoding.UTF8.GetBytes("png bytes"));
        File.WriteAllBytes(Path.Combine(root, "bundle.ab"), Encoding.UTF8.GetBytes("bundle bytes"));
        DspCore.Resources.RegisterResource(new ResourceDescriptor(
            "icon-assets",
            "mod.icon",
            "assets",
            root));

        LDB.items.dataArray = [new ItemProto { ID = 1001, Name = "item-icon-target", ModelIndex = 1, ModelCount = 1 }];
        LDB.models.modelArray = [null!, new ModelProto { ID = 1 }];
        Icons.Register(new IconDescriptor("broken", "other", "missing", TargetKind: ProtoKind.Item)
            { TargetProtoIdResolver = () => throw new InvalidOperationException() });
        LDB.recipes.dataArray = new[]
        {
            new RecipeProto { ID = 2001, Name = "recipe-icon-target" },
            new RecipeProto { ID = 2002, Results = [1001] },
            new RecipeProto { ID = 2003, Results = [1001], IconPath = "custom" },
            new RecipeProto { ID = 2004, Results = [1001] }
        };

        Icons.Register(new IconDescriptor(
            Id: "local",
            OwnerModGuid: "mod.icon",
            AssetPath: "icons/machine.png",
            TargetKind: ProtoKind.Item,
            TargetProtoId: 1001));
        Icons.Register(new IconDescriptor(
            Id: "fallback",
            OwnerModGuid: "mod.icon",
            AssetPath: "missing.png",
            FallbackIconId: "local",
            TargetKind: ProtoKind.Recipe,
            TargetProtoId: 2001));

        var embeddedPath = IconAssetPaths.Embedded(typeof(Program).Assembly, "DSPCore.LogicTests.Fixtures.embedded-icon.bytes");
        Icons.Register(new IconDescriptor("embedded", "mod.icon", embeddedPath, TargetKind: ProtoKind.Recipe, TargetProtoId: 2004));
        var bundlePath = IconAssetPaths.AssetBundle("bundle.ab", "sprite");
        Icons.Register(new IconDescriptor("bundle", "mod.icon", bundlePath));

        var localSprite = IconRuntime.ResolveSprite(Icons.GetAll().Single(item => item.Id == "local"));
        True(localSprite != null, "local icon loads through resource root");
        True(ReferenceEquals(localSprite, IconRuntime.ResolveSprite(Icons.GetAll().Single(item => item.Id == "local"))), "local icon is cached");
        True(ReferenceEquals(localSprite, IconRuntime.ResolveSprite(Icons.GetAll().Single(item => item.Id == "fallback"))), "fallback icon resolves to cached local sprite");
        True(IconRuntime.ResolveSprite(Icons.GetAll().Single(item => item.Id == "embedded")) != null, "embedded icon loads");
        True(IconRuntime.ResolveSprite(Icons.GetAll().Single(item => item.Id == "bundle")) != null, "asset bundle icon loads through resource root");

        IconRuntime.ApplyIcons();
        True(ReferenceEquals(localSprite, LDB.items.Select(1001)!.IconSprite), "item proto icon is bound");
        True(ReferenceEquals(localSprite, LDB.models.modelArray[1].iconSprite), "model inherits late item icon");
        True(LDB.recipes.Select(2001)!.hasIcon && !LDB.recipes.Select(2002)!.hasIcon, "distinguish bound and inherited icons");
        True(ReferenceEquals(localSprite, LDB.recipes.Select(2001)!.IconSprite), "recipe proto fallback icon is bound");
        True(ReferenceEquals(localSprite, LDB.recipes.Select(2002)!.IconSprite), "recipe inherits late product binding");
        True(LDB.recipes.Select(2003)!.IconSprite == null, "explicit recipe path is not replaced");
        True(ReferenceEquals(IconRuntime.ResolveSprite(Icons.GetAll().Single(x => x.Id == "embedded")),
            LDB.recipes.Select(2004)!.IconSprite), "explicit recipe binding wins");
    }

    private static void GameEnumTypeDeclarations()
    {
        LDB.items.dataArray = new[]
        {
            new ItemProto { ID = 1001, Name = "item-a", prefabDesc = new() { isAssembler = true, assemblerRecipeType = ERecipeType.Assemble } },
            new ItemProto { ID = 1002, Name = "item-b", prefabDesc = new() { isAssembler = true, assemblerRecipeType = ERecipeType.Assemble } }
        };

        var example = DspCore.Bind("mod.example", ModKind.Standard);
        example.RegisterItemType("example.custom-items", displayName: "Example Items",
            configure: o => o.ItemIds = [1001, 9999]);
        Equal(1, GameEnums.GetItemTypes().Count, "registered item type count");
        Equal(1, example.GetOrAssignItemTypeRuntimeId("example.custom-items"), "item type runtime id");
        Equal(1, example.GetOrAssignItemTypeRuntimeId("example.custom-items"), "item type runtime id is stable");

        ItemTypeRuntime.Apply();
        Equal(GameEnums.CustomItemTypeValue, (int)LDB.items.Select(1001)!.Type, "declared item gets custom type");
        Equal(0, (int)LDB.items.Select(1002)!.Type, "undeclared item keeps type");
        True(GameEnums.TryGetItemTypeForItem(1001, out var itemType), "item type query succeeds");
        Equal("mod.example:example.custom-items", itemType.Id, "item type query id");
        False(GameEnums.TryGetItemTypeForItem(1002, out _), "undeclared item type query fails");

        var direct = new ItemProto { ID = 2001, Name = "direct" };
        True(direct.SetCustomItemType(), "direct item marker succeeds");
        True(direct.IsCustomItemType(), "direct item marker query");

        DspCore.Bind("mod.example", ModKind.Standard).RegisterRecipeType("example.custom-recipes", displayName: "Example Recipes",
            configure: o => { o.RecipeIds = [3001, 3999]; o.AssemblerItemIds = [1001]; });
        Equal(1, GameEnums.GetRecipeTypes().Count, "registered recipe type count");
        Equal(1, example.GetOrAssignRecipeTypeRuntimeId("example.custom-recipes"), "recipe type runtime id");
        False(GameEnums.TryGetRecipeTypeForRecipe(3001, out _), "recipe type runtime query is empty before runtime apply");

        LDB.recipes.dataArray = new[]
        {
            new RecipeProto { ID = 3001, Name = "recipe-a" },
            new RecipeProto { ID = 3002, Type = ERecipeType.Assemble, Name = "recipe-b" }
        };
        RecipeTypeRuntime.Apply();
        Equal(GameEnums.CustomRecipeTypeValue, (int)LDB.recipes.Select(3001)!.Type, "declared recipe gets custom type");
        Equal(ERecipeType.Assemble, LDB.recipes.Select(3002)!.Type, "undeclared recipe keeps type");
        True(GameEnums.TryGetRecipeTypeForRecipe(3001, out var recipeType), "recipe type query succeeds after runtime apply");
        Equal("mod.example:example.custom-recipes", recipeType.Id, "recipe type query id");
        False(GameEnums.TryGetRecipeTypeForRecipe(3999, out _), "missing recipe is skipped");

        var factory = CreateFactory(planetId: 7, entityId: 3, protoId: 1001, modelIndex: 0);
        GameMain.localPlanet = factory.planet;
        True(GameEnums.CanAssemblerUseRecipe(3, 3001), "allowed assembler item can use recipe");
        factory.entityPool[3].protoId = 1002;
        False(GameEnums.CanAssemblerUseRecipe(3, 3001), "wrong assembler item cannot use recipe");
        True(GameEnums.CanAssemblerUseRecipe(3, 3002), "undeclared recipe remains usable");
        GameMain.localPlanet = null;
        False(GameEnums.CanAssemblerUseRecipe(3, 3001), "an unidentified factory cannot authorize a custom recipe");

        var factorySystem = new FactorySystem
        {
            factory = factory,
            assemblerPool = new AssemblerComponent[2]
        };
        factory.entityPool[3].protoId = 1001;
        factorySystem.assemblerPool[1] = new AssemblerComponent { id = 1, entityId = 3 };
        GameMain.localPlanet = factory.planet;
        RecipeTypeRuntime.SetCurrentAssembler(new UIAssemblerWindow
        {
            assemblerId = 1,
            factory = factory,
            factorySystem = factorySystem
        });
        True(RecipeTypeRuntime.CanCurrentAssemblerUseRecipe(3001), "current assembler context allows recipe");
        factory.entityPool[3].protoId = 1002;
        False(RecipeTypeRuntime.CanCurrentAssemblerUseRecipe(3001), "current assembler context rejects recipe");
        RecipeTypeRuntime.ClearCurrentAssembler();
        True(RecipeTypeRuntime.CanCurrentAssemblerUseRecipe(3001), "cleared assembler context does not block recipe");
    }

    private static void ProtoCacheRebuildContinuesAfterFailedStep()
    {
        ItemProto.ThrowOnInitFighterIndices = true;
        LDB.models.dataArray = new[]
        {
            new ModelProto
            {
                ID = 1,
                Name = "model",
                prefabDesc = new PrefabDesc { modelIndex = 1 }
            }
        };
        LDB.recipes.dataArray = new[]
        {
            new RecipeProto
            {
                ID = 1,
                Name = "recipe",
                Items = new[] { 1001 },
                ItemCounts = new[] { 1 },
                Results = new[] { 1002 },
                ResultCounts = new[] { 1 },
                TimeSpend = 10
            }
        };
        GameMain.iconSet = new GameIconSet();

        ProtoRegistrationRuntime.RebuildDerivedCaches();

        Equal(1, DspCore.Errors.Reports.Count, "failed cache step reported once");
        Equal(1, ItemProto.InitPowerFacilityIndicesCalls, "later item cache step still ran");
        Equal(1, ItemProto.InitProductionMaskCalls, "production mask still ran");
        Equal(1, ModelProto.InitMaxModelIndexCalls, "model max index still ran");
        Equal(1, ModelProto.InitModelIndicesCalls, "model indices still ran");
        Equal(1, ModelProto.InitModelOrdersCalls, "model orders still ran");
        Equal(1, PlanetFactory.InitPrefabDescArrayCalls, "prefab desc rebuild still ran");
        Equal(1, RecipeProto.InitRecipeItemsCalls, "recipe items still ran");
        Equal(1, RecipeProto.InitFractionatorNeedsCalls, "fractionator needs still ran");
        True(ReferenceEquals(RecipeProto.InitialExecutionTable, RecipeProto.recipeExecuteData), "reuse vanilla recipe execution table");
        Equal(1, RecipeProto.recipeExecuteData.Count, "recipe execute data still rebuilt");
        Equal(1, SignalProtoSet.InitSignalKeyIdPairsCalls, "signal key-id pairs still ran");
        Equal(1, GameMain.iconSet.DestroyCalls, "release the previous atlas before recreating it");
        Equal(1, GameMain.iconSet.CreateCalls, "game icon set still rebuilt");
        False(GameMain.iconSet.loaded, "game icon set was marked dirty before rebuild");
    }

    private static void ProtoCacheRebuildFiltersItemsWithoutPrefabDesc()
    {
        var missingPrefab = new ItemProto { ID = 1001, Name = "no-prefab" };
        var withPrefab = new ItemProto { ID = 1002, Name = "with-prefab", prefabDesc = new PrefabDesc() };
        LDB.items.dataArray = new[] { missingPrefab, withPrefab };
        LDB.recipes.dataArray = new[]
        {
            new RecipeProto
            {
                ID = 2001,
                Name = "uses-no-prefab",
                Type = ERecipeType.Assemble,
                Items = new[] { missingPrefab.ID },
                ItemCounts = new[] { 1 },
                Results = new[] { withPrefab.ID },
                ResultCounts = new[] { 1 },
                TimeSpend = 60
            }
        };
        ItemProto.ThrowOnNullPrefabDescInCacheSteps = true;

        ProtoRegistrationRuntime.RebuildDerivedCaches();

        Equal(0, DspCore.Errors.Reports.Count, "null prefab desc items are patched before prefab-dependent cache steps");
        Equal(2, LDB.items.dataArray.Length, "original item array is restored after cache step");
        True(ReferenceEquals(missingPrefab, LDB.items.dataArray[0]), "missing-prefab item is restored");
        True(ReferenceEquals(withPrefab, LDB.items.dataArray[1]), "with-prefab item is restored");
        True(missingPrefab.prefabDesc == null, "missing prefab desc is restored after cache step");
        Equal(1, missingPrefab.consumptionMask, "production mask still sees no-prefab item through recipe input");
        Equal(1, withPrefab.productionMask, "production mask still sees recipe output");
        Equal(1, ItemProto.InitPowerFacilityIndicesCalls, "power facility step still ran");
        Equal(1, ItemProto.InitProductionMaskCalls, "production mask step still ran");
    }

    private static void PickerLayoutFallback()
    {
        var entries = new[]
        {
            new PickerLayoutEntry<string>(1101, 1, "a"),
            new PickerLayoutEntry<string>(1101, 2, "b"),
            new PickerLayoutEntry<string>(1305, 3, "c"),
            new PickerLayoutEntry<string>(0, 4, "invalid")
        };

        var layout = PickerLayoutPlanner.Plan(entries, defaultColumns: 2, defaultRows: 1);
        Equal(5, layout.Metrics.Columns, "layout expands columns");
        Equal(3, layout.Metrics.Rows, "layout expands rows");
        Equal(3, layout.Entries.Count, "invalid grid skipped");
        Equal(0, layout.Entries[0].Slot, "first preferred slot");
        Equal(1, layout.Entries[1].Slot, "duplicate fallback slot");
        Equal(14, layout.Entries[2].Slot, "far grid slot");
        True(PickerLayoutPlanner.IsOnPage(1305, 1), "grid page check");
        True(PickerLayoutPlanner.TryGetCell(1305, out var row, out var column), "grid cell parsed");
        Equal(2, row, "grid row");
        Equal(4, column, "grid column");
    }

    private static void BlueprintTaggedParameterBlocks()
    {
        var factory = new PlanetFactory();
        LDB.items.dataArray = [new ItemProto { ID = 1001, prefabDesc = new PrefabDesc() }];
        factory.entityPool = new EntityData[89];
        factory.entityPool[77] = new EntityData { id = 77, protoId = 1001 };
        factory.entityPool[88] = new EntityData { id = 88, protoId = 1001 };
        var copiedObjectIds = new List<int>();
        var pastedPayloads = new List<int[]>();
        var prebuildPayloads = new List<int[]>();
        var canPasteCalls = 0;

        DspCore.Bind("mod.logic", ModKind.Standard).RegisterBlueprint(
            blockId: "logic.block",
            copy: (_, objectId) =>
            {
                copiedObjectIds.Add(objectId);
                return new[] { objectId, 7, 9 };
            },
            paste: (_, entityId, data) => pastedPayloads.Add(new[] { entityId }.Concat(data).ToArray()),
            configure: options =>
            {
                options.CanPaste = (_, entityId, data) =>
                {
                    canPasteCalls++;
                    return entityId == 77 && data.SequenceEqual(new[] { 42, 7, 9 });
                };
                options.ApplyPrebuild = (_, entityId, data) => prebuildPayloads.Add(new[] { entityId }.Concat(data).ToArray());
            });

        var parameters = new BuildingParameters { parameters = new[] { 1, 2, 3 } };
        BuildingParameterRuntime.AddCopiedBlocks(ref parameters, objectId: 42, factory);
        Equal(1, copiedObjectIds.Count, "copy callback count");
        Equal(42, copiedObjectIds[0], "copy object id");
        True(parameters.parameters.Length > 3, "encoded block appended");
        Equal(1, parameters.parameters[0], "vanilla parameter 0 preserved");
        Equal(2, parameters.parameters[1], "vanilla parameter 1 preserved");
        Equal(3, parameters.parameters[2], "vanilla parameter 2 preserved");

        var imported = new BuildingParameters { parameters = new[] { 99 } };
        BuildingParameterRuntime.PreserveBlocksFromParamsArray(ref imported, parameters.parameters);
        Equal(99, imported.parameters[0], "preserve keeps new vanilla params");
        True(imported.parameters.Length > 1, "preserve carries DSPCore block");

        var raw = new[] { 5, 6 };
        var count = raw.Length;
        BuildingParameterRuntime.AppendBlocksToParamsArray(imported, ref raw, ref count);
        Equal(raw.Length, count, "param count tracks appended raw length");
        Equal(5, raw[0], "to params keeps raw parameter 0");
        Equal(6, raw[1], "to params keeps raw parameter 1");

        False(BuildingParameterRuntime.CanPaste(imported, objectId: 12, factory), "can paste rejects entity with descriptor decision");
        Equal(1, canPasteCalls, "can paste reject call count");
        True(BuildingParameterRuntime.CanPaste(imported, objectId: 77, factory), "can paste accepts matching entity");
        Equal(2, canPasteCalls, "can paste accept call count");

        var belt = new BuildingParameters { type = BuildingType.Belt };
        BuildingParameterRuntime.AddCopiedBlocks(ref belt, 42, factory);
        SequenceEqual(new[] { 0, 0 }, belt.parameters.Take(2).ToArray(), "tagged belt has no signal or number");
        var original = belt.parameters;
        BuildingParameterRuntimePatches.BeforePaste(ref belt, 77, factory, out var pasteState);
        Equal(2, belt.parameters.Length, "entity paste excludes block header");
        var accepted = true;
        BuildingParameterRuntimePatches.PasteToFactoryObject(ref belt, ref accepted, 77, factory, pasteState);
        True(ReferenceEquals(original, belt.parameters), "paste restores clipboard");
        Equal(1, pastedPayloads.Count, "paste callback count");
        SequenceEqual(new[] { 77, 42, 7, 9 }, pastedPayloads[0], "paste payload");
        Equal(3, canPasteCalls, "paste checks descriptor before landing");

        foreach (int id in new[] { -1, 0, int.MinValue })
        {
            foreach (bool vanilla in new[] { false, true })
            {
                False(BuildingParameterRuntimePatches.BeforePaste(ref belt, id, factory, out var ghostState), "missing prebuild vetoed before any write");
                True(ghostState == null && ReferenceEquals(original, belt.parameters), "ghost keeps clipboard blocks");
                bool result = vanilla;
                BuildingParameterRuntimePatches.CanPasteToFactoryObject(belt, ref result, id, factory);
                False(result, "missing prebuild cannot authorize a tagged paste");
                BuildingParameterRuntimePatches.PasteToFactoryObject(ref belt, ref result, id, factory, ghostState);
                False(result, "postfix cannot override an invalid target");
                Equal(1, pastedPayloads.Count, "ghost never invokes entity paste");
                Equal(3, canPasteCalls, "ghost never invokes entity validation");
            }
        }

        var oldBelt = original.Skip(2).ToArray();
        BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 88, ref oldBelt, out var prebuildState);
        True(oldBelt == null, "legacy tag-only prebuild exposes null to vanilla defaults");
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(0, prebuildState, factory);
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(-88, prebuildState, factory);
        Equal(0, prebuildPayloads.Count, "failed construction has no entity callback");
        BuildingParameterRuntimePatches.ApplyPrebuildParametersToEntity(88, prebuildState, factory);
        Equal(1, prebuildPayloads.Count, "prebuild callback count");
        SequenceEqual(new[] { 88, 42, 7, 9 }, prebuildPayloads[0], "prebuild payload");

        True(BuildingParameterRuntime.CanPaste(new BuildingParameters { parameters = Array.Empty<int>() }, 77, factory), "empty params do not call descriptors and remain pasteable");

        var large = new BuildingParameters { parameters = new int[110] };
        BuildingParameterRuntime.AddCopiedBlocks(ref large, 42, factory);
        var tagged = large.parameters;
        BuildingParameterRuntimePatches.BeforeToParamsArray(ref large, out var saved);
        Equal(110, large.parameters.Length, "fixed-size vanilla copy excludes tagged data");
        var target = new int[512];
        var targetCount = 110;
        BuildingParameterRuntimePatches.ToParamsArray(ref large, ref target, ref targetCount, saved);
        SequenceEqual(tagged, target, "append after actual count, excluding buffer slack");
        Equal(tagged.Length, targetCount, "export counts tagged parameters");
        True(ReferenceEquals(tagged, large.parameters), "export restores the original array");
        BuildingParameterRuntimePatches.BeforeToParamsArray(ref large, out saved);
        BuildingParameterRuntimePatches.RestoreAfterFailure(ref large, saved, new IOException());
        True(ReferenceEquals(tagged, large.parameters), "failed export restores the original array");
        BuildingParameterRuntimePatches.BeforeFromParamsArray(ref target, out var previous);
        Equal(110, target.Length, "vanilla import sees only its own parameters");
        var parsed = new BuildingParameters { parameters = target };
        BuildingParameterRuntimePatches.FromParamsArray(ref parsed, previous);
        SequenceEqual(tagged, parsed.parameters, "import restores tagged blocks once");

        var maxBaseLength = short.MaxValue - (tagged.Length - 110);
        var exact = new BuildingParameters { parameters = new int[maxBaseLength] };
        BuildingParameterRuntime.AddCopiedBlocks(ref exact, 42, factory);
        Equal((int)short.MaxValue, exact.parameters.Length, "maximum signed parameter count fits");
        var over = new BuildingParameters { parameters = new int[maxBaseLength + 1] };
        BuildingParameterRuntime.AddCopiedBlocks(ref over, 42, factory);
        Equal(maxBaseLength + 1, over.parameters.Length, "overflow keeps only vanilla parameters");
        var corrupt = (int[])tagged.Clone();
        corrupt[112] = int.MaxValue;
        BuildingParameterRuntime.ApplyPrebuild(88, corrupt, factory);
        Equal(1, prebuildPayloads.Count, "malformed block count rejected before allocation");
    }

    private static void ComponentAndPlanetLifecycleCallbacks()
    {
        var factory = CreateFactory(planetId: 5, entityId: 2, protoId: 1001, modelIndex: 2001);
        var desc = new PrefabDesc { modelIndex = 2001 };
        var createdComponents = new List<TestComponent>();

        DspCore.Components.Register(new ComponentDescriptor(
            componentId: "logic.component",
            ownerModGuid: "mod.logic",
            factory: (planetFactory, entityId, prefabDesc, prebuildId) =>
            {
                var component = new TestComponent();
                component.Events.Add("factory:" + (planetFactory == factory));
                component.Events.Add("prebuild:" + prebuildId);
                createdComponents.Add(component);
                return component;
            },
            itemId: 1001,
            modelIndex: 2001,
            predicate: prefabDesc => prefabDesc.modelIndex == 2001));

        EntityLifecycleRuntime.AttachComponents(factory, entityId: 2, desc, prebuildId: 9);
        Equal(1, createdComponents.Count, "component created once");
        var component = createdComponents[0];
        Equal("logic.component", component.ComponentId, "component context id");
        Equal(2, component.EntityId, "component context entity id");
        True(ReferenceEquals(factory, component.Factory), "component context factory");
        Contains(string.Join(",", component.Events), "added:9", "component added callback");
        True(factory.TryGetComponent<TestComponent>(2, out var fetched), "component can be fetched");
        True(ReferenceEquals(component, fetched), "fetched component matches");

        EntityLifecycleRuntime.PowerUpdate(factory, time: 10, isActive: true);
        EntityLifecycleRuntime.Update(factory, time: 11, isActive: false);
        EntityLifecycleRuntime.PostUpdate(factory, time: 12);
        Contains(string.Join(",", component.Events), "power:10:True", "component power update");
        Contains(string.Join(",", component.Events), "update:11:False", "component update");
        Contains(string.Join(",", component.Events), "post:12", "component post update");

        var sibling = new TestComponent();
        DspCore.Components.Register(new ComponentDescriptor("other", "mod.other", (_, _, _, _) => sibling, itemId: 1001));
        EntityLifecycleRuntime.AttachComponents(factory, 2, desc, 0);
        component.DuringUpdate = () => EntityLifecycleRuntime.RemoveComponents(factory, 2);
        EntityLifecycleRuntime.Update(factory, 13, true);
        Equal("removed", sibling.Events.Last(), "removed sibling gets no further tick");
        Contains(string.Join(",", component.Events), "removed", "component removed callback");
        False(factory.TryGetComponent<TestComponent>(2, out _), "component removed from lookup");

        var factoryWithoutMatch = CreateFactory(planetId: 6, entityId: 2, protoId: 9999, modelIndex: 2001);
        EntityLifecycleRuntime.AttachComponents(factoryWithoutMatch, entityId: 2, desc, prebuildId: 1);
        Equal(1, createdComponents.Count, "non-matching item does not create component");

        var createdPlanetSystems = new List<TestPlanetSystem>();
        DspCore.PlanetSystems.Register(new PlanetSystemDescriptor(
            systemId: "logic.planet",
            ownerModGuid: "mod.logic",
            factory: planetFactory =>
            {
                var system = new TestPlanetSystem();
                system.Events.Add("factory:" + (planetFactory == factory));
                createdPlanetSystems.Add(system);
                return system;
            }));

        PlanetLifecycleRuntime.EnsureFactory(factory);
        Equal(1, createdPlanetSystems.Count, "planet system created once");
        var planetSystem = createdPlanetSystems[0];
        Equal("logic.planet", planetSystem.SystemId, "planet system context id");
        True(ReferenceEquals(factory, planetSystem.Factory), "planet system context factory");
        Contains(string.Join(",", planetSystem.Events), "into-other-save", "planet system into other save callback");
        Contains(string.Join(",", planetSystem.Events), "init", "planet system init callback");
        True(factory.TryGetPlanetSystem<TestPlanetSystem>("logic.planet", out var fetchedSystem), "planet system can be fetched");
        True(ReferenceEquals(planetSystem, fetchedSystem), "fetched planet system matches");

        PlanetLifecycleRuntime.DrawUpdate(factory);
        PlanetLifecycleRuntime.PowerUpdate(factory, time: 20, isActive: true);
        PlanetLifecycleRuntime.PreUpdate(factory, time: 21, isActive: true);
        PlanetLifecycleRuntime.Update(factory, time: 22, isActive: false);
        PlanetLifecycleRuntime.PostUpdate(factory, time: 23);
        Contains(string.Join(",", planetSystem.Events), "draw", "planet draw update");
        Contains(string.Join(",", planetSystem.Events), "power:20:True", "planet power update");
        Contains(string.Join(",", planetSystem.Events), "pre:21:True", "planet pre update");
        Contains(string.Join(",", planetSystem.Events), "update:22:False", "planet update");
        Contains(string.Join(",", planetSystem.Events), "post:23", "planet post update");

        PlanetLifecycleRuntime.EnsureFactory(factory);
        Equal(1, createdPlanetSystems.Count, "ensure factory is idempotent for planet systems");
    }

    private static void GalaxyAndStarLifecycleCallbacks()
    {
        GalaxyLifecycleRuntime.Initialize();
        var galaxy = new GalaxyData
        {
            stars = new[]
            {
                new StarData { id = 1 },
                new StarData { id = 2 }
            }
        };
        var createdGalaxySystems = new List<TestGalaxySystem>();
        var createdStarSystems = new List<TestStarSystem>();

        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor(
            SystemId: "logic.galaxy",
            OwnerModGuid: "mod.logic",
            Factory: input =>
            {
                var system = new TestGalaxySystem();
                system.Events.Add("factory:" + ReferenceEquals(input, galaxy));
                createdGalaxySystems.Add(system);
                return system;
            }));
        DspCore.StarSystems.Register(new StarSystemDescriptor(
            SystemId: "logic.star",
            OwnerModGuid: "mod.logic",
            Factory: star =>
            {
                var system = new TestStarSystem();
                system.Events.Add("factory:" + star.id);
                createdStarSystems.Add(system);
                return system;
            }));

        GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
        Equal(1, createdGalaxySystems.Count, "galaxy system created once");
        Equal(2, createdStarSystems.Count, "star system created for every star");
        var galaxySystem = createdGalaxySystems[0];
        Equal("logic.galaxy", galaxySystem.SystemId, "galaxy system context id");
        True(ReferenceEquals(galaxy, galaxySystem.Galaxy), "galaxy system context galaxy");
        Contains(string.Join(",", galaxySystem.Events), "into-other-save", "galaxy system into other save callback");
        Contains(string.Join(",", galaxySystem.Events), "init", "galaxy system init callback");
        Equal("logic.star", createdStarSystems[0].SystemId, "star system context id");
        Equal(1, createdStarSystems[0].Star!.id, "first star context");
        Equal(2, createdStarSystems[1].Star!.id, "second star context");
        Contains(string.Join(",", createdStarSystems[0].Events), "into-other-save", "star system into other save callback");
        Contains(string.Join(",", createdStarSystems[0].Events), "init", "star system init callback");

        GalaxyLifecycleRuntime.Update(galaxy, time: 55);
        Contains(string.Join(",", galaxySystem.Events), "update:55", "galaxy system update");
        Contains(string.Join(",", createdStarSystems[0].Events), "update:55", "first star system update");
        Contains(string.Join(",", createdStarSystems[1].Events), "update:55", "second star system update");

        GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
        Equal(1, createdGalaxySystems.Count, "ensure galaxy is idempotent for galaxy systems");
        Equal(2, createdStarSystems.Count, "ensure galaxy is idempotent for star systems");

        DspCore.Bind("other", ModKind.Standard).RegisterGalaxySystem<BrokenExportSystem>("broken");
        GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
        galaxySystem.ExportValue = 101;
        createdStarSystems[0].ExportValue = 201;
        createdStarSystems[1].ExportValue = 202;
        var saveData = ExportGalaxyLifecycleSave();

        createdGalaxySystems.Clear();
        createdStarSystems.Clear();
        var restoredGalaxy = new GalaxyData
        {
            stars = new[]
            {
                new StarData { id = 1 },
                new StarData { id = 2 }
            }
        };
        ImportGalaxyLifecycleSave(saveData);
        GalaxyLifecycleRuntime.EnsureGalaxy(restoredGalaxy);
        Equal(1, createdGalaxySystems.Count, "import creates restored galaxy system");
        Equal(2, createdStarSystems.Count, "import creates restored star systems");
        Contains(string.Join(",", createdGalaxySystems[0].Events), "import:101", "galaxy system imports saved state");
        Contains(string.Join(",", createdStarSystems[0].Events), "import:201", "first star system imports saved state");
        Contains(string.Join(",", createdStarSystems[1].Events), "import:202", "second star system imports saved state");
        False(string.Join(",", createdGalaxySystems[0].Events).Contains("into-other-save", StringComparison.Ordinal), "imported galaxy system does not use into other save");
        False(string.Join(",", createdStarSystems[0].Events).Contains("into-other-save", StringComparison.Ordinal), "imported star system does not use into other save");

        var game = new GameData { galaxy = new GalaxyData { stars = new[] { new StarData { id = 1 } } } };
        GameMain.data = game;
        SaveRuntimePatches.GameDataNewGame(game, true);
        Equal(2, createdGalaxySystems.Count, "new game initializes the new galaxy only once");
        Equal(3, createdStarSystems.Count, "new game initializes each new star only once");
    }

    private static void ModelCloneProjection()
    {
        ResetModelRuntime();
        var source = new ModelProto
        {
            ID = 100,
            Name = "source-model",
            name = "source-model-name",
            sid = "source-model-sid",
            customValue = 7,
            prefabDesc = new PrefabDesc
            {
                modelIndex = 100,
                customValue = 9
            }
        };
        var existingTarget = new ModelProto
        {
            ID = 200,
            Name = "old-target",
            prefabDesc = new PrefabDesc
            {
                modelIndex = 200,
                customValue = 1
            }
        };
        LDB.models.dataArray = new[] { source, existingTarget };

        DspCore.Models.Register(new ModelDescriptor(
            ownerModGuid: "mod.logic",
            sourceModelIndex: 100,
            modelIndex: 200,
            configureModel: model =>
            {
                model.Name = "configured-model";
                model.customValue = 70;
            },
            configurePrefab: prefab =>
            {
                prefab.customValue = 90;
            }));

        ModelRuntime.Apply();
        Equal(2, LDB.models.dataArray.Length, "existing target model is replaced");
        True(ReferenceEquals(source, LDB.models.Select(100)), "source model remains original");
        var clone = LDB.models.Select(200)!;
        False(ReferenceEquals(existingTarget, clone), "target model instance is replaced");
        False(ReferenceEquals(source, clone), "clone is a new model instance");
        Equal(200, clone.ID, "clone model id");
        Equal("configured-model", clone.Name, "configure model can change name");
        Equal("source-model", clone.name, "clone public field copied before configure");
        Equal("source-model", clone.sid, "clone sid follows source SID before configure");
        Equal(70, clone.customValue, "configure model applied");
        True(clone.prefabDesc != null, "clone prefab exists");
        False(ReferenceEquals(source.prefabDesc, clone.prefabDesc), "prefab desc is cloned");
        Equal(200, clone.prefabDesc!.modelIndex, "clone prefab model index follows target");
        Equal(90, clone.prefabDesc.customValue, "configure prefab applied");

        ModelRuntime.Apply();
        Equal(2, LDB.models.dataArray.Length, "model apply is idempotent");

        PlanetFactory.PrefabDescByModelIndex = new[] { new PrefabDesc { modelIndex = 0 } };
        PlanetFactory.InitPrefabDescArrayCalls = 0;
        ModelRuntime.RebuildPrefabDescArray();
        Equal(1, PlanetFactory.InitPrefabDescArrayCalls, "prefab desc array rebuilt once");
        True(PlanetFactory.PrefabDescByModelIndex != null, "prefab desc array exists");
        True(ReferenceEquals(clone.prefabDesc, PlanetFactory.PrefabDescByModelIndex![200]), "prefab desc array contains cloned prefab");
    }

    private static void RegisteredProtoPreloadAndPostLoadDiagnostics()
    {
        var item = new ItemProto { Name = "CustomItem", prefabDesc = PrefabDesc.none };
        var recipe = new RecipeProto { Name = "CustomRecipe", Type = ERecipeType.Assemble };
        var tech = new TechProto { Name = "CustomTech" };
        var tutorial = new TutorialProto { Name = "CustomTutorial" };
        var signal = new SignalProto { Name = "CustomSignal" };

        DspCore.ProtoRegistration.Data("mod.preload", data =>
        {
            data.RegisterItem("custom-item", item);
            data.RegisterRecipe("custom-recipe", recipe);
            data.RegisterTech("custom-tech", tech);
            data.RegisterTutorial("custom-tutorial", tutorial);
            data.RegisterSignal("custom-signal", signal);
        });
        signal.ID = 901;

        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);

        Equal(2, item.PreloadCalls, "registered item Preload invoked");
        Equal(0, item.PreloadIndex, "registered item Preload receives array index");
        Equal(2, recipe.PreloadCalls, "registered recipe Preload invoked");
        Equal(2, tech.PreloadCalls, "registered tech Preload invoked");
        Equal(2, tech.Preload2Calls, "registered tech Preload2 invoked");
        Equal(2, tutorial.PreloadCalls, "registered tutorial Preload invoked");
        Equal(2, signal.PreloadCalls, "registered signal Preload invoked");

        DspCore.Tabs.AddTab(new CoreTabDescriptor("missing-icon-tab", "mod.preload", "Missing Icon Tab", "unregistered-icon"));
        DiagnosticRuntime.RunPostLoadChecks();
        True(DspCore.Diagnostics.GetIssues().Any(issue => issue.Code == "tab.icon.unknown"), "post-load diagnostics detects tab missing icon after mod registration");
    }

    private static void ModelCloneDeepCopiesArraysAndRebuildsModelArray()
    {
        var source = new ModelProto
        {
            ID = 100,
            Name = "source-model",
            prefabDesc = new PrefabDesc
            {
                modelIndex = 100,
                portIds = new[] { 1, 2, 3 }
            }
        };
        LDB.models.dataArray = new[] { source };
        DspCore.Models.Register(new ModelDescriptor(
            ownerModGuid: "mod.logic",
            sourceModelIndex: 100,
            modelIndex: 205,
            configurePrefab: prefab =>
            {
                prefab.portIds![0] = 99;
            }));

        ModelRuntime.Apply();
        Equal(1, source.prefabDesc.portIds[0], "source prefab array must not be mutated by cloned prefab configuration");
        var clone = LDB.models.Select(205)!;
        Equal(99, clone.prefabDesc!.portIds![0], "cloned prefab array contains updated value");
        True(LDB.models.modelArray.Length > 205 && ReferenceEquals(clone, LDB.models.modelArray[205]), "LDB.models.modelArray rebuilt with cloned model");
    }

    private static void LifecycleSidecarRecords()
    {
        Directory.CreateDirectory(GameConfig.gameSaveFolder);
        EntityLifecycleRuntime.Initialize();
        PlanetLifecycleRuntime.Initialize();
        GalaxyLifecycleRuntime.Initialize();
        var handlers = DspCore.Saves.GetAll().ToDictionary(r => r.ModGuid, r => r.Handler);
        void RoundTrip(string id, Action<BinaryWriter> write)
        {
            var handler = handlers[id];
            var bytes = NamedSaveBuild(write);
            using (var reader = new BinaryReader(new MemoryStream(bytes))) handler.Import(reader);
            SequenceEqual(bytes, NamedSaveBuild(handler.Export), id + " pending record bytes");
            SaveRuntime.OnSave("pending");
            handler.IntoOtherSave();
            True(SaveRuntime.OnPreLoad("pending"), id + " reload");
            SaveRuntime.OnPostLoad();
            SequenceEqual(bytes, NamedSaveBuild(handler.Export), id + " survives sidecar filtering");
            handler.IntoOtherSave();
        }

        RoundTrip("DSPCore.EntityLifecycle", w =>
        {
            w.Write(1); w.Write(1); w.Write(701); w.Write(12); w.Write("mod.unloaded.comp");
            w.Write(4); w.Write(new byte[] { 1, 2, 3, 4 });
        });
        RoundTrip("DSPCore.PlanetLifecycle", w =>
        {
            w.Write(1); w.Write(1); w.Write(702); w.Write("mod.unloaded.sys");
            w.Write(3); w.Write(new byte[] { 7, 8, 9 });
        });
        foreach (var star in new[] { false, true })
        {
            RoundTrip("DSPCore.GalaxyLifecycle", w =>
            {
                w.Write(1);
                if (star) w.Write(0); // No galaxy records.
                w.Write(1); w.Write(star ? 7 : 0); w.Write("mod.unloaded.world");
                w.Write(4); w.Write(42);
                if (!star) w.Write(0); // No star records.
            });
        }

        var factory = CreateFactory(701, 12, 1001, 2001);
        DspCore.Components.Register(new ComponentDescriptor("comp", "mod.a", (_, _, _, _) => new TestComponent(), itemId: 1001));
        EntityLifecycleRuntime.AttachComponents(factory, 12, new PrefabDesc { modelIndex = 2001 }, 0);
        DspCore.Bind("mod.b", ModKind.Standard).RegisterPlanetSystem<TestPlanetSystem>("planet");
        PlanetLifecycleRuntime.EnsureFactory(factory);
        DspCore.Bind("mod.c", ModKind.Standard).RegisterStarSystem<TestStarSystem>("star");
        GalaxyLifecycleRuntime.EnsureGalaxy(new GalaxyData { stars = [new StarData { id = 7 }] });
        SaveRuntime.OnSave("live");
        var path = Path.ChangeExtension(GameSave.SavePath("live"), ".dspcore");
        Equal(3, BitConverter.ToInt32(File.ReadAllBytes(path), 8), "live records count even with empty payloads or only star systems");
        EntityLifecycleRuntime.RemoveComponents(factory, 12);
        PlanetLifecycleRuntime.ClearAllState();
        GalaxyLifecycleRuntime.ClearAllState();
        SaveRuntime.OnSave("live");
        False(File.Exists(path), "empty former entity buckets are not data");
    }

    private static void RecipeTypeCrossPlanetResolutionViaSignPool()
    {
        LDB.items.dataArray = [ProductionMachine(2303, ERecipeType.Assemble), ProductionMachine(2305, ERecipeType.Assemble)];
        var recipe = new RecipeProto { ID = 505, Name = "QuantumForgeRecipe", Type = ERecipeType.Assemble };
        LDB.recipes.dataArray = new[] { recipe };
        DspCore.Bind("mod.logic", ModKind.Standard).RegisterRecipeType("mod.quantum-forge", "Quantum Forge", o => { o.RecipeIds = [505]; o.AssemblerItemIds = [2305]; });
        RecipeTypeRuntime.Apply();

        var localFactory = CreateFactory(planetId: 101, entityId: 5, protoId: 2303, modelIndex: 10);
        localFactory.entitySignPool = new SignData[8];
        var remoteFactory = CreateFactory(planetId: 202, entityId: 5, protoId: 2305, modelIndex: 11);
        remoteFactory.entitySignPool = new SignData[8];

        GameMain.localPlanet = localFactory.planet;
        GameMain.data = new GameData
        {
            factories = new[] { localFactory, remoteFactory },
            factoryCount = 2
        };

        False(RecipeTypeRuntime.CanAssemblerUseRecipe(5, 505, localFactory.entitySignPool), "local planet assembler 2303 rejected");
        True(RecipeTypeRuntime.CanAssemblerUseRecipe(5, 505, remoteFactory.entitySignPool), "remote planet assembler 2305 allowed via signPool despite different localPlanet");
    }

    private static void SparseEntityLookupWithoutEntityDataBloat()
    {
        True(typeof(EntityData).GetField("customId") == null, "EntityData does not require injected customId field");
        True(typeof(EntityData).GetField("customType") == null, "EntityData does not require injected customType field");
        True(typeof(EntityData).GetField("customData") == null, "EntityData stays pure value type without managed references");

        DspCore.Components.Register(new ComponentDescriptor(
            "mod.sparse.primary",
            "mod.sparse",
            (_, _, _, _) => new PrimaryTestEntityComponent(),
            itemId: 2303));
        DspCore.Components.Register(new ComponentDescriptor(
            "mod.sparse.secondary",
            "mod.sparse",
            (_, _, _, _) => new SecondaryTestEntityComponent(),
            modelIndex: 10));

        var factoryA = CreateFactory(planetId: 101, entityId: 5, protoId: 2303, modelIndex: 10);
        factoryA.index = 0;
        var factoryB = CreateFactory(planetId: 202, entityId: 5, protoId: 2303, modelIndex: 11);
        factoryB.index = 1;
        var beltFactory = CreateFactory(planetId: 303, entityId: 5, protoId: 2001, modelIndex: 35);
        beltFactory.index = 2;

        EntityLifecycleRuntime.AttachComponents(factoryA, 5, new PrefabDesc { modelIndex = 10 }, 0);
        EntityLifecycleRuntime.AttachComponents(factoryB, 5, new PrefabDesc { modelIndex = 11 }, 0);
        EntityLifecycleRuntime.AttachComponents(beltFactory, 5, new PrefabDesc { modelIndex = 35 }, 0);

        True(EntityLifecycleRuntime.TryGet<PrimaryTestEntityComponent>(factoryA, 5, out var primaryA), "multi-component slot resolves first component");
        True(EntityLifecycleRuntime.TryGet<SecondaryTestEntityComponent>(factoryA, 5, out var secondaryA), "multi-component slot resolves second component");
        True(EntityLifecycleRuntime.TryGet<PrimaryTestEntityComponent>(factoryB, 5, out var primaryB), "single-component slot resolves on planet B");
        False(EntityLifecycleRuntime.TryGet<SecondaryTestEntityComponent>(factoryB, 5, out _), "planet B does not match modelIndex 10");
        False(EntityLifecycleRuntime.TryGet<PrimaryTestEntityComponent>(beltFactory, 5, out _), "non-matching vanilla belt creates no component");
        True(primaryA != null && secondaryA != null && primaryB != null && !ReferenceEquals(primaryA, primaryB), "per-planet buckets remain isolated");

        EntityLifecycleRuntime.RemoveComponents(factoryA, 5);
        False(EntityLifecycleRuntime.TryGet<PrimaryTestEntityComponent>(factoryA, 5, out _), "removed entity slot clears first component");
        False(EntityLifecycleRuntime.TryGet<SecondaryTestEntityComponent>(factoryA, 5, out _), "removed entity slot clears second component");
        True(EntityLifecycleRuntime.TryGet<PrimaryTestEntityComponent>(factoryB, 5, out _), "removing planet A entity preserves planet B component");
    }

    private static void HotPathCachesAndBatchProtoScaling()
    {
        Equal(1, DspCore.BuildBar.GetMaxRow(), "BuildBar starts at max row 1");
        DspCore.BuildBar.BindQuickBar(2, 3, 1, 2303);
        Equal(3, DspCore.BuildBar.GetMaxRow(), "BuildBar cache updates max row on bind");
        var corruptSlot = new BuildBarSlot(2, int.MaxValue, 1);
        DspCore.BuildBar.SetPlayerOverride(corruptSlot, 2303);
        Equal(3, DspCore.BuildBar.GetMaxRow(), "outlier save row cannot expand the button pool");
        DspCore.BuildBar.ClearPlayerOverride(corruptSlot);
        var effective1 = DspCore.BuildBar.GetEffectiveBindingsReadOnly();
        var effective2 = DspCore.BuildBar.GetEffectiveBindingsReadOnly();
        True(ReferenceEquals(effective1, effective2), "BuildBar cached read-only effective bindings avoids per-frame allocations");
        DspCore.BuildBar.SetPlayerOverride(2, 3, 1, 0);
        Equal(1, DspCore.BuildBar.GetMaxRow(), "BuildBar cache invalidates max row after clearing row-3 slot");

        var keyBinds = new KeyBindRegistry();
        var initialKeyVersion = keyBinds.Version;
        keyBinds.Register(new KeyBindDescriptor("perf.key", "mod.perf", "Perf Key", "F8", Callback: static () => { }));
        True(keyBinds.Version > initialKeyVersion, "KeyBind registry increments version on register");
        True(ReferenceEquals(keyBinds.GetSnapshot(), keyBinds.GetSnapshot()), "KeyBind snapshot reuses cached array");

        StableProtoIdRuntime.BeginBatch();
        try
        {
            for (var i = 0; i < 300; i++)
            {
                var item = new ItemProto { Name = "BatchItem" + i, prefabDesc = PrefabDesc.none };
                DspCore.ProtoRegistration.RegisterItem(item, "mod.batch", new ProtoStableId("item-" + i));
            }
        }
        finally
        {
            StableProtoIdRuntime.EndBatch();
        }

        True(DspCore.ProtoRegistration.TryResolveId(ProtoKind.Item, "mod.batch:item-0", out var firstId), "first batch item resolves in O(1)");
        True(DspCore.ProtoRegistration.TryResolveId(ProtoKind.Item, "mod.batch:item-299", out var lastId), "last batch item resolves in O(1)");
        True(firstId >= StableProtoIdRuntime.SafeCustomIdStart && lastId < 12000 && lastId != firstId && DspCore.ProtoRegistration.GetAll().Select(e => ((Proto)e.Proto).ID).Distinct().Count() == 300, "300 batch items allocate unique safe IDs");
    }

    private sealed class PrimaryTestEntityComponent : CoreFactoryComponent
    {
    }

    private sealed class SecondaryTestEntityComponent : CoreFactoryComponent
    {
    }

    private static void CrossModStableIdLookupAndSaveSnapshot()
    {
        ItemProto? resolvedFromModB = null;
        var resolvedIdInModB = 0;

        DspCore.ProtoRegistration.Data("mod.alpha", data =>
        {
            var item = new ItemProto { Name = "QuantumCore", prefabDesc = PrefabDesc.none };
            data.RegisterItem("quantum-core", item);
        });

        DspCore.ProtoRegistration.DataUpdates("mod.beta", data =>
        {
            resolvedFromModB = data.GetItem("mod.alpha:quantum-core");
            data.TryGetItemId("mod.alpha:quantum-core", out resolvedIdInModB);
        });

        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);

        True(resolvedFromModB != null, "Mod B finds Mod A item via qualified string key");
        True(resolvedIdInModB >= StableProtoIdRuntime.SafeCustomIdStart && resolvedIdInModB < 12000, "resolved cross-mod ID is in safe range");
        Equal(resolvedFromModB!.ID, resolvedIdInModB, "TryResolveItemId matches FindItem ID");
        True(DspCore.ProtoRegistration.TryGetStableKey(ProtoKind.Item, resolvedIdInModB, out var reverseQualified), "reverse qualified lookup succeeds");
        Equal("mod.alpha:quantum-core", reverseQualified, "reverse qualified string key matches");

        StableProtoIdRuntime.Initialize();
        var saveHandler = DspCore.Saves.GetAll().Single(item => item.ModGuid == "DSPCore.StableProtoIds").Handler;
        byte[] mismatchSave;
        using (var ms = new MemoryStream())
        {
            using (var writer = new BinaryWriter(ms, Encoding.UTF8, true))
            {
                writer.Write(1);
                writer.Write(1);
                writer.Write((int)ProtoKind.Item);
                writer.Write("mod.alpha");
                writer.Write("quantum-core");
                writer.Write(resolvedIdInModB + 5);
            }

            mismatchSave = ms.ToArray();
        }

        using (var ms = new MemoryStream(mismatchSave))
        using (var reader = new BinaryReader(ms, Encoding.UTF8))
        {
            saveHandler.Import(reader);
        }

        True(DspCore.Diagnostics.GetIssues().Any(issue => issue.Code == "proto.stableId.saveMismatch"), "save mismatch records diagnostic warning");
    }

    private static void CrossModInteropServicesCommandsAndEvents()
    {
        var serviceInstance = new List<string> { "megastructure-v1" };
        DspCore.Bind("mod.mega", ModKind.Standard).PublishService( serviceInstance);
        True(Interop.TryGetService<List<string>>(out var fetchedService), "published service can be retrieved");
        True(ReferenceEquals(serviceInstance, fetchedService), "fetched service matches published instance");

        DspCore.Bind("mod.math", ModKind.Standard).RegisterCommand<(int a, int b), int>("add", pair => pair.a + pair.b, "Adds two integers");
        True(Interop.HasCommand("mod.math:add"), "registered command is discoverable");
        True(Interop.TryInvoke<(int, int), int>("mod.math:add", (19, 23), out var sum), "command invocation succeeds");
        Equal(42, sum, "command return value matches");

        var received = new List<string>();
        var brokenCalled = false;
        using var sub1 = DspCore.Bind("mod.listener.bad", ModKind.Standard).Subscribe<string>("mod.gb:planet-liberated", _ =>
        {
            brokenCalled = true;
            throw new InvalidOperationException("listener boom");
        });
        using var sub2 = DspCore.Bind("mod.listener.good", ModKind.Standard).Subscribe<string>("mod.gb:planet-liberated", msg => received.Add(msg));

        var publisher = DspCore.Bind("mod.gb", ModKind.Standard);
        var delivered = publisher.Publish("planet-liberated", "planet-101");
        True(brokenCalled, "broken subscriber ran");
        Equal(1, delivered, "healthy subscriber still received event despite broken subscriber");
        SequenceEqual(new[] { "planet-101" }, received, "event payload delivered intact");

        sub2.Dispose();
        Equal(0, publisher.Publish("planet-liberated", "planet-102"), "disposed subscriber stops receiving events");

        received.Clear();
        Action listener = () => received.Add("A");
        using var first = DspCore.Bind("mod", ModKind.Standard).Subscribe("order", listener);
        using var middle = DspCore.Bind("mod", ModKind.Standard).Subscribe("order", () => received.Add("B"));
        var last = DspCore.Bind("mod", ModKind.Standard).Subscribe("order", listener);
        System.Threading.Tasks.Parallel.Invoke(last.Dispose, last.Dispose);
        DspCore.Bind("mod", ModKind.Standard).Publish("order");
        SequenceEqual(new[] { "A", "B" }, received, "each handle removes only its own registration once");

        var invoked = false;
        DspCore.Bind("mod", ModKind.Standard).RegisterCommand<int>("void", _ => { invoked = true; });
        False(Interop.TryInvoke<int, string>("mod:void", 1, out _), "void command has no result");
        False(invoked, "mismatched call has no side effects");
        int charges = 0;
        DspCore.Bind("bank", ModKind.Standard).RegisterCommand<int, string>("charge", amount => { charges += amount; return "ok"; });
        False(Interop.TryInvoke<int, int>("bank:charge", 10, out _), "wrong result type");
        Equal(0, charges, "incompatible result must not debit balance");
        False(Interop.TryInvoke<int>("bank:charge", 10), "void request cannot discard a result");
        Equal(0, charges, "wrong overload has no side effect");
        True(Interop.TryInvoke<object, object>("bank:charge", 10, out var receipt) && receipt is "ok", "boxed argument and wider result");
        Equal(10, charges, "only the valid request debited the balance");
        Func<object, string> broad = _ => { charges++; return "bad"; };
        DspCore.Bind("bank", ModKind.Standard).RegisterCommand<string, string>("narrow", broad);
        False(Interop.TryInvoke<Stream, object>("bank:narrow", null!, out _), "unrelated null cannot reach a variant delegate");
        False(Interop.TryInvoke<Stream, object>("bank:narrow", Stream.Null, out _), "declared argument takes precedence");
        Action<object> any = _ => charges++;
        var bank = DspCore.Bind("bank", ModKind.Standard);
        using var narrow = bank.Subscribe<string>("narrow", any);
        Equal(0, bank.Publish<Stream>("narrow", null!), "null event must match declared type");
        Equal(0, bank.Publish("narrow", Stream.Null), "event variance cannot widen registration");
        Equal(10, charges, "unrelated calls have no effect");
        Equal(1, bank.Publish<string>("narrow", null!), "compatible null still delivered");
    }

    private static void DataPhaseOrdering()
    {
        var phaseOrder = new List<string>();
        var consumer = DspCore.Bind("mod.consumer", ModKind.Standard);
        var provider = DspCore.Bind("mod.provider", ModKind.Standard);
        var first = DspCore.Bind("mod.first", ModKind.Standard);
        var reader = consumer.ModifyProtos(_ => phaseOrder.Add("consumer"));
        provider.ModifyProtos(_ => phaseOrder.Add("provider")).Priority(100);
        first.ModifyProtos(_ => phaseOrder.Add("first")).Before("mod.provider").Priority(500);
        consumer.ModifyProtos(_ => phaseOrder.Add("independent"));
        reader.After("mod.first").After("mod.provider").After(" mod.provider ").Priority(-100).Purpose("read recipes");
        var readback = DspCore.ProtoRegistration.GetActionsByPhase(CoreDataPhase.DataUpdates).Single(a => a.Purpose == "read recipes");
        SequenceEqual(new[] { "mod.first", "mod.provider" }, readback.AfterMods, "dependencies append once in declaration order");
        var index = consumer.OnProtosLoaded(_ => phaseOrder.Add("index"));
        Equal(0, phaseOrder.Count, "registration does not execute phase callbacks");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        SequenceEqual(new[] { "independent", "first", "provider", "consumer" }, phaseOrder, "phase actions obey before/after mod constraints regardless of numeric priority");
        Reject<InvalidOperationException>(() => reader.Priority(1));
        Reject<InvalidOperationException>(() => reader.After("late"));
        Reject<InvalidOperationException>(() => reader.Before("late"));
        Reject<InvalidOperationException>(() => reader.Purpose("late"));
        index.Purpose("still open");
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.PostLoad);
        Reject<InvalidOperationException>(() => index.Before("late"));
        SequenceEqual(new[] { "independent", "first", "provider", "consumer", "index" }, phaseOrder, "reader runs only at post-load");
    }

    private static void DeferredChainingForIconsAndBuildBar()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "dspcore-deferred-icon-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var pngPath = Path.Combine(tempDir, "deferred.png");
        File.WriteAllBytes(pngPath, new byte[] { 1, 2, 3, 4 });
        try
        {
            var item = new ItemProto { Name = "DeferredItem", prefabDesc = PrefabDesc.none };
            // Intentionally bind icon & build bar BEFORE registering with ProtoStableId (while item.ID == 0)
            var mod = DspCore.Bind("mod.defer", ModKind.Standard);
            item.BindIcon(mod.Resources, "deferred-icon", pngPath);
            True(item.BindBuildBarWhenReady(new BuildBarSlot(3, 2, 6)), "deferred SetBuildBar accepted while item.ID is 0");
            mod.TestPhase().RegisterItem("deferred-item", item);
            var remapped = mod.TestPhase().RegisterItem("remapped-item", new ItemProto { ID = item.ID }.BindIcon(mod.Resources, "remapped", pngPath));

            True(item.ID >= StableProtoIdRuntime.SafeCustomIdStart && item.ID < 12000, "item received safe ID on register");
            Equal(item.ID, DspCore.BuildBar.GetEffectiveBindings()[new BuildBarSlot(3, 2, 6)], "deferred build bar materialized to final item ID");

            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
            IconRuntime.ApplyIcons();
            True(item.IconSprite != null, "deferred icon binding resolved final item ID and applied sprite");
            True(remapped.IconSprite != null, "icon follows reassigned ID after collision");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }

    private static void FluentBuildersWithCrossModStringReferences()
    {
        var sourceModel = new ModelProto
        {
            ID = 65,
            Name = "AssemblerMk3",
            prefabDesc = new PrefabDesc { modelIndex = 65, customValue = 10, portIds = new[] { 1, 2 } }
        };
        var sourceBuilding = new ItemProto
        {
            ID = 2305,
            Name = "AssemblerMk3",
            ModelIndex = 65,
            StackSize = 50,
            Type = EItemType.Production,
            prefabDesc = sourceModel.prefabDesc
        };
        LDB.models.dataArray = new[] { sourceModel };
        LDB.items.dataArray = new[] { sourceBuilding };

        ItemProtoBuilder? quantumAssembler = null;
        ItemProtoBuilder? quantumChip = null;
        RecipeProtoBuilder? makeChip = null;
        TechProtoBuilder? quantumTech = null;

        // Mod B declares a recipe referencing Mod A's item BEFORE Mod A registers it!
        DspCore.ProtoRegistration.Data("mod.beta", data =>
        {
            makeChip = data.CreateRecipe("make-quantum-chip", ERecipeType.Assemble, 2,
                [new("mod.alpha:quantum-core", 2), new(2305)], [new("quantum-chip")])
                .Name("quantum.recipe.make-chip").UnlockByTech("quantum-tech");

            quantumChip = data.CreateItem("quantum-chip", EItemType.Material, 200, "chip.png", "qchip", 3102)
                .Name("quantum.item.chip");

            quantumTech = data.CreateTech("quantum-tech", ResearchCost.Seconds(120, new ItemAmount("mod.alpha:quantum-core", 20)))
                .Name("quantum.tech.main")
                .UnlockRecipe("make-quantum-chip")
                .Position(12f, -4f);
        });

        DspCore.ProtoRegistration.DataUpdates("mod.balance", data =>
        {
            var recipe = data.GetRecipe("mod.beta:make-quantum-chip");
            SequenceEqual(new[] { 2, 1 }, recipe.ItemCounts, "Data resolved both counts before balancing");
            recipe.ItemCounts[Array.IndexOf(recipe.Items, 2305)] = 3;
        });

        // Mod A registers the core item and clones a building + its model & prefab
        DspCore.ProtoRegistration.Data("mod.alpha", data =>
        {
            data.CreateItem("quantum-core", EItemType.Material, 100, "core.png", "qcore", 3101).Name("quantum.item.core");
            quantumAssembler = data.CloneBuilding("quantum-assembler", sourceItemId: 2305).Name("quantum.item.assembler")
                .BuildBar(3, 2, 1)
                .ConfigurePrefab(prefab =>
                {
                    prefab.customValue = 40000;
                    prefab.portIds![0] = 77;
                });
        });

        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        True(DspCore.ProtoRegistration.TryResolveId(ProtoKind.Item, "mod.alpha:quantum-core", out var coreId), "Mod A quantum-core resolved");
        SequenceEqual(new[] { coreId, 2305 }, makeChip!.Proto.Items, "forward input retains declaration order");
        SequenceEqual(new[] { 2, 3 }, makeChip.Proto.ItemCounts, "forward reference preserves balance edits");
        SequenceEqual(new[] { quantumChip!.Id }, makeChip.Proto.Results, "local string output resolved on recipe");
        SequenceEqual(new[] { coreId }, quantumTech!.Proto.Items, "cross-mod string matrix resolved on tech");
        SequenceEqual(new[] { makeChip.Id }, quantumTech.Proto.UnlockRecipes, "string unlock recipe resolved on tech (deduplicated)");

        True(quantumAssembler!.Proto.ModelIndex != 65 && LDB.models.Select(65) == sourceModel, "new building leaves the vanilla model addressable");
        var clonedModel = LDB.models.Select(quantumAssembler.Proto.ModelIndex);
        True(clonedModel != null, "CloneBuilding created cloned ModelProto");
        Equal(40000, clonedModel!.prefabDesc!.customValue, "CloneBuilding ConfigurePrefab applied");
        Equal(1, sourceModel.prefabDesc.portIds![0], "source vanilla PrefabDesc array untouched");
        Equal(quantumAssembler.Id, DspCore.BuildBar.GetEffectiveBindings()[new BuildBarSlot(3, 2, 1)], "CloneBuilding BuildBar wired");
        Equal("quantum.item.assembler", quantumAssembler.Proto.Name, "CloneBuilding assigned pure localization nameKey");
        Equal("quantum.item.chip", quantumChip.Proto.Name, "CreateItem assigned pure localization nameKey");
    }

    private static void ReactiveOptionsAndAutoSaveCollections()
    {
        OptionRuntime.BindForTests();
        var enabled = DspCore.Bind("reactive", ModKind.Standard).OptionsSection("Mod.Reactive").BindBool( "Enabled", true, "Reactive toggle");
        var speed = DspCore.Bind("reactive", ModKind.Standard).OptionsSection("Mod.Reactive").BindIntRange( "Speed", 3, (1, 10), "Speed slider");

        bool observedBool = enabled;
        int observedSpeed = speed;
        var changeEvents = 0;
        enabled.Changed += val =>
        {
            observedBool = val;
            changeEvents++;
        };
        speed.Changed += val =>
        {
            observedSpeed = val;
            changeEvents++;
        };

        True(enabled, "implicit bool conversion reads default");
        Equal(3, (int)speed, "implicit int conversion reads default");

        OptionRuntime.SetString("Mod.Reactive", "Enabled", "False");
        OptionRuntime.SetString("Mod.Reactive", "Speed", "99");
        False(enabled, "live bool reflects runtime update");
        False(observedBool, "Changed event fired with false");
        Equal(10, observedSpeed, "IntRange clamps incoming value and fires Changed");
        Equal(2, changeEvents, "both Changed listeners fired once");

        enabled.Reset();
        True(enabled, "Reset restores default");
        Equal(3, changeEvents, "Reset triggers Changed");

        var state = new CollectionSaveState
        {
            Ids = new[] { 10, 20, 30 },
            Names = new List<string> { "alpha", "beta" },
            Flags = new HashSet<int> { 7, 9 },
            Scores = new Dictionary<string, int> { ["sol"] = 100, ["vega"] = 250 },
            Nested = new NestedSaveInfo { Label = "tier-3", Power = 42.5f }
        };
        var handler = new AutoSaveHandler<CollectionSaveState>("mod.collections", state, version: 2, migrate: null, intoOtherSave: null);

        state.Ids = new[] { 99, 100 };
        state.Names.Add("gamma");
        state.Flags.Add(11);
        state.Scores["sirius"] = 500;
        state.Nested = new NestedSaveInfo { Label = "tier-9", Power = 99.5f };

        byte[] bytes;
        using (var ms = new MemoryStream())
        {
            using (var writer = new BinaryWriter(ms, Encoding.UTF8, true))
            {
                handler.Export(writer);
            }

            bytes = ms.ToArray();
        }

        // Verify IntoOtherSave deep-clones defaults so previous mutations did not leak
        handler.IntoOtherSave();
        SequenceEqual(new[] { 10, 20, 30 }, state.Ids, "array restored to clean default");
        SequenceEqual(new[] { "alpha", "beta" }, state.Names, "list restored to clean default copy");
        Equal(2, state.Scores.Count, "dictionary restored to clean default copy");
        Equal("tier-3", state.Nested!.Label, "nested object restored to clean default copy");

        using (var ms = new MemoryStream(bytes))
        using (var reader = new BinaryReader(ms, Encoding.UTF8))
        {
            handler.Import(reader);
        }

        SequenceEqual(new[] { 99, 100 }, state.Ids, "array round-tripped");
        SequenceEqual(new[] { "alpha", "beta", "gamma" }, state.Names, "list round-tripped");
        True(state.Flags.SetEquals(new[] { 7, 9, 11 }), "hashset round-tripped");
        Equal(500, state.Scores["sirius"], "dictionary round-tripped");
        Equal("tier-9", state.Nested!.Label, "nested object label round-tripped");
        Equal(99.5f, state.Nested.Power, "nested object float round-tripped");
    }

    private sealed class CollectionSaveState
    {
        [CoreSaveField("ids")]
        public int[] Ids { get; set; } = Array.Empty<int>();

        [CoreSaveField("names")]
        public List<string> Names { get; set; } = new();

        [CoreSaveField("flags")]
        public HashSet<int> Flags { get; set; } = new();

        [CoreSaveField("scores")]
        public Dictionary<string, int> Scores { get; set; } = new();

        [CoreSaveField("nested")]
        public NestedSaveInfo? Nested { get; set; }
    }

    private sealed class NestedSaveInfo
    {
        [CoreSaveField("label")]
        public string Label { get; set; } = string.Empty;

        [CoreSaveField("power")]
        public float Power { get; set; }
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
        }
    }

    private static void True(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void False(bool value, string message)
    {
        if (value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Contains(string text, string expected, string message)
    {
        if (!text.Contains(expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
    {
        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidOperationException($"{message}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]");
        }
    }

    private static void ResetStableProtoIds()
    {
        StableProtoIdRuntime.ResetForTests();
    }

    private static void ResetModelRuntime()
    {
        typeof(ModelRuntime).GetField("applied", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, false);
    }

    private static void ResetIconRuntime()
    {
        ((System.Collections.IDictionary)typeof(IconRuntime).GetField("SpriteCache", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!).Clear();
        MountedBundleRuntime.ResetForTests();
    }

    private sealed class TestState
    {
        [CoreSaveField("count", 2)]
        public int Count { get; set; }

        [CoreSaveField("name", 1)]
        public string Name { get; set; } = string.Empty;

        [CoreSaveField("mode", 3)]
        public TestMode Mode { get; set; }
    }

    private enum TestMode
    {
        First = 1,
        Second = 2
    }

    private static PlanetFactory CreateFactory(int planetId, int entityId, int protoId, int modelIndex)
    {
        var factory = new PlanetFactory
        {
            planet = new PlanetData { id = planetId },
            entityPool = new EntityData[Math.Max(entityId + 1, 4)]
        };
        factory.planet.factory = factory;
        factory.entityPool[entityId] = new EntityData
        {
            id = entityId,
            protoId = protoId,
            modelIndex = modelIndex
        };
        return factory;
    }

    private static byte[] ExportGalaxyLifecycleSave()
    {
        var handler = CreateGalaxyLifecycleSaveHandler();
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            handler.Export(writer);
        }

        return stream.ToArray();
    }

    private static void ImportGalaxyLifecycleSave(byte[] data)
    {
        var handler = CreateGalaxyLifecycleSaveHandler();
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, Encoding.UTF8);
        handler.Import(reader);
    }

    private static ICoreSaveHandler CreateGalaxyLifecycleSaveHandler()
    {
        var type = typeof(GalaxyLifecycleRuntime).GetNestedType("SaveHandler", BindingFlags.NonPublic)!;
        return (ICoreSaveHandler)Activator.CreateInstance(type)!;
    }

    private sealed class TestComponent : CoreFactoryComponent
    {
        public Action? DuringUpdate;
        public List<string> Events { get; } = new();

        public override void OnAdded(int prebuildId)
        {
            Events.Add("added:" + prebuildId);
        }

        public override void OnRemoved()
        {
            Events.Add("removed");
        }

        public override void PowerUpdate(long time, bool isActive)
        {
            Events.Add("power:" + time + ":" + isActive);
        }

        public override void Update(long time, bool isActive)
        {
            Events.Add("update:" + time + ":" + isActive);
            DuringUpdate?.Invoke();
        }

        public override void PostUpdate(long time)
        {
            Events.Add("post:" + time);
        }
    }

    private sealed class TestPlanetSystem : CorePlanetSystem
    {
        public List<string> Events { get; } = new();

        public override void Init()
        {
            Events.Add("init");
        }

        public override void IntoOtherSave()
        {
            Events.Add("into-other-save");
        }

        public override void DrawUpdate()
        {
            Events.Add("draw");
        }

        public override void PowerUpdate(long time, bool isActive)
        {
            Events.Add("power:" + time + ":" + isActive);
        }

        public override void PreUpdate(long time, bool isActive)
        {
            Events.Add("pre:" + time + ":" + isActive);
        }

        public override void Update(long time, bool isActive)
        {
            Events.Add("update:" + time + ":" + isActive);
        }

        public override void PostUpdate(long time)
        {
            Events.Add("post:" + time);
        }
    }

    private sealed class BrokenExportSystem : CoreGalaxySystem
    {
        public override void Export(BinaryWriter writer) => throw new IOException("broken galaxy export");
    }

    private sealed class TestGalaxySystem : CoreGalaxySystem
    {
        public List<string> Events { get; } = new();

        public int ExportValue { get; set; }

        public override void Init()
        {
            Events.Add("init");
        }

        public override void IntoOtherSave()
        {
            Events.Add("into-other-save");
        }

        public override void Update(long time)
        {
            Events.Add("update:" + time);
        }

        public override void Export(BinaryWriter writer)
        {
            writer.Write(ExportValue);
        }

        public override void Import(BinaryReader reader)
        {
            Events.Add("import:" + reader.ReadInt32());
        }
    }

    private sealed class TestStarSystem : CoreStarSystem
    {
        public List<string> Events { get; } = new();

        public int ExportValue { get; set; }

        public override void Init()
        {
            Events.Add("init");
        }

        public override void IntoOtherSave()
        {
            Events.Add("into-other-save");
        }

        public override void Update(long time)
        {
            Events.Add("update:" + time);
        }

        public override void Export(BinaryWriter writer)
        {
            writer.Write(ExportValue);
        }

        public override void Import(BinaryReader reader)
        {
            Events.Add("import:" + reader.ReadInt32());
        }
    }
}
