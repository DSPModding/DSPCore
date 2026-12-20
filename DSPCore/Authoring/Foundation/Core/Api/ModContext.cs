using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;

namespace DSPCore;

/// <summary>
/// 绑定单个模组的作用域上下文，自动复用模组 GUID、资源根、程序集与配置文件，大幅减少重复模板参数。
/// Scoped authoring context bound to a single mod, automatically reusing its GUID, asset root, assembly, and ConfigFile to eliminate boilerplate.
/// </summary>
public sealed partial class ModContext
{
    internal ModContext(string modGuid, ModKind kind, string rootPath, Assembly assembly, ConfigFile? configFile, params string[] exclusiveDomains)
    {
        if (string.IsNullOrWhiteSpace(modGuid))
        {
            throw new ArgumentException("Mod GUID cannot be empty.", nameof(modGuid));
        }

        Guid = modGuid.Trim();
        RootPath = ResourcePaths.Normalize(rootPath);
        Assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));
        DspCore.Diagnostics.Bind(Guid, kind, Assembly, exclusiveDomains);
        Kind = kind;
        Config = configFile;
        Resources = ModResources.Pack(Guid, RootPath, Assembly);

        if (!string.IsNullOrWhiteSpace(RootPath))
        {
            Resources.Root(Guid + ".root", Guid);
        }
    }

    /// <summary>
    /// 所属模组 GUID。
    /// Owning mod GUID.
    /// </summary>
    public string Guid { get; }

    /// <summary>绑定时声明的模组类型。The mod kind declared at binding.</summary>
    public ModKind Kind { get; }

    /// <summary>
    /// 指定当前模组在 DSPCore 界面（如「模组开局设定」「模组设置」）中显示的本地化键或显示名。
    /// Sets the localization key or display name shown for this mod across DSPCore UI surfaces such as Mod Start Options and Mod Settings.
    /// </summary>
    /// <param name="displayNameKey">模组显示名称的本地化键。Localization key for the mod display name.</param>
    /// <returns>当前模组上下文以支持链式调用。Current mod context for fluent chaining.</returns>
    public ModContext SetDisplayName(string displayNameKey)
    {
        ModDisplayNameRegistry.Register(Guid, displayNameKey);
        return this;
    }

    /// <summary>为当前模组声明独占域和兼容模组。Claims an exclusive domain and lists compatible mods for this mod.</summary>
    public void ClaimExclusiveDomain(string domainId, string? reason = null, params string[] compatibleModGuids) =>
        DspCore.Diagnostics.ClaimExclusiveDomain(Guid, domainId, reason, compatibleModGuids);

    /// <summary>追加当前模组在指定域内的兼容列表。Adds compatible mods to this mod's domain claim.</summary>
    public void DeclareDomainCompatibleWith(string domainId, params string[] compatibleModGuids) =>
        DspCore.Diagnostics.DeclareDomainCompatibleWith(Guid, domainId, compatibleModGuids);

    /// <summary>以当前模组身份登记巨构，自动补全当前模组前缀的局部键。Registers a structure with this mod and qualifies its local key with this mod's prefix.</summary>
    public void RegisterMegaStructure(MegaStructureDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        MegaStructures.Register(descriptor with { OwnerModGuid = Guid, Key = QualifySimulationKey(descriptor.Key) });
    }

    /// <summary>为当前模组登记恒星巨构。Registers a stellar structure for this mod.</summary>
    public void RegisterMegaStructure(string key, string displayNameKey, int? legacyTypeId = null) =>
        MegaStructures.Register(new MegaStructureDescriptor(QualifySimulationKey(key), Guid, RequireText(displayNameKey, nameof(displayNameKey))) { LegacyTypeId = legacyTypeId });

    /// <summary>为当前模组登记虚拟统计来源。Registers a virtual statistics source for this mod.</summary>
    public void RegisterVirtualStatSource(VirtualStatSourceDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        VirtualStats.Register(descriptor with { OwnerModGuid = Guid, SourceKey = QualifySimulationKey(descriptor.SourceKey) });
    }

    /// <summary>按恒星下标登记带库存和参考速度的来源。Registers a source with storage and reference speed by star index.</summary>
    public void RegisterVirtualStatSource(string key, int starIndex, string displayNameKey, Func<int, long>? getStorageCount = null,
        Func<int, double>? getReferenceSpeed = null) => VirtualStats.Register(new VirtualStatSourceDescriptor(QualifySimulationKey(key), Guid, starIndex, RequireText(displayNameKey, nameof(displayNameKey)))
        { GetStorageCount = getStorageCount, GetReferenceSpeed = getReferenceSpeed });

    /// <summary>为当前模组登记逐船速度修饰器。Registers a per-ship speed modifier for this mod.</summary>
    public IDisposable RegisterLogisticsShipModifier(string id, LogisticsShipSpeedModifier modifier, int priority = 0,
        bool clampBoundaryOvershoot = false, Func<bool>? isEnabled = null) =>
        Logistics.RegisterShipModifier(RequireText(id, nameof(id)), Guid, modifier ?? throw new ArgumentNullException(nameof(modifier)), priority, clampBoundaryOvershoot, isEnabled);

    /// <summary>为当前模组登记星际物流航程能耗修饰器。Registers an interstellar logistics trip energy modifier for this mod.</summary>
    public IDisposable RegisterLogisticsTripEnergyModifier(string id, LogisticsTripEnergyModifier modifier, int priority = 0,
        Func<bool>? isEnabled = null) =>
        Logistics.RegisterTripEnergyModifier(RequireText(id, nameof(id)), Guid, modifier ?? throw new ArgumentNullException(nameof(modifier)), priority, isEnabled);

    /// <summary>为当前模组按优先级登记发射井弹药覆写。Registers a prioritized silo ammo override for this mod.</summary>
    public void RegisterSiloAmmoOverride(string id, Func<DysonSphere, int, int, int> resolve, int priority = 0) =>
        MegaStructures.RegisterSiloAmmoOverride(QualifySimulationKey(id), resolve ?? throw new ArgumentNullException(nameof(resolve)), priority);

    /// <summary>为当前模组按优先级登记弹射器弹药覆写。Registers a prioritized ejector ammo override for this mod.</summary>
    public void RegisterEjectorAmmoOverride(string id, Func<DysonSphere, int, int, int> resolve, int priority = 0) =>
        MegaStructures.RegisterEjectorAmmoOverride(QualifySimulationKey(id), resolve ?? throw new ArgumentNullException(nameof(resolve)), priority);

    /// <summary>为当前模组登记共享星图开关。Registers a shared starmap toggle for this mod.</summary>
    public void RegisterStarmapToggle(string id, string labelKey, Action<bool> change) =>
        MegaStructures.RegisterStarmapToggle(QualifySimulationKey(id), RequireText(labelKey, nameof(labelKey)), change ?? throw new ArgumentNullException(nameof(change)));

    /// <summary>为当前模组登记共享星图悬停信息。Registers shared starmap cursor info for this mod.</summary>
    public void RegisterStarmapCursorInfo(string id, Func<StarData, string> format) =>
        MegaStructures.RegisterStarmapCursorInfo(QualifySimulationKey(id), format ?? throw new ArgumentNullException(nameof(format)));

    /// <summary>为当前模组登记性能监控采样条目。Registers a performance profiler entry for this mod.</summary>
    public ProfilerSampleHandle RegisterProfilerEntry(string id, string displayName, string? parentId = null) =>
        Diagnostics.RegisterProfilerEntry(QualifySimulationKey(id), Guid, RequireText(displayName, nameof(displayName)), parentId);

    /// <summary>为当前模组注册扩展建造栏的自定义库存显示提供方。Registers a custom build-bar inventory display provider for this mod.</summary>
    public bool RegisterInventoryDisplay(Func<int, int> getItemCount, Func<int, bool>? hasAnyItem = null)
    {
        if (getItemCount == null) throw new ArgumentNullException(nameof(getItemCount));
        return InventoryDisplay.Register(Guid, getItemCount, hasAnyItem ?? (id => getItemCount(id) > 0));
    }

    private string QualifySimulationKey(string key) => QualifySimulationKey(Guid, key);

    internal static string QualifySimulationKey(string ownerModGuid, string key)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Mod GUID cannot be empty.", nameof(ownerModGuid));
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Simulation key cannot be empty.", nameof(key));
        }

        var trimmed = key.Trim();
        if (trimmed.StartsWith(":", StringComparison.Ordinal) || trimmed.EndsWith(":", StringComparison.Ordinal) ||
            trimmed.IndexOf("::", StringComparison.Ordinal) >= 0)
        {
            throw new ArgumentException("Simulation key cannot contain an empty segment.", nameof(key));
        }

        var prefix = ownerModGuid.Trim() + ":";
        return trimmed.StartsWith(prefix, StringComparison.Ordinal) ? trimmed : prefix + trimmed;
    }

    private static string RequireText(string? value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value cannot be empty.", paramName);
        }

        return value!.Trim();
    }

    /// <summary>
    /// 模组资源根路径。
    /// Mod asset root path.
    /// </summary>
    public string RootPath { get; }

    /// <summary>
    /// 模组程序集。
    /// Mod assembly.
    /// </summary>
    public Assembly Assembly { get; }

    /// <summary>
    /// 模组自身的 BepInEx 配置文件（若已绑定）。
    /// The mod's own BepInEx ConfigFile, when bound.
    /// </summary>
    public ConfigFile? Config { get; }

    /// <summary>
    /// 模组资源包短入口。
    /// Mod resource pack short entry.
    /// </summary>
    public ModResourcePack Resources { get; }

    /// <summary>注册本模组的联机版本与加入设置。Registers this mod's multiplayer version and join settings.</summary>
    public void RegisterModSync(string version, Action<BinaryWriter>? exportJoinState = null,
        Action<BinaryReader>? importJoinState = null, Func<string, string, bool>? checkVersion = null) =>
        Multiplayer.RegisterModSync(Guid, version, exportJoinState, importJoinState, checkVersion);

    /// <summary>注册本模组的联机版本与延迟至星系就绪后执行的加入设置导入。Registers this mod's multiplayer version and deferred world-ready join-state import.</summary>
    public void RegisterModSyncWhenWorldReady(string version, Action<BinaryWriter>? exportJoinState = null,
        Action<BinaryReader>? importWhenWorldReady = null, Func<string, string, bool>? checkVersion = null) =>
        Multiplayer.RegisterModSyncWhenWorldReady(Guid, version, exportJoinState, importWhenWorldReady, checkVersion);

    /// <summary>加载本模组的附属资源 DLL（如 <c>MyMod.Resource.dll</c>），供图标与翻译表复用。Loads a companion resource DLL (such as <c>MyMod.Resource.dll</c>) for icons and translations.</summary>
    public Assembly LoadResourceAssembly(string dllPathOrFileName) =>
        Resources.LoadResourceAssembly(dllPathOrFileName);

    /// <summary>加载模组的独立资源 DLL 并挂载匹配的 PNG。 Loads a standalone resource DLL for this mod and mounts matching PNGs.</summary>
    public VirtualIconMount MountResourceAssembly(string dllPathOrFileName, string resourcePrefix, string virtualPathPrefix) =>
        Resources.MountResourceAssembly(dllPathOrFileName, resourcePrefix, virtualPathPrefix);

    /// <summary>将程序集中的匹配 PNG 挂载到虚拟前缀。 Mounts matching PNGs from an assembly under a virtual prefix.</summary>
    public VirtualIconMount MountResourceAssembly(Assembly assembly, string resourcePrefix, string virtualPathPrefix) =>
        Resources.MountResourceAssembly(assembly, resourcePrefix, virtualPathPrefix);

    /// <summary>为模组挂载 AB 包中的精灵和纹理。 Mounts AssetBundle sprites and textures for this mod.</summary>
    public VirtualIconMount MountAssetBundle(string bundlePath, string virtualPathPrefix, string? assetNamePrefix = null) =>
        Resources.MountAssetBundle(bundlePath, virtualPathPrefix, assetNamePrefix);

    /// <summary>为模组挂载 AB 包并可选覆盖预制体共享材质。Mounts an AssetBundle for this mod with optional prefab material overrides.</summary>
    public VirtualIconMount MountAssetBundle(string bundlePath, string virtualPathPrefix, string? assetNamePrefix,
        UnityEngine.Material[]? materialOverrides) =>
        Resources.MountAssetBundle(bundlePath, virtualPathPrefix, assetNamePrefix, materialOverrides);

    /// <summary>查找本模组或 DSPCore 已挂载的 AssetBundle 实例，避免重复 LoadFromFile。Looks up a mounted AssetBundle to avoid duplicate LoadFromFile calls.</summary>
    public bool TryGetAssetBundle(string nameOrPath, out UnityEngine.AssetBundle? bundle) =>
        Resources.TryGetAssetBundle(nameOrPath, out bundle);

    /// <summary>为模组挂载本地目录中的 PNG。 Mounts PNGs from a local directory for this mod.</summary>
    public VirtualIconMount MountIconDirectory(string directoryPath, string virtualPathPrefix) =>
        Resources.MountIconDirectory(directoryPath, virtualPathPrefix);

    /// <summary>注册属于当前模组的堆叠修饰器。 Registers a stack modifier owned by this mod.</summary>
    public void StackModifier(string id, StackScope scope, StackModifierKind kind, double value, int? itemId = null,
        EItemType? itemType = null, Func<ItemProto, bool>? predicate = null, Func<bool>? isEnabled = null) =>
        Stacks.Register(id, Guid, scope, kind, value, itemId, itemType, predicate, isEnabled);

    /// <summary>注册本模组的生产过程提供器。 Registers a production process provider for this mod.</summary>
    public IDisposable RegisterProductionProvider(IProductionProcessProvider provider, string? providerId = null) =>
        Production.RegisterProvider(Guid, provider, providerId);

    /// <summary>注册所属 GUID 与本模组一致的生产过程。 Registers a process whose owner matches this mod.</summary>
    public IDisposable RegisterProductionProcess(IProductionProcess process)
    {
        if (process == null) throw new ArgumentNullException(nameof(process));
        if (process.OwnerModGuid != Guid) throw new ArgumentException("Process owner must match the bound mod GUID.", nameof(process));
        return Production.RegisterProcess(process);
    }

    /// <summary>将本模组接管的建筑从原版 LDB 生产适配器排除。 Excludes a mod-handled machine item from the vanilla LDB production adapter.</summary>
    public IDisposable ExcludeVanillaProductionMachine(int machineItemId, ERecipeType? recipeType = null) =>
        Production.ExcludeVanillaMachine(Guid, machineItemId, recipeType);

    /// <summary>为单个点数注册属于当前模组的增产修饰器。 Registers a proliferator modifier owned by this mod for one level.</summary>
    public void ProliferatorModifier(string id, ProliferatorMetric metric, ProliferatorModifierKind kind, double value,
        int level, int priority = 0, Func<bool>? isEnabled = null) =>
        Proliferators.Register(id, Guid, metric, kind, value, level, priority, isEnabled);

    /// <summary>为一段点数注册属于当前模组的增产修饰器。 Registers a proliferator modifier owned by this mod for an inclusive level range.</summary>
    public void ProliferatorModifierRange(string id, ProliferatorMetric metric, ProliferatorModifierKind kind, double value,
        int minLevel, int maxLevel, int priority = 0, Func<bool>? isEnabled = null) =>
        Proliferators.RegisterRange(id, Guid, metric, kind, value, minLevel, maxLevel, priority, isEnabled);

    /// <summary>
    /// 注册单语言本地化文本。
    /// Registers a single-language localization entry.
    /// </summary>
    public void Text(string key, string language, string value)
    {
        Resources.Text(key, language, value);
    }

    /// <summary>
    /// 为当前模组登记一种语言的词条字典，返回实际登记数。
    /// Registers a dictionary for one language under this mod and returns the entry count.
    /// </summary>
    public int Text(string language, IReadOnlyDictionary<string, string> translations) =>
        Resources.Text(language, translations);

    /// <summary>
    /// 注册一个自定义分页并返回 TabSlot；<paramref name="titleKey"/> 走翻译表，<paramref name="iconIdOrAssetPath"/> 可为已注册图标 ID、虚拟资源路径（如 <c>Assets/...</c>）或图片文件路径，标题与图标参数反序时会按图标引用自动纠正。
    /// Registers a custom tab and returns its TabSlot using a localization key and either a registered icon ID, a virtual asset path such as <c>Assets/...</c>, or an image file path; swapped title and icon arguments are corrected when one side is an icon reference.
    /// </summary>
    public TabSlot AddTab(string id, string titleKey, string iconIdOrAssetPath, int order = 0)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Tab id cannot be empty.", nameof(id));
        }

        if (titleKey == null)
        {
            throw new ArgumentNullException(nameof(titleKey));
        }

        if (iconIdOrAssetPath == null)
        {
            throw new ArgumentNullException(nameof(iconIdOrAssetPath));
        }

        var normalizedId = id.Trim();
        var title = titleKey;
        var iconOrPath = string.IsNullOrWhiteSpace(iconIdOrAssetPath) ? string.Empty : iconIdOrAssetPath.Trim();
        if (IsIconReference(title) && !IsIconReference(iconOrPath))
        {
            (title, iconOrPath) = (iconOrPath, title);
        }

        var iconId = iconOrPath;
        if (!string.IsNullOrWhiteSpace(iconOrPath) && !DspCore.Icons.TryGet(iconOrPath, out _))
        {
            if (IsVirtualIconPath(iconOrPath))
            {
                iconId = Guid + ".icon.tab." + normalizedId;
                Icons.Register(new IconDescriptor(iconId, Guid, iconOrPath) { VirtualPath = iconOrPath });
            }
            else if (IsFileIconPath(iconOrPath))
            {
                iconId = Guid + ".icon.tab." + normalizedId;
                Resources.IconFromFile(iconId, iconOrPath);
            }
        }

        return Tabs.AddTab(normalizedId, Guid, title, iconId, order);
    }

    private static bool IsIconReference(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var text = value!;
        return DspCore.Icons.TryGet(text, out _) || IsVirtualIconPath(text) || IsFileIconPath(text);
    }

    private static bool IsVirtualIconPath(string value) =>
        value.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || VirtualIcons.TryGet(value, out _);

    private static bool IsFileIconPath(string value) =>
        value.IndexOf('/') >= 0 || value.IndexOf('\\') >= 0 || value.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 注册 Data 阶段回调。
    /// Registers a Data phase callback.
    /// </summary>
    public void Data(
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after = null,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        ProtoRegistration.Data(Guid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册 DataUpdates 阶段回调。
    /// Registers a DataUpdates phase callback.
    /// </summary>
    public void DataUpdates(
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after = null,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        ProtoRegistration.DataUpdates(Guid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册 DataFinalFixes 阶段回调。
    /// Registers a DataFinalFixes phase callback.
    /// </summary>
    public void DataFinalFixes(
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after = null,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        ProtoRegistration.DataFinalFixes(Guid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册 PostLoad 阶段回调，在模型挂载与全部 LDB 派生缓存重建完成后执行。
    /// Registers a PostLoad phase callback executed after model loading and derived LDB cache rebuilds complete.
    /// </summary>
    public void DataPostLoad(
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after = null,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        ProtoRegistration.DataPostLoad(Guid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册当前模组的设置页上下文。
    /// Registers an option page context for this mod.
    /// </summary>
    public OptionPage OptionsPage(string title, int order = 0, string? pageId = null)
    {
        var resolvedPageId = string.IsNullOrWhiteSpace(pageId) ? Guid + ".settings" : pageId!.Trim();
        return Options.Page(resolvedPageId, Guid, title, order);
    }

    /// <summary>
    /// 使用当前模组已声明的显示名称注册一个设置页，并返回绑定到模组独立 .cfg 文件的配置分区上下文。
    /// Registers an option page using the mod's declared display name and returns a section bound to the mod's own .cfg file.
    /// </summary>
    public OptionSection OptionsSection(string section, int pageOrder = 0, string? pageId = null)
    {
        return OptionsSection(section, ModDisplayNameRegistry.Resolve(Guid), pageOrder, pageId);
    }

    /// <summary>
    /// 注册一个设置页并返回直接可用的配置分区上下文；自动将该分区绑定到模组独立的 .cfg 文件。
    /// Registers an option page and returns a ready-to-use section bound to the mod's own .cfg file.
    /// </summary>
    public OptionSection OptionsSection(string section, string pageTitle, int pageOrder = 0, string? pageId = null)
    {
        if (Config != null)
        {
            Options.UseConfigFile(Guid, section, Config);
        }

        return OptionsPage(pageTitle, pageOrder, pageId).Section(section);
    }

    /// <summary>
    /// 注册快捷键。
    /// Registers a key binding.
    /// </summary>
    public void KeyBind(
        string id,
        string displayName,
        string defaultKey,
        Action callback,
        CoreKeyAction action = CoreKeyAction.Press,
        int conflictGroup = 0,
        bool canOverride = true,
        string? displayPageId = null)
    {
        KeyBinds.Register(id, Guid, displayName, defaultKey, callback, action, conflictGroup, canOverride, displayPageId);
    }

    /// <summary>
    /// 注册自动存档状态对象。
    /// Registers an automatic-schema save state object.
    /// </summary>
    public TState SaveAuto<TState>(
        int version = 1,
        Action<int, TState>? migrate = null,
        Action<TState>? intoOtherSave = null,
        CoreLoadOrder loadOrder = CoreLoadOrder.Postload)
        where TState : class, new()
    {
        return Saves.Auto(Guid, version, migrate, intoOtherSave, loadOrder);
    }

    /// <summary>
    /// 注册跨存档全局自动存档状态对象。
    /// Registers a cross-save global automatic-schema state object.
    /// </summary>
    public TState GlobalSaveAuto<TState>(
        int version = 1,
        Action<int, TState>? migrate = null,
        Action<TState>? initialize = null)
        where TState : class, new()
    {
        return Saves.GlobalAuto(Guid, version, migrate, initialize);
    }

    /// <summary>
    /// 注册委托式存档处理器。
    /// Registers a delegate-based save handler.
    /// </summary>
    public void Save(
        Action<BinaryWriter> export,
        Action<BinaryReader> import,
        Action intoOtherSave,
        CoreLoadOrder loadOrder = CoreLoadOrder.Postload)
    {
        Saves.Register(Guid, export, import, intoOtherSave, loadOrder);
    }

    /// <summary>
    /// 注册委托式存档处理器，并可选接入旧版 .moddsv 侧车回退导入。
    /// Registers a delegate-based save handler with optional legacy .moddsv sidecar fallback import.
    /// </summary>
    public void Save(
        Action<BinaryWriter> export,
        Action<BinaryReader> import,
        Action intoOtherSave,
        CoreLoadOrder loadOrder,
        DspModSaveImport? legacyDspModSaveImport)
    {
        Saves.Register(Guid, export, import, intoOtherSave, loadOrder, legacyDspModSaveImport);
    }

    /// <summary>
    /// 注册实现 ICoreSaveHandler 的存档处理器，并可选接入旧版 .moddsv 侧车回退导入。
    /// Registers an ICoreSaveHandler with optional legacy .moddsv sidecar fallback import.
    /// </summary>
    public void Save(
        ICoreSaveHandler handler,
        CoreLoadOrder loadOrder = CoreLoadOrder.Postload,
        DspModSaveImport? legacyDspModSaveImport = null)
    {
        Saves.Register(Guid, handler, loadOrder, legacyDspModSaveImport);
    }

    /// <summary>
    /// 注册自定义实体组件。
    /// Registers a custom entity component.
    /// </summary>
    public void Component<TComponent>(
        string componentId,
        int? itemId = null,
        int? modelIndex = null,
        Func<PrefabDesc, bool>? predicate = null)
        where TComponent : CoreFactoryComponent, new()
    {
        Components.Register<TComponent>(componentId, Guid, itemId, modelIndex, predicate);
    }

    /// <summary>
    /// 按物品稳定字符串键注册自定义实体组件（无需硬编码整数 ID）。
    /// Registers a custom entity component matched by an item's stable string key without hardcoded integer IDs.
    /// </summary>
    public void ComponentForItem<TComponent>(string componentId, string itemKeyOrQualifiedKey)
        where TComponent : CoreFactoryComponent, new()
    {
        ProtoBuilderResolutionRuntime.Defer(() =>
        {
            if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, Guid, itemKeyOrQualifiedKey, out var itemId))
            {
                Components.Register<TComponent>(componentId, Guid, itemId: itemId);
            }
            else
            {
                DspCore.Logger?.LogWarning($"Component {componentId} could not resolve target item '{itemKeyOrQualifiedKey}'.");
            }
        });
    }

    /// <summary>
    /// 注册自定义星球系统。
    /// Registers a custom planet system.
    /// </summary>
    public void PlanetSystem<TSystem>(string systemId)
        where TSystem : CorePlanetSystem, new()
    {
        PlanetSystems.Register<TSystem>(systemId, Guid);
    }

    /// <summary>
    /// 注册自定义恒星系统。
    /// Registers a custom star system.
    /// </summary>
    public void StarSystem<TSystem>(string systemId)
        where TSystem : CoreStarSystem, new()
    {
        GalaxySystems.RegisterStar<TSystem>(systemId, Guid);
    }

    /// <summary>
    /// 注册自定义银河系统。
    /// Registers a custom galaxy system.
    /// </summary>
    public void GalaxySystem<TSystem>(string systemId)
        where TSystem : CoreGalaxySystem, new()
    {
        GalaxySystems.RegisterGalaxy<TSystem>(systemId, Guid);
    }

    /// <summary>
    /// 注册整数负载蓝图参数块。
    /// Registers an integer-payload blueprint parameter block.
    /// </summary>
    public void Blueprint(
        string blockId,
        Func<PlanetFactory, int, int[]?> copy,
        Action<PlanetFactory, int, int[]> paste,
        Func<PlanetFactory, int, int[], bool>? canPaste = null,
        Action<PlanetFactory, int, int[]>? applyPrebuild = null)
    {
        Blueprints.Register(blockId, Guid, copy, paste, canPaste, applyPrebuild);
    }

    /// <summary>
    /// 注册条件补丁。
    /// Registers a conditional patch.
    /// </summary>
    public void Patch(
        string id,
        Action apply,
        string description,
        Func<bool>? isEnabled = null,
        Func<string>? getDisabledReason = null)
    {
        Patches.Register(id, Guid, apply, description, isEnabled, getDisabledReason);
    }

    /// <summary>
    /// 注册依赖其他插件的条件补丁。
    /// Registers a conditional patch gated on another plugin.
    /// </summary>
    public void PatchForPlugin(
        string id,
        string requiredPluginGuid,
        Action apply,
        string description,
        string? minimumPluginVersion = null,
        Func<bool>? isEnabled = null,
        Func<string>? getDisabledReason = null)
    {
        Patches.RegisterForPlugin(id, Guid, requiredPluginGuid, apply, description, minimumPluginVersion, isEnabled, getDisabledReason);
    }

    /// <summary>
    /// 声明该模组应阻断银河系/排行榜竞争性上传（保持本地和平台成就可用）。
    /// Declares that this mod should block competitive Milky Way / leaderboard uploads while keeping local and platform achievements available.
    /// </summary>
    public void BlockCompetitiveUpload(bool block = true)
    {
        Achievements.BlockCompetitiveUpload(Guid, block);
    }

    /// <summary>
    /// 发布跨模组服务实例。
    /// Publishes a cross-mod service instance.
    /// </summary>
    public void PublishService<TService>(TService service, string? serviceId = null)
        where TService : class
    {
        Interop.PublishService(Guid, service, serviceId);
    }

    /// <summary>
    /// 注册带参数和返回值的跨模组命名命令。
    /// Registers a cross-mod named command with argument and return value.
    /// </summary>
    public void RegisterCommand<TArg, TResult>(string commandId, Func<TArg, TResult> handler, string? description = null)
    {
        Interop.RegisterCommand(commandId, Guid, handler, description);
    }

    /// <summary>
    /// 注册带参数无返回值的跨模组命名命令。
    /// Registers a cross-mod named command with an argument.
    /// </summary>
    public void RegisterCommand<TArg>(string commandId, Action<TArg> handler, string? description = null)
    {
        Interop.RegisterCommand(commandId, Guid, handler, description);
    }

    /// <summary>
    /// 注册无参数跨模组命名命令。
    /// Registers a parameterless cross-mod named command.
    /// </summary>
    public void RegisterCommand(string commandId, Action handler, string? description = null)
    {
        Interop.RegisterCommand(commandId, Guid, handler, description);
    }

    /// <summary>
    /// 订阅带负载的跨模组事件主题。
    /// Subscribes to a cross-mod event topic with payload.
    /// </summary>
    public IDisposable Subscribe<TPayload>(string topic, Action<TPayload> handler)
    {
        return Interop.Subscribe(topic, Guid, handler);
    }

    /// <summary>
    /// 订阅无负载的跨模组事件主题。
    /// Subscribes to a payloadless cross-mod event topic.
    /// </summary>
    public IDisposable Subscribe(string topic, Action handler)
    {
        return Interop.Subscribe(topic, Guid, handler);
    }

    /// <summary>
    /// 注册联机数据包。
    /// Registers a multiplayer packet handler.
    /// </summary>
    public void RegisterPacket(string packetId, Action<byte[]> handler)
    {
        Multiplayer.RegisterPacket(packetId, Guid, handler);
    }

    /// <summary>
    /// 注册带发送方上下文的联机数据包处理器。
    /// Registers a sender-aware multiplayer packet handler.
    /// </summary>
    public void RegisterPacket(string packetId, Action<byte[], MultiplayerPacketContext> handler)
    {
        Multiplayer.RegisterPacket(packetId, Guid, handler);
    }

    /// <summary>
    /// 注册联机主机转发包。
    /// Registers a multiplayer host relay handler.
    /// </summary>
    public void RegisterHostRelay(string packetId, Action<byte[]> handleOnHost)
    {
        Multiplayer.RegisterHostRelay(packetId, Guid, handleOnHost);
    }

    /// <summary>
    /// 注册带发送方上下文的联机主机转发包处理器。
    /// Registers a sender-aware multiplayer host relay handler.
    /// </summary>
    public void RegisterHostRelay(string packetId, Action<byte[], MultiplayerPacketContext> handleOnHost)
    {
        Multiplayer.RegisterHostRelay(packetId, Guid, handleOnHost);
    }

    /// <summary>
    /// 注册双向联机状态变更同步（主机通过后自动转发给其余客户端）。
    /// Registers bidirectional multiplayer state-change sync (automatically relayed by the host to other clients when accepted).
    /// </summary>
    public void RegisterStateChange(string packetId, Func<BinaryReader, bool> apply)
    {
        Multiplayer.RegisterStateChange(packetId, Guid, apply);
    }

    /// <summary>
    /// 注册无条件转发的双向联机状态变更同步。
    /// Registers bidirectional multiplayer state-change sync that always relays host-applied changes to other clients.
    /// </summary>
    public void RegisterStateChange(string packetId, Action<BinaryReader> apply)
    {
        Multiplayer.RegisterStateChange(packetId, Guid, apply);
    }

    /// <summary>
    /// 注册联机星球数据同步请求。
    /// Registers a multiplayer planet data sync request.
    /// </summary>
    public void RegisterPlanetData(string requestId, Func<int, byte[]> exportPlanetData, Action<int, byte[]> importPlanetData)
    {
        Multiplayer.RegisterPlanetData(requestId, Guid, exportPlanetData, importPlanetData);
    }

    /// <summary>
    /// 注册联机星球数据同步请求，并可选在客户端加载星球时自动请求。
    /// Registers a multiplayer planet data sync request with optional automatic requests on client planet load.
    /// </summary>
    public void RegisterPlanetData(string requestId, Func<int, byte[]> exportPlanetData, Action<int, byte[]> importPlanetData, bool autoSyncOnPlanetLoad)
    {
        Multiplayer.RegisterPlanetData(requestId, Guid, exportPlanetData, importPlanetData, autoSyncOnPlanetLoad);
    }

    /// <summary>
    /// 注册低代码主机权威自动快照同步通道。
    /// Registers a low-code host-authoritative snapshot sync channel owned by this mod.
    /// </summary>
    public AutoSyncChannel RegisterAutoSync(
        string id,
        Action<BinaryWriter> writeSnapshot,
        Action<BinaryReader> readSnapshot,
        float minIntervalSeconds = 1.0f,
        bool registerJoinSync = true)
    {
        return Multiplayer.RegisterAutoSync(id, Guid, writeSnapshot, readSnapshot, minIntervalSeconds, registerJoinSync);
    }

    /// <summary>
    /// 直接复用本模组存档处理器注册低代码自动联机同步通道。
    /// Registers a low-code auto-sync channel directly from an existing save handler.
    /// </summary>
    public AutoSyncChannel RegisterAutoSync(
        ICoreSaveHandler saveHandler,
        float minIntervalSeconds = 1.0f,
        string id = "save",
        bool registerJoinSync = true)
    {
        return Multiplayer.RegisterAutoSync(Guid, saveHandler, minIntervalSeconds, id, registerJoinSync);
    }

    /// <summary>
    /// 创建并注册一个属于本模组的主机权威托管同步值。
    /// Creates and registers a host-authoritative synced value owned by this mod.
    /// </summary>
    public SyncedValue<T> SyncValue<T>(string id, T defaultValue, float minIntervalSeconds = 0.25f)
    {
        return Multiplayer.SyncValue(id, Guid, defaultValue, minIntervalSeconds);
    }

    /// <summary>
    /// 使用自定义序列化器创建属于本模组的主机权威托管同步值。
    /// Creates and registers a host-authoritative synced value owned by this mod with custom binary codecs.
    /// </summary>
    public SyncedValue<T> SyncValue<T>(
        string id,
        T defaultValue,
        Action<BinaryWriter, T> write,
        Func<BinaryReader, T> read,
        float minIntervalSeconds = 0.25f)
    {
        return Multiplayer.SyncValue(id, Guid, defaultValue, write, read, minIntervalSeconds);
    }

    /// <summary>
    /// 注册属于本模组的无参数主机权威操作命令。
    /// Registers a parameterless host-authoritative command owned by this mod.
    /// </summary>
    public HostCommand RegisterHostCommand(string id, Action<ushort> executeOnHost, AutoSyncChannel? dirtyChannel = null)
    {
        return Multiplayer.RegisterHostCommand(id, Guid, executeOnHost, dirtyChannel);
    }

    /// <summary>
    /// 注册属于本模组的带参数主机权威操作命令。
    /// Registers a typed host-authoritative command owned by this mod.
    /// </summary>
    public HostCommand<TArg> RegisterHostCommand<TArg>(string id, Action<TArg, ushort> executeOnHost, AutoSyncChannel? dirtyChannel = null)
    {
        return Multiplayer.RegisterHostCommand(id, Guid, executeOnHost, dirtyChannel);
    }

    /// <summary>
    /// 使用自定义序列化器注册属于本模组的带参数主机权威操作命令。
    /// Registers a typed host-authoritative command owned by this mod with custom binary codecs.
    /// </summary>
    public HostCommand<TArg> RegisterHostCommand<TArg>(
        string id,
        Action<BinaryWriter, TArg> write,
        Func<BinaryReader, TArg> read,
        Action<TArg, ushort> executeOnHost,
        AutoSyncChannel? dirtyChannel = null)
    {
        return Multiplayer.RegisterHostCommand(id, Guid, write, read, executeOnHost, dirtyChannel);
    }

    /// <summary>
    /// 注册一个属于本模组的自定义矿脉并返回分配的矿脉 ID（15..63）。
    /// Registers a custom vein owned by this mod and returns its allocated vein ID (15..63).
    /// </summary>
    public int AddVein(
        string id,
        string name,
        string description,
        int miningItemId,
        UnityEngine.Color32 color,
        string iconPath = "",
        string iconTag = "",
        int? preferredVeinId = null,
        int miningTime = 60,
        int miningEffect = 1,
        int modelIndex = 1,
        bool showInSandbox = true,
        Action<VeinProto>? configure = null,
        int? fixedVeinId = null)
    {
        return Veins.AddVein(id, Guid, name, description, miningItemId, color, iconPath, iconTag,
            preferredVeinId, miningTime, miningEffect, modelIndex, showInSandbox, configure, fixedVeinId);
    }

    /// <summary>
    /// 注册针对指定星球主题 ID 的矿脉分布或环境参数修改回调。
    /// Registers a modifier callback targeting a specific planet theme ID.
    /// </summary>
    public void ModifyPlanetTheme(int themeId, Action<ThemeProto> modifier, int priority = 0)
    {
        PlanetThemes.ModifyTheme(themeId, Guid, modifier, priority);
    }

    /// <summary>
    /// 注册作用于所有星球主题的矿脉分布或环境参数修改回调。
    /// Registers a modifier callback applied to all planet themes.
    /// </summary>
    public void ModifyAllPlanetThemes(Action<ThemeProto> modifier, int priority = 0)
    {
        PlanetThemes.ModifyAllThemes(Guid, modifier, priority);
    }

    /// <summary>
    /// 注册一个属于本模组的自定义弹药类型（EAmmoType）。
    /// Registers a custom ammo type (EAmmoType) owned by this mod.
    /// </summary>
    public void RegisterAmmoType(string id, string displayName, IReadOnlyCollection<int>? itemIds = null, int? customEnumValue = null)
    {
        GameEnums.RegisterAmmoType(id, Guid, displayName, itemIds, customEnumValue);
    }

    internal static ModContext FromPlugin(BaseUnityPlugin plugin, ModKind kind, string? assetsSubdir, string[] exclusiveDomains)
    {
        if (plugin == null)
        {
            throw new ArgumentNullException(nameof(plugin));
        }

        var guid = plugin.Info?.Metadata?.GUID;
        if (string.IsNullOrWhiteSpace(guid))
        {
            throw new ArgumentException("Plugin metadata GUID is required.", nameof(plugin));
        }

        var pluginDirectory = !string.IsNullOrWhiteSpace(plugin.Info?.Location)
            ? Path.GetDirectoryName(plugin.Info!.Location) ?? string.Empty
            : string.Empty;
        var rootPath = string.IsNullOrWhiteSpace(assetsSubdir)
            ? pluginDirectory
            : string.IsNullOrWhiteSpace(pluginDirectory)
                ? assetsSubdir!
                : Path.Combine(pluginDirectory, assetsSubdir!);
        return new ModContext(guid!, kind, rootPath, plugin.GetType().Assembly, plugin.Config, exclusiveDomains);
    }
}
