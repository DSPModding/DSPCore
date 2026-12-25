using System;
using System.Collections.Generic;

namespace DSPCore;

public class Proto
{
    public int ID { get; set; }

    public string Name = string.Empty;
    public string name = string.Empty;
    public string sid = string.Empty;

    private string? explicitSid;
    public string SID { get => explicitSid ?? Name; set => explicitSid = value; }
}

public enum EItemType
{
    Unknown = 0,
    Material = 2,
    Logistics = 5,
    Production = 6,
    Defense = 9
}

public enum ERecipeType
{
    None = 0,
    Smelt = 1,
    Chemical = 2,
    Refine = 3,
    Assemble = 4,
    Particle = 5,
    Exchange = 6,
    PhotonStore = 7,
    Fractionate = 8,
    Research = 15,
}

#pragma warning disable CS0649
public sealed class ItemProto : Proto
{
    public int index { get; set; }
    public static int InitPowerFacilityIndicesCalls;
    public static int InitProductionMaskCalls;
    public static bool ThrowOnInitFighterIndices;
    public static bool ThrowOnNullPrefabDescInCacheSteps;

    public EItemType Type { get; set; }
    public EAmmoType AmmoType { get; set; }
    public int StackSize;
    public int FuelType, SubID;
    public bool isAmmo, isBomb, isFighter;
    public long HeatValue;
    public RecipeProto? maincraft;
    public int ModelIndex;
    public int ModelCount, BuildIndex, BuildMode;
    public bool IsEntity, CanBuild;
    public int GridIndex;
    public int UnlockKey;
    public int PreTechOverride;
    public bool Productive;
    public int[] DescFields = Array.Empty<int>();
    public int[] Upgrades = Array.Empty<int>();
    public string Description = string.Empty;
    public string MiningFrom = string.Empty;
    public string ProduceFrom = string.Empty;
    public string IconPath = string.Empty;
    public string IconTag = string.Empty;
    public PrefabDesc? prefabDesc;
    public int consumptionMask;
    public int productionMask;
    public int PreloadIndex = -1;
    public int PreloadCalls;
    private UnityEngine.Sprite? _iconSprite;

    public UnityEngine.Sprite? IconSprite => _iconSprite;
    public UnityEngine.Sprite? iconSprite => _iconSprite;

    public void Preload(int index)
    {
        PreloadIndex = index;
        PreloadCalls++;
    }

    public static void InitFuelNeeds() { }

    public static void InitTurretNeeds() { }

    public static void InitFluids() { }

    public static void InitTurrets() { }

    public static void InitEnemyDropTables() { }

    public static void InitConstructableItems() { }

    public static void InitItemIds() { }

    public static void InitItemIndices() { }

    public static void InitMechaMaterials() { }

    public static void InitFighterIndices()
    {
        if (ThrowOnInitFighterIndices)
        {
            throw new InvalidOperationException("fighter indices failed");
        }

        ThrowIfAnyPrefabDescIsNull();
    }

    public static void InitPowerFacilityIndices()
    {
        ThrowIfAnyPrefabDescIsNull();
        InitPowerFacilityIndicesCalls++;
    }

    public static void InitProductionMask()
    {
        foreach (var recipe in LDB.recipes.dataArray)
        {
            if (recipe.Type == ERecipeType.None)
            {
                continue;
            }

            int mask = (int)recipe.Type <= 5 ? 1 : recipe.Type == ERecipeType.Fractionate ? 8 : recipe.Type == ERecipeType.Research ? 2 : 0;
            foreach (var itemId in recipe.Items)
            {
                var item = LDB.items.Select(itemId);
                if (item != null)
                {
                    item.consumptionMask |= mask;
                }
            }

            foreach (var itemId in recipe.Results)
            {
                var item = LDB.items.Select(itemId);
                if (item != null)
                {
                    item.productionMask |= mask;
                }
            }
        }

        foreach (var vein in LDB.veins.dataArray)
        {
            if (vein == null || vein.MiningItem <= 0) continue;
            var item = LDB.items.Select(vein.MiningItem);
            if (item != null) item.productionMask |= 4;
        }

        foreach (var theme in LDB.themes.dataArray)
        {
            if (theme == null) continue;
            if (theme.WaterItemId > 0)
            {
                var water = LDB.items.Select(theme.WaterItemId);
                if (water != null) water.productionMask |= 4;
            }
            if (theme.PlanetType != EPlanetType.Gas) continue;
            foreach (var gasItemId in theme.GasItems)
            {
                var gas = LDB.items.Select(gasItemId);
                if (gas != null) gas.productionMask |= 128;
            }
        }

        foreach (var matrixItemId in LabComponent.matrixIds)
        {
            var matrix = LDB.items.Select(matrixItemId);
            if (matrix != null) matrix.consumptionMask |= 2;
        }

        ThrowIfAnyPrefabDescIsNull();
        InitProductionMaskCalls++;
    }

    private static void ThrowIfAnyPrefabDescIsNull()
    {
        if (!ThrowOnNullPrefabDescInCacheSteps)
        {
            return;
        }

        foreach (var item in LDB.items.dataArray)
        {
            if (item == null || item.prefabDesc == null)
            {
                throw new InvalidOperationException("null prefabDesc was not filtered");
            }
        }
    }
}

public sealed class RecipeProto : Proto
{
    public TechProto? preTech;
    public static Dictionary<int, RecipeExecuteData> recipeExecuteData = new();
    public static int InitRecipeItemsCalls;
    public static int InitFractionatorNeedsCalls;

    public ERecipeType Type { get; set; }
    public bool Handcraft;
    public bool hasIcon;
    public bool Explicit;
    public bool NonProductive;
    public int GridIndex;
    public string Description = string.Empty;
    public string IconPath = string.Empty;
    public string IconTag = string.Empty;
    private UnityEngine.Sprite? _iconSprite;
    public int[] Items = Array.Empty<int>();
    public int[] ItemCounts = Array.Empty<int>();
    public int[] Results = Array.Empty<int>();
    public int[] ResultCounts = Array.Empty<int>();
    public int TimeSpend;
    public bool productive;
    public int PreloadIndex = -1;
    public int PreloadCalls;

    public UnityEngine.Sprite? IconSprite => _iconSprite;
    public UnityEngine.Sprite? iconSprite => _iconSprite;

    public void Preload(int index)
    {
        PreloadIndex = index;
        PreloadCalls++;
    }

    public static Dictionary<int, RecipeExecuteData>? InitialExecutionTable;
    public static void InitRecipeItems()
    {
        InitRecipeItemsCalls++;
        recipeExecuteData = new();
        foreach (var recipe in LDB.recipes.dataArray)
            recipeExecuteData.Add(recipe.ID, new RecipeExecuteData(recipe.Items, recipe.ItemCounts, recipe.Results,
                recipe.ResultCounts, recipe.TimeSpend * 10000, recipe.TimeSpend * 100000, recipe.productive));
        InitialExecutionTable = recipeExecuteData;
    }

    public static void InitFractionatorNeeds()
    {
        InitFractionatorNeedsCalls++;
    }
}

public sealed class FleetProto : Proto
{
    public PrefabDesc? prefabDesc;
}

public sealed class ModelProto : Proto
{
    public const int MAX_ARRAY_SIZE = 2048;
    public UnityEngine.Sprite? iconSprite;
    public void OverrideIconSprite(UnityEngine.Sprite sprite) => iconSprite = sprite;
    public string PrefabPath = string.Empty;
    public static int InitMaxModelIndexCalls;
    public static int InitModelIndicesCalls;
    public static int InitModelOrdersCalls;

    public int customValue;
    public PrefabDesc? prefabDesc;
    public int PreloadCalls;
    private string _colliderPath = string.Empty;
    private string _ruinPath = string.Empty;
    private string _wreckagePath = string.Empty;
    public void Preload()
    {
        PreloadCalls++;
        if (VirtualIconRegistry.TryResolveAsset(PrefabPath, typeof(UnityEngine.GameObject), out _)) prefabDesc = new PrefabDesc { modelIndex = ID };
    }

    public static void InitMaxModelIndex()
    {
        InitMaxModelIndexCalls++;
    }

    public static void InitModelIndices()
    {
        InitModelIndicesCalls++;
    }

    public static void InitModelOrders()
    {
        InitModelOrdersCalls++;
    }
}

public sealed class TechProto : Proto
{
    public void RefreshTranslation() => name = Name;
    public bool Published;
    public bool IsLabTech;
    public bool IsHiddenTech;
    public bool PreTechsMax;
    public int page => ID >= 2000 ? 1 : 0;
    public TechProto[] preTechArray = [];
    public TechProto[] postTechArray = [];
    public RecipeProto[] unlockRecipeArray = [];
    public int[] unlockNeedItemArray = [];

    private void RescurCalcUnlockNeedItems(TechProto tech, int[] visited, int[] totals)
    {
        if (visited[tech.ID] != 0) return;
        visited[tech.ID] = 1;
        foreach (int id in tech.PreTechs)
            if (LDB.techs.Select(id) is { } parent) RescurCalcUnlockNeedItems(parent, visited, totals);
        foreach (int id in tech.PreTechsImplicit)
            if (LDB.techs.Select(id) is { } parent) RescurCalcUnlockNeedItems(parent, visited, totals);
        foreach (int id in tech.Items) totals[id]++;
        if (tech == this) unlockNeedItemArray = Array.FindAll(totals, count => count > 0);
    }
    public long HashNeeded;
    public UnityEngine.Vector2 Position;
    public string Desc = string.Empty;
    public string Conclusion = string.Empty;
    public string IconPath = string.Empty;
    public string IconTag = string.Empty;
    public int[] PreTechs = Array.Empty<int>();
    public int[] PreTechsImplicit = Array.Empty<int>();
    public int[] PreItem = Array.Empty<int>();
    public int[] Items = Array.Empty<int>();
    public int[] ItemPoints = Array.Empty<int>();
    public int[] UnlockRecipes = Array.Empty<int>();
    public int[] UnlockFunctions = Array.Empty<int>();
    public double[] UnlockValues = Array.Empty<double>();
    public int[] AddItems = Array.Empty<int>();
    public int[] AddItemCounts = Array.Empty<int>();
    public int[] PropertyOverrideItems = Array.Empty<int>();
    public int[] PropertyItemCounts = Array.Empty<int>();
    public static int[] matrixIds = LabComponent.matrixIds;
    public int Level;
    public long GetHashNeeded(int level) => HashNeeded;
    public IDCNT[] PropertyOverrideItemArray = [];
    public int PreloadCalls;
    public int Preload2Calls;
    private UnityEngine.Sprite? _iconSprite;

    public UnityEngine.Sprite? IconSprite => _iconSprite;

    public void Preload()
    {
        PreloadCalls++;
    }

    public void Preload2()
    {
        Preload2Calls++;
    }
}

public sealed class TutorialProto : Proto
{
    public string LayoutFileName = "", DeterminatorName = "";
    public long[] DeterminatorParams = [];
    public int PreloadCalls;
    private UnityEngine.Sprite? _iconSprite;

    public UnityEngine.Sprite? IconSprite => _iconSprite;

    public void Preload()
    {
        PreloadCalls++;
    }
}

public sealed class SignalProto : Proto
{
    public int GridIndex;
    public string IconPath = "", IconTag = "";
    public int PreloadCalls;
    private UnityEngine.Sprite? _iconSprite;

    public UnityEngine.Sprite? IconSprite => _iconSprite;
    public UnityEngine.Sprite? iconSprite => _iconSprite;

    public void Preload()
    {
        PreloadCalls++;
    }
}
#pragma warning restore CS0649

public sealed class RecipeExecuteData
{
    public RecipeExecuteData(
        int[] items,
        int[] itemCounts,
        int[] results,
        int[] resultCounts,
        int timeSpendTicks,
        int timeSpendScaled,
        bool productive)
    {
        Items = items;
        ItemCounts = itemCounts;
        Results = results;
        ResultCounts = resultCounts;
        TimeSpendTicks = timeSpendTicks;
        TimeSpendScaled = timeSpendScaled;
        Productive = productive;
    }

    public int[] Items { get; }

    public int[] ItemCounts { get; }

    public int[] Results { get; }

    public int[] ResultCounts { get; }

    public int TimeSpendTicks { get; }

    public int TimeSpendScaled { get; }

    public bool Productive { get; }
}

public static class SignalProtoSet
{
    public static int InitSignalKeyIdPairsCalls;

    public static void InitSignalKeyIdPairs()
    {
        InitSignalKeyIdPairsCalls++;
    }
}

public sealed class PrefabDesc
{
    public Dictionary<string, object>? customData;
    public UnityEngine.Material[]? materials;
    public UnityEngine.Material[][]? lodMaterials, lodBlueprintMaterials;
    public UnityEngine.GameObject? prefab;
    public UnityEngine.Mesh? mesh;
    public UnityEngine.Mesh[]? lodMeshes;
    public VertaBuffer[]? lodVertas;
    public VertaBuffer? starmapVerta;
    public UnityEngine.Material? starmapMaterial;
    public static PrefabDesc none = new();
    public bool isAssembler, isLab, isFractionator, isPowerExchanger;
    public ERecipeType assemblerRecipeType;
    public int assemblerSpeed, labAssembleSpeed, emptyId, fullId, powerProductId;
    public long workEnergyPerTick, idleEnergyPerTick, exchangeEnergyPerTick, maxExcEnergy, powerProductHeat, genEnergyPerTick;
    public bool isBattleBase, isStorage, isSplitter, isStation, isMonitor, isBelt, isMarker, gammaRayReceiver;
    public int storageCol, storageRow, stationMaxItemKinds, combatModuleFleetProtoId;
    public object[]? fleetPorts;

    public int modelIndex;
    public int customValue;
    public int[]? portIds;
}

public struct SignData
{
    public uint signType;
}

public struct EntityData
{
    public int powerGenId;
    public int beltId;
    public int id;
    public int protoId;
    public int modelIndex;
    public int labId;
}

public struct PrebuildData
{
    public int id;
    public int protoId;
    public int modelIndex;
    public int recipeId;
    public int filterId;
    public int[] parameters;
    public int paramCount;
}

public sealed class PlanetData
{
    public VectorLF3 uPosition;
    public UnityEngine.Quaternion runtimeRotation;
    public StarData star = null!;
    public int id;
    public PlanetFactory? factory;
    public string name = string.Empty;
    public string displayName => name;
    public int factoryIndex;
}

public sealed class StarData
{
    public VectorLF3 uPosition;
    public int index;
    public EStarType type;
    public int id;
    public string displayName = string.Empty;
    public PlanetData[] planets = Array.Empty<PlanetData>();
    public int planetCount;
}

public sealed class GalaxyData
{
    public int starCount => stars?.Length ?? 0;
    public PlanetData? PlanetById(int id) => GameMain.localPlanet?.id == id ? GameMain.localPlanet : null;
    public StarData[]? stars;
}

public delegate int PlanetFactoryInsertIntoHandler(PlanetFactory factory, int entityId, int offset, int itemId, byte itemCount, byte itemInc, out byte remainInc);

public sealed class ThreadManager { }
public enum EGameLogicTask { Construction = 1400, Facility = 1601, Enemy = 1651, Research = 1700, Transport = 1751, Output = 1800, Inserter = 2000 }
public sealed class GameLogic
{
    public GameLogic threadController => this;
    public GameLogic threadManager => this;
    public int enabledWorkerThreadCount = 2;
    public void LogicFrame() { }
}

public sealed class PlanetFactory
{
    public void Free() { }
    public PowerSystem powerSystem = null!;
    public FactorySystem? factorySystem;
    public static PrefabDesc[]? PrefabDescByModelIndex;
    public static PlanetFactoryInsertIntoHandler? InsertIntoHandler;
    public static int InitPrefabDescArrayCalls;

    public int index { get; set; } = -1;
    public PlanetData? planet;
    public FactoryStorage? factoryStorage;

    public EntityData[] entityPool = Array.Empty<EntityData>();
    public SignData[] entitySignPool = Array.Empty<SignData>();
    public PrebuildData[] prebuildPool = Array.Empty<PrebuildData>();

    public static void InitPrefabDescArray()
    {
        InitPrefabDescArrayCalls++;
        var maxModelIndex = 0;
        foreach (var model in LDB.models.dataArray)
        {
            if (model?.prefabDesc != null && model.ID > maxModelIndex)
            {
                maxModelIndex = model.ID;
            }
        }

        PrefabDescByModelIndex = new PrefabDesc[maxModelIndex + 1];
        foreach (var model in LDB.models.dataArray)
        {
            if (model?.prefabDesc != null && model.ID >= 0 && model.ID < PrefabDescByModelIndex.Length)
            {
                PrefabDescByModelIndex[model.ID] = model.prefabDesc;
            }
        }
    }

    public void UpgradeEntityWithComponents(int entityId, ItemProto newProto) { }

    public void CreateEntityLogicComponents(int entityId, PrefabDesc desc, int prebuildId)
    {
    }

    public void RemoveEntityWithComponents(int id)
    {
    }

    public int InsertInto(int entityId, int offset, int itemId, byte itemCount, byte itemInc, out byte remainInc)
    {
        if (InsertIntoHandler != null) return InsertIntoHandler(this, entityId, offset, itemId, itemCount, itemInc, out remainInc);
        remainInc = itemInc;
        return 0;
    }
}

public enum BuildingType { None, Belt, Inserter, Assembler, Splitter, Monitor, BattleBase, Station, Miner, Storage, Marker, Receiver, Other }

public struct BuildingParameters
{
    public int itemId;
    public string? CopiedTipText() => null;
    public string? PastedTipText() => null;
    public BuildingType type;
    public int recipeId;
    public static void SimpleParamFromParamsArray(BuildingType type, int[] _parameters, ref int recipeId, ref int filterId, ref int mode0, ref int mode1) { }
    public int[] parameters;
    public ERecipeType recipeType;

    public bool CopyFromFactoryObject(int objectId, PlanetFactory factory)
    {
        return true;
    }

    public bool CopyFromBuildPreview(object preview)
    {
        return true;
    }

    public void FromParamsArray(int[] _parameters)
    {
        parameters = _parameters;
    }

    public int[] ToParamsArray(out int _paramCount)
    {
        _paramCount = parameters?.Length ?? 0;
        return parameters ?? Array.Empty<int>();
    }

    public bool CanPasteToFactoryObject(int objectId, PlanetFactory factory)
    {
        return true;
    }

    public void PasteToFactoryObject(int objectId, PlanetFactory factory)
    {
    }

    public void ApplyPrebuildParametersToEntity(int entityId, PlanetFactory factory)
    {
    }
}

public class ProtoSet<T>
    where T : Proto
{
    public T[] dataArray = Array.Empty<T>();

    public virtual void OnAfterDeserialize() { }

    public T? Select(int id)
    {
        foreach (var item in dataArray)
        {
            if (item != null && item.ID == id)
            {
                return item;
            }
        }

        return null;
    }
}

public sealed class ModelProtoSet : ProtoSet<ModelProto>
{
    public ModelProto[] modelArray = Array.Empty<ModelProto>();

    public override void OnAfterDeserialize()
    {
        var maxId = 0;
        foreach (var model in dataArray)
        {
            if (model != null && model.ID > maxId)
            {
                maxId = model.ID;
            }
        }

        modelArray = new ModelProto[maxId + 1];
        foreach (var model in dataArray)
        {
            if (model != null && model.ID >= 0 && model.ID < modelArray.Length)
            {
                modelArray[model.ID] = model;
            }
        }
    }
}

public static class LDB
{
    public static ProtoSet<FleetProto> fleets { get; } = new();
    public static ProtoSet<ItemProto> items { get; } = new();

    public static ProtoSet<RecipeProto> recipes { get; } = new();

    public static ModelProtoSet models { get; } = new();

    public static ProtoSet<TechProto> techs { get; set; } = new();

    public static ProtoSet<TutorialProto> tutorial { get; } = new();

    public static ProtoSet<SignalProto> signals { get; } = new();
    public static ProtoSet<VeinProto> veins { get; } = new();
    public static ProtoSet<ThemeProto> themes { get; } = new();
}

public enum EVeinType : byte
{
    None = 0,
    Iron = 1,
    Copper = 2,
    Silicium = 3,
    Titanium = 4,
    Stone = 5,
    Coal = 6,
    Oil = 7,
    Fireice = 8,
    Diamond = 9,
    Fractal = 10,
    Crysrub = 11,
    Grat = 12,
    Bamboo = 13,
    Mag = 14,
    Max = 15
}

public enum EAmmoType : byte
{
    None = 0,
    Bullet = 1,
    Laser = 2,
    Cannon = 3,
    Plasma = 4,
    Missile = 5,
    EMCapsule = 6
}

public enum EPlanetType
{
    None = 0,
    Vocano = 1,
    Ocean = 2,
    Desert = 3,
    Ice = 4,
    Gas = 5
}

public struct VeinData
{
    public int id;
    public EVeinType type;
    public short modelIndex;
}

public sealed class VeinProto : Proto
{
    public void Preload() => RefreshTranslation();
    public void RefreshTranslation() => name = Name;
    public string Description = string.Empty;
    public string IconPath = string.Empty;
    public string IconTag = string.Empty;
    public int MiningItem;
    public int MiningEffect;
    public int ModelIndex;
    public int ModelCount;
    public int MiningTime;
    public int MiningAudio;
    public float CircleRadius;
    public int MinerBaseModelIndex;
    public int MinerCircleModelIndex;
}

public static class PlanetModelingManager
{
    public static int[]? veinProducts;
    public static int[]? veinModelIndexs;
    public static int[]? veinModelCounts;
    public static VeinProto[]? veinProtos;
}

internal static class IconSetAtlasRuntime
{
    public static int GridCount { get; set; } = IconSetDxbcPatcher.VanillaGridCount;
    public static int AtlasCapacity => GridCount * GridCount;
    public static int UsedCount { get; set; }
}

public sealed class ThemeProto : Proto
{
    public EPlanetType PlanetType;
    public int[] VeinSpot = Array.Empty<int>();
    public float[] VeinCount = Array.Empty<float>();
    public float[] VeinOpacity = Array.Empty<float>();
    public int[] RareVeins = Array.Empty<int>();
    public float[] RareSettings = Array.Empty<float>();
    public int WaterItemId;
    public int[] GasItems = Array.Empty<int>();
    public float[] GasSpeeds = Array.Empty<float>();
}

public static class UISandboxMenu
{
    private static VeinProto[,] veinProtos = new VeinProto[3, 9];
}

public static class Localization
{
    public static bool isZHCN;
    public static Language[] Languages = Array.Empty<Language>();
    public static Dictionary<string, int> namesIndexer = new();
    public static string[][] strings = Array.Empty<string[]>();
    public static float[][] floats = Array.Empty<float[]>();
    public static string[]? currentStrings;
    public static float[]? currentFloats;
    public static bool LoadLanguage(int index) => index >= 0 && index < Languages.Length;
    public static string Translate(this string key) => key ?? string.Empty;

    public const int LCID_ENUS = 1033;
    public const int LCID_ZHCN = 2052;
    public const int LCID_FRFR = 1036;
    public const int LCID_DEDE = 1031;
    public const int LCID_ESES = 3082;
    public const int LCID_JAJA = 1041;
    public const int LCID_KOKO = 1042;
    public const int LCID_RURU = 1049;

    public static Language? CurrentLanguage { get; set; }

    public static int CurrentLanguageLCID { get; set; }

    public sealed class Language
    {
        public int lcId;
    }
}

public static partial class DspCore
{
    public const string Version = "test";
    internal static PatchRegistry Patches { get; } = new();
    internal static BuildBarRegistry BuildBar { get; } = new();
    internal static KeyBindRegistry KeyBinds { get; } = new();

    internal static OptionRegistry Options { get; } = new();

    internal static ResourceRegistry Resources { get; } = new();

    internal static IconSetRegistry Icons { get; } = new();

    internal static ProtoRegistryFacade ProtoRegistration { get; } = new();
    internal static VeinRegistry Veins { get; } = new();
    internal static PlanetThemeRegistry PlanetThemes { get; } = new();

    internal static GameEnumRegistry GameEnums { get; } = new();

    internal static BuildingParameterRegistry Blueprints { get; } = new();

    internal static ComponentRegistry Components { get; } = new();

    internal static ModelRegistry Models { get; } = new();

    internal static PlanetSystemRegistry PlanetSystems { get; } = new();

    internal static StarSystemRegistry StarSystems { get; } = new();

    internal static GalaxySystemRegistry GalaxySystems { get; } = new();

    internal static SaveRegistry Saves { get; } = new();

    internal static MultiplayerRegistry Multiplayer { get; } = new();


    internal static TabRegistry Tabs { get; } = new();

    internal static PickerRegistry Pickers { get; } = new();
    internal static AchievementPolicyRegistry Achievements { get; } = new();
    internal static DiagnosticRegistry Diagnostics { get; } = new();
    internal static StackRegistry Stacks { get; } = new();
    internal static ProliferatorRegistry Proliferators { get; } = new();
    internal static ProductionRegistry Production { get; } = new();

    internal static InteropRegistry Interop { get; } = new();

    internal static ErrorReporter Errors { get; } = new();

    internal static TestLogger? Logger { get; } = new();

    public static void ResetForTests()
    {
        Reset(Patches, new PatchRegistry());
        Reset(BuildBar, new BuildBarRegistry());
        Reset(KeyBinds, new KeyBindRegistry());
        Reset(Options, new OptionRegistry());
        Reset(Resources, new ResourceRegistry());
        Reset(Icons, new IconSetRegistry());
        Reset(ProtoRegistration, new ProtoRegistryFacade());
        Reset(GameEnums, new GameEnumRegistry());
        Reset(Blueprints, new BuildingParameterRegistry());
        Reset(Components, new ComponentRegistry());
        Reset(Models, new ModelRegistry());
        Reset(PlanetSystems, new PlanetSystemRegistry());
        Reset(StarSystems, new StarSystemRegistry());
        Reset(GalaxySystems, new GalaxySystemRegistry());
        Reset(Saves, new SaveRegistry());
        Reset(Tabs, new TabRegistry());
        Pickers.ConsumeAll();
        Reset(Achievements, new AchievementPolicyRegistry());
        Reset(Diagnostics, new DiagnosticRegistry());
        Reset(Multiplayer, new MultiplayerRegistry());
        Reset(Stacks, new StackRegistry());
        Reset(Proliferators, new ProliferatorRegistry());
        Reset(Production, new ProductionRegistry());
        if (VirtualStatsRuntime.Owner is { } stats) VirtualStatsRuntime.Detach(stats);
        foreach (var source in VirtualStatsRuntime.Sources.ToArray()) VirtualStatsRuntime.Unregister(source.SourceKey);
        new VirtualStatsRuntime().IntoOtherSave();
        StackRuntime.ResetForTests();
        ProliferatorRuntime.ResetForTests();
        MultiplayerRuntime.ClearPlanetLoads();
        MultiplayerRuntime.ClearJoinStates();
        MultiplayerSessionRegistry.NotifySessionChanged(MultiplayerSessionState.Inactive);
        MountedBundleRuntime.ResetForTests();
        NebulaAdapter.NebulaPlayerRoster.Players = null;
        StorageComponent.itemStackCount = null!;
        StorageComponent.itemIsFuel = StorageComponent.itemIsAmmo = StorageComponent.itemIsBomb = StorageComponent.itemIsFighter = null!;
        Cargo.Reset();
        Reset(Interop, new InteropRegistry());
        BepInEx.Bootstrap.Chainloader.PluginInfos.Clear();
        LDB.items.dataArray = Array.Empty<ItemProto>();
        LDB.recipes.dataArray = Array.Empty<RecipeProto>();
        LDB.models.dataArray = Array.Empty<ModelProto>();
        LDB.models.modelArray = Array.Empty<ModelProto>();
        LDB.techs.dataArray = Array.Empty<TechProto>();
        LDB.tutorial.dataArray = Array.Empty<TutorialProto>();
        LDB.signals.dataArray = Array.Empty<SignalProto>();
        ItemProto.InitPowerFacilityIndicesCalls = 0;
        ItemProto.InitProductionMaskCalls = 0;
        ItemProto.ThrowOnInitFighterIndices = false;
        ItemProto.ThrowOnNullPrefabDescInCacheSteps = false;
        RecipeProto.recipeExecuteData = new Dictionary<int, RecipeExecuteData>();
        RecipeProto.InitRecipeItemsCalls = 0;
        RecipeProto.InitFractionatorNeedsCalls = 0;
        ModelProto.InitMaxModelIndexCalls = 0;
        ModelProto.InitModelIndicesCalls = 0;
        ModelProto.InitModelOrdersCalls = 0;
        SignalProtoSet.InitSignalKeyIdPairsCalls = 0;
        PlanetFactory.PrefabDescByModelIndex = null;
        PlanetFactory.InitPrefabDescArrayCalls = 0;
        GameMain.data = null;
        GameMain.isRunning = false;
        GameMain.sandboxToolsEnabled = false;
        GameMain.localPlanet = null;
        GameMain.iconSet = null;
        Localization.namesIndexer.Clear();
        Localization.Languages = Array.Empty<Localization.Language>();
        Localization.strings = Array.Empty<string[]>();
        Localization.floats = Array.Empty<float[]>();
        Localization.currentStrings = null;
        Localization.currentFloats = null;
        Localization.CurrentLanguage = null;
        Localization.CurrentLanguageLCID = 0;
        OptionRuntime.ResetForTests();
        StableProtoIdRuntime.ResetForTests();
        ProtoBuilderResolutionRuntime.ResetForTests();
        ProtoRegistrationRuntime.ResetForTests();
        TechPageRuntime.ResetForTests();
        GameMain.history = new();
        ModelRuntime.ResetForTests();
        Veins.ResetForTests();
        PlanetThemes.ResetForTests();
        VeinRuntime.ResetForTests();
        LDB.veins.dataArray = Array.Empty<VeinProto>();
        LDB.themes.dataArray = Array.Empty<ThemeProto>();
        EntityLifecycleRuntime.ClearAllState();
        PlanetLifecycleRuntime.ClearAllState();
        GalaxyLifecycleRuntime.ClearAllState();
        SaveRuntime.CloseLoadStream();
        Lifecycle.RaiseDestroyed();
        DiagnosticRuntime.ResetForTests();
        Errors.Clear();
    }

    private static void Reset<T>(T target, T source)
        where T : class
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
        for (var type = typeof(T); type != null; type = type.BaseType)
        {
            foreach (var field in type.GetFields(flags)) field.SetValue(target, field.GetValue(source));
        }
    }
}

public sealed class TestLogger
{
    public int WarningCount;
    public void LogError(string message)
    {
    }

    public void LogWarning(string message)
    {
        WarningCount++;
    }

    public void LogInfo(string message)
    {
    }
}

public static class GameConfig
{
    public static string gameSaveFolder => BepInEx.Paths.ConfigPath;
}

public static class GameSave
{
    public const string AutoSaveTmp = "_autosave_tmp";
    public const string AutoSave0 = "_autosave_0";
    public const string AutoSave1 = "_autosave_1";
    public const string AutoSave2 = "_autosave_2";
    public const string AutoSave3 = "_autosave_3";
    public static string SavePath(string name) => System.IO.Path.Combine(GameConfig.gameSaveFolder, name + ".dsv");
    public static bool SaveCurrentGame(string saveName) => true;
    public static void ReadHeaderAndDescAndProperty() { }
    public static bool LoadCurrentGame(string saveName) => true;
    public static bool AutoSave() => true;
}

public static class CommonUtils
{
    public static string ValidFileName(string name) => name;
}

public sealed class UIGameSaveEntry
{
    public string saveName = string.Empty;
}

public sealed class GameData
{
    public StarData? localStar;
    public GameDesc gameDesc = new();
    public DysonSphere[] dysonSpheres = [];
    public DysonSphere CreateDysonSphere(int index) => dysonSpheres[index] ??= new DysonSphere { starData = galaxy!.stars![index] };
    public void Export(System.IO.BinaryWriter w) { }
    public bool NewGame() => true;
    public void Destroy() { }
    public PlanetFactory[]? factories;
    public int factoryCount;
    public Player? mainPlayer;
    public GalaxyData? galaxy;

    public PlanetFactory GetOrCreateFactory()
    {
        return factories?[0] ?? new PlanetFactory();
    }

    public void SetForNewGame()
    {
    }
}

public sealed class GameHistoryData
{
    public int currentTech;
    public int stationPilerLevel;
    public HashSet<int> recipeUnlocked = new();
    public HashSet<int> unlockedItems = new();
    public HashSet<int> featureKeys = new();
    public bool TechUnlocked(int techId) => false;
    public bool RecipeUnlocked(int id) => recipeUnlocked.Contains(id);
    public bool ItemUnlocked(int id) => unlockedItems.Contains(id) || recipeUnlocked.Contains(id);
    public bool HasFeatureKey(int id) => featureKeys.Contains(id);
}
public sealed class UITechTree
{
    public Dictionary<int, UITechNode> nodes = new();
    public void OnPageChanged() { }
    public void OnTechUnlocked(int techId, int level, bool completed) { }
}
public sealed class UISignalTagPicker { }
public sealed class GD_GroupUpgrade { }
public sealed class UITechNode
{
    public UnityEngine.RectTransform connGroup = new();
    public void UpdateConnDynamic() { }
    public TechProto techProto = new();
    public bool active;
    public void UpdateInfoDynamic(bool forceReset) { }
    public bool DetermineTechVisible() => !techProto.IsHiddenTech;
    public void _Open() => active = true;
    public void _Close() => active = false;
}

public static class GameMain
{
    public static Player? mainPlayer => data?.mainPlayer;
    public static bool isRunning, isPaused, sandboxToolsEnabled;
    public static GameHistoryData history = new();
    public static GameData? data;
    public static PlanetData? localPlanet;
    public static GameIconSet? iconSet;
}

public readonly record struct IDCNT(int id, int count);

public struct LabComponent
{
    public static int[] matrixIds = [6001, 6002, 6003, 6004, 6005, 6006];
    public static int[] matrixPoints = new int[6];
    public static float[] matrixShaderStates = new float[10];
    public int[]? needs, matrixServed, matrixIncServed;
    public bool replicating;
    public int id, entityId;
    public int nextLabId;
}

public sealed class IconSet
{
    public uint[] itemIconIndex = new uint[12000];
    public float[] itemDescArr = new float[160];
    public readonly TestBuffer itemIconDescBuffer = new();
    public void Create() { }

    public sealed class TestBuffer
    {
        public float[]? Uploaded;
        public void SetData(float[] data) => Uploaded = (float[])data.Clone();
    }
}

public sealed class GameIconSet
{
    public bool loaded = true;
    public int CreateCalls;
    public int DestroyCalls;

    public void Destroy()
    {
        if (!loaded) return;
        DestroyCalls++;
        loaded = false;
    }

    public void Create()
    {
        CreateCalls++;
    }
}

public sealed class VFPreload
{
    public void InvokeOnLoadWorkEnded()
    {
    }
}

public sealed class PowerSystem
{
    public PowerGeneratorComponent[] genPool = [];
    public int genCursor => genPool.Length;
    public PlanetFactory factory = new();

    public void GameTick(long time, bool isActive)
    {
    }
}

public sealed class FactorySystem
{
    public PlanetFactory factory = new();
    public AssemblerComponent[] assemblerPool = Array.Empty<AssemblerComponent>();
    public LabComponent[] labPool = Array.Empty<LabComponent>();

    public void GameTick(long time, bool isActive)
    {
    }

    public void GameTickLabOutputToNext(long time)
    {
    }
}

public sealed class FactoryModel
{
    public int index { get; set; } = -1;
    public PlanetData? planet;
    public FactoryStorage? factoryStorage;
}

public static class RaycastLogic
{
    public static void LoadStatic() { }
}

public sealed class SpaceSector
{
    public static PrefabDesc[]? PrefabDescByModelIndex;
    public static void InitPrefabDescArray() => PrefabDescByModelIndex = PlanetFactory.PrefabDescByModelIndex;
    public GalaxyData? galaxy;

    public void GameTick(long time)
    {
    }
}

public struct AssemblerComponent
{
    public int id;
    public int entityId;

    public void SetRecipe(int recpId, SignData[] signPool)
    {
    }
}

public static class DSPCorePlugin
{
    public const string PluginGuid = "org.dspmodding.dspcore";
}

public sealed class UIAssemblerWindow
{
    public int assemblerId;
    public PlanetFactory? factory;
    public FactorySystem? factorySystem;

    public void OnSelectRecipeClick()
    {
    }

    public void OnRecipePickerReturn()
    {
    }
}

internal sealed class ErrorReporter
{
    private readonly List<Exception> reports = new();

    public IReadOnlyList<Exception> Reports => reports;
    public int DiagnosticBuildCount { get; private set; }
    private readonly List<ErrorReport> details = new();
    public IReadOnlyList<ErrorReport> GetReports() => details.ToArray();

    public void Report(ErrorReport report)
    {
        details.Add(report);
        reports.Add(new InvalidOperationException(report.ErrorType + ": " + report.Message));
    }

    public ErrorReport Report(string ownerModGuid, string errorType, string message, string stackTrace, ErrorDiagnosticContext? context = null)
    {
        var report = new ErrorReport(ownerModGuid, errorType, message, stackTrace, context);
        Report(report);
        return report;
    }

    public ErrorReport ReportException(string ownerModGuid, Exception exception, ErrorDiagnosticContext? context = null)
    {
        reports.Add(exception);
        var report = new ErrorReport(ownerModGuid, exception.GetType().Name, exception.Message, exception.StackTrace ?? "", context);
        details.Add(report);
        return report;
    }

    public string BuildDiagnosticText(string? focalText = null, int maxReports = 20, int maxPatchedMethods = 80) =>
        BuildDiagnosticText(focalText, null, maxReports, maxPatchedMethods);

    public string BuildDiagnosticText(string? focalText, ErrorDiagnosticContext? context, int maxReports = 20, int maxPatchedMethods = 80)
    {
        DiagnosticBuildCount++;
        return "DIAG:" + (focalText ?? string.Empty) + "#" + DiagnosticBuildCount;
    }

    public void Clear()
    {
        reports.Clear();
        details.Clear();
        DiagnosticBuildCount = 0;
    }
}

internal static partial class OptionRuntime
{
    public static void BindForTests() => Initialize(new BepInEx.Configuration.ConfigFile());

    public static void ResetForTests()
    {
        defaultConfigFile = null;
        Entries.Clear();
        EntryKeys.Clear();
        SubscribedFiles.Clear();
        SectionConfigFiles.Clear();
        ResetPresentationForTests();
    }

    public static bool SetString(string section, string key, string value) => DspCore.Options.SetString(section, key, value);

    public static void OpenWindow()
    {
    }

    public static void OpenGlobalSavesWindow()
    {
    }
}
