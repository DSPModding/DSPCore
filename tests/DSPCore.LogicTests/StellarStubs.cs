using System.IO;

namespace DSPCore;

public sealed class StationComponent { public int workShipCount; }
public enum EStarType { MainSeqStar, GiantStar }
public static class DSPGame
{
    public static void StartGame(GameDesc game) { }
    public static void StartDemoGame(int index) { }
    public static void StartGame(string save) { }
    public static void StartGameSkipPrologue(GameDesc game) { }
    public static void EndGame() { }
    public static int LoadDemoIndex;
    public static bool IsMenuDemo;
    public static bool IsCombatCutscene;
    public static string LoadFile = string.Empty;
    public static KeyConfig key = new();
    public static GameOption globalOption = new();
}
public sealed class GameDesc { public bool isSandboxMode; }
public sealed class DysonSphere
{
    public StarData starData = null!;
    public int totalNodeCount;
    public bool needRecalculatePower;
}

public struct PowerGeneratorComponent
{
    public int id, productId, entityId;
    public long productHeat;
    public float productCount;
    public bool gamma;
}

public sealed class GameStatData
{
    public GameData gameData = null!;
    public ProductionStatistics production = new();
    public TrafficStatistics traffic = new();
}

public sealed class ProductionStatistics { public FactoryProductionStat[] factoryStatPool = []; }
public sealed class TrafficStatistics { public AstroTrafficStat[] factoryTrafficPool = []; }
public sealed class ProductStat
{
    public long storageCount;
    public long[] detailedStorageCounts = new long[6];
    public int itemId;
    public float refProductSpeed, refConsumeSpeed;
}

public sealed class FactoryProductionStat
{
    public int[] productIndices = new int[12000];
    public ProductStat[] productPool = new ProductStat[8];
    public int productCursor = 1;
    public long energyConsumption;
    public bool Freed;
    public void Init() { }
    public void InitRegister() { }
    public void Free() => Freed = true;
    public void AddStorageCount(int id, int count)
    {
        productIndices[id] = productCursor;
        productPool[productCursor++] = new ProductStat { itemId = id, storageCount = count };
    }
    public void Export(Stream stream, BinaryWriter writer) => writer.Write(energyConsumption);
    public void Import(Stream stream, BinaryReader reader) => energyConsumption = reader.ReadInt64();
}

public sealed class AstroTrafficStat
{
    public int count;
    public bool Freed;
    public void Init() { }
    public void InitRegister() { }
    public void Free() => Freed = true;
    public void Export(Stream stream, BinaryWriter writer) => writer.Write(count);
    public void Import(Stream stream, BinaryReader reader) => count = reader.ReadInt32();
}
