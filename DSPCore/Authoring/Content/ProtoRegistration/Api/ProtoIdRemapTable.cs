using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSPCore;

/// <summary>描述经来源版本确认后才可使用的旧编号。Describes an old ID scoped to a verified source format.</summary>
public sealed record LegacyProtoId
{
    internal LegacyProtoId(ProtoKind Kind, string OwnerModGuid, string StableKey, int SavedId, string Migration, string? ItemKey = null)
    {
        this.Kind = Kind;
        this.OwnerModGuid = OwnerModGuid;
        this.StableKey = StableKey;
        this.SavedId = SavedId;
        this.Migration = Migration;
        this.ItemKey = ItemKey;
    }

    /// <summary>原型类别。Gets the proto kind.</summary>
    public ProtoKind Kind { get; internal init; }

    /// <summary>所属模组的 GUID。Gets the owning mod GUID.</summary>
    public string OwnerModGuid { get; internal init; }

    /// <summary>模组内的稳定键。Gets the local stable key.</summary>
    public string StableKey { get; internal init; }

    /// <summary>历史存档中的编号。Gets the historical saved ID.</summary>
    public int SavedId { get; internal init; }

    /// <summary>来源格式标识。Gets the source format identifier.</summary>
    public string Migration { get; internal init; }

    /// <summary>限定建筑的稳定键。Gets the optional building item key.</summary>
    public string? ItemKey { get; internal init; }
}

/// <summary>查询当前实际注册的原型身份。Queries the identities installed in the current database.</summary>
public static class ProtoIds
{
    /// <summary>
    /// 尝试把跨模组稳定标识符（modGuid:key）解析为运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier (modGuid:key) into a runtime integer ID.
    /// </summary>
    public static bool TryResolveId(ProtoKind kind, string qualifiedKey, out int runtimeId)
    {
        return DspCore.ProtoRegistration.TryResolveId(kind, qualifiedKey, out runtimeId);
    }

    /// <summary>
    /// 尝试把跨模组稳定标识符解析为物品运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier into a runtime item ID.
    /// </summary>
    public static bool TryResolveItemId(string qualifiedKey, out int itemId)
    {
        return DspCore.ProtoRegistration.TryResolveId(ProtoKind.Item, qualifiedKey, out itemId);
    }

    /// <summary>
    /// 尝试把跨模组稳定标识符解析为配方运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier into a runtime recipe ID.
    /// </summary>
    public static bool TryResolveRecipeId(string qualifiedKey, out int recipeId)
    {
        return DspCore.ProtoRegistration.TryResolveId(ProtoKind.Recipe, qualifiedKey, out recipeId);
    }

    /// <summary>
    /// 尝试把跨模组稳定标识符解析为科技运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier into a runtime tech ID.
    /// </summary>
    public static bool TryResolveTechId(string qualifiedKey, out int techId)
    {
        return DspCore.ProtoRegistration.TryResolveId(ProtoKind.Tech, qualifiedKey, out techId);
    }

    /// <summary>
    /// 尝试从运行时整数 ID 反查跨模组稳定标识符（modGuid:key）。
    /// Tries to look up the cross-mod stable identifier (modGuid:key) from a runtime integer ID.
    /// </summary>
    public static bool TryGetStableKey(ProtoKind kind, int runtimeId, out string qualifiedKey)
    {
        return DspCore.ProtoRegistration.TryGetStableKey(kind, runtimeId, out qualifiedKey);
    }

    /// <summary>取得当前生效的不可变快照。Gets the immutable active snapshot.</summary>
    public static ProtoIdSnapshot GetSnapshot() => StableProtoIdRuntime.Snapshot;

    /// <summary>将远端快照与本机注册结果比较。Compares the remote snapshot with local registrations.</summary>
    public static ProtoIdComparison Compare(ProtoIdSnapshot remote) => GetSnapshot().Compare(remote);

    /// <summary>按当前身份和已声明别名解释来源快照。Resolves a source snapshot using current identities and declared aliases.</summary>
    public static ProtoIdRemapTable Resolve(ProtoIdSnapshot saved) => new(saved, GetSnapshot(), StableProtoIdRuntime.ResolveAlias);

    /// <summary>取得已声明历史规则的不可变快照。Gets an immutable snapshot of declared historical rules.</summary>
    public static IReadOnlyList<LegacyProtoId> GetLegacyIds() => Array.AsReadOnly(StableProtoIdRuntime.GetLegacySnapshot());
}

/// <summary>将来源编号一次性映射到目标编号，保留缺失身份。Maps each source ID once and retains unresolved identities.</summary>
public sealed class ProtoIdRemapTable
{
    private readonly Dictionary<(ProtoKind, int), int> changes = new();
    private readonly Dictionary<(int Item, int Model), int> buildingModels;
    private readonly HashSet<(ProtoKind, int)> missing = new();

    /// <summary>获取无法安全解析的身份。Gets the identities that could not be resolved safely.</summary>
    public IReadOnlyList<ProtoIdEntry> Unresolved { get; }
    /// <summary>是否有已知编号发生变化。Indicates whether any known ID moved.</summary>
    public bool HasChanges { get; }
    /// <summary>是否有缺失或不兼容的记录。Indicates whether entries are missing or incompatible.</summary>
    public bool HasUnresolvedEntries => missing.Count != 0;
    /// <summary>获取本次转换的来源快照。Gets the source snapshot for this conversion.</summary>
    public ProtoIdSnapshot Saved { get; }
    internal ProtoIdSnapshot Current { get; }

    /// <summary>按两个快照中的主身份建立映射。Builds a mapping from canonical identities in two snapshots.</summary>
    public ProtoIdRemapTable(ProtoIdSnapshot saved, ProtoIdSnapshot current) : this(saved, current, _ => null) { }

    internal ProtoIdRemapTable(ProtoIdSnapshot saved, ProtoIdSnapshot current, Func<ProtoIdEntry, ProtoIdEntry?> alias,
        Dictionary<(int Item, int Model), int>? scopedModels = null)
    {
        buildingModels = scopedModels == null ? new() : new(scopedModels);
        Saved = saved ?? throw new ArgumentNullException(nameof(saved));
        Current = current ?? throw new ArgumentNullException(nameof(current));
        var unresolved = new List<ProtoIdEntry>();
        var targets = new HashSet<(ProtoKind, int)>();
        foreach (var e in saved.Entries)
        {
            var target = current.Find(e.Identity) ?? alias(e);
            if (target == null || target.Count != e.Count || (e.Binding.Length != 0 && target.Binding != e.Binding))
            {
                unresolved.Add(e);
                for (int i = 0; i < e.Count; i++) missing.Add((e.Kind, e.RuntimeId + i));
                continue;
            }
            if (!targets.Add((e.Kind, target.RuntimeId))) throw new InvalidDataException($"Multiple identities target {e.Kind} {target.RuntimeId}.");
            if (e.RuntimeId == target.RuntimeId) continue;
            for (int i = 0; i < e.Count; i++) changes.Add((e.Kind, e.RuntimeId + i), target.RuntimeId + i);
        }
        Unresolved = unresolved.AsReadOnly();
        HasChanges = changes.Count != 0 || buildingModels.Any(pair => pair.Key.Model != pair.Value);
    }

    /// <summary>缺失时返回 false，未受管的编号原样返回。Returns false for missing identities and preserves unmanaged IDs.</summary>
    public bool TryMap(ProtoKind kind, int savedId, out int currentId)
    {
        if (changes.TryGetValue((kind, savedId), out currentId)) return true;
        if (missing.Contains((kind, savedId))) return false;
        currentId = savedId;
        return true;
    }

    /// <summary>转换可选引用，保留空槽和未受管编号，缺失的受管原型使用指定回退值。Maps an optional reference, preserving empty and unmanaged IDs and substituting a fallback for missing managed protos.</summary>
    public int MapOrDefault(ProtoKind kind, int id, int fallback = 0) => id <= 0 ? id : TryMap(kind, id, out int mapped) ? mapped : fallback;

    /// <summary>转换一个编号，缺失时抛出数据错误。Maps an ID and throws a data error when its identity is missing.</summary>
    public int Map(ProtoKind kind, int id) => TryMap(kind, id, out int result) ? result :
        throw new InvalidDataException($"Missing {kind} {id} in the current profile.");

    /// <summary>按存档中的物品与模型组合解析建筑模型。Resolves a building model using the original saved item and model IDs.</summary>
    public bool TryMapBuildingModel(int savedItemId, int savedModelIndex, out int currentModelIndex) =>
        buildingModels.TryGetValue((savedItemId, savedModelIndex), out currentModelIndex) ||
        TryMap(ProtoKind.Model, savedModelIndex, out currentModelIndex);

    /// <summary>转换物品编号。Maps an item ID.</summary>
    public int MapItem(int id) => Map(ProtoKind.Item, id);
    /// <summary>转换配方编号。Maps a recipe ID.</summary>
    public int MapRecipe(int id) => Map(ProtoKind.Recipe, id);
    /// <summary>转换科技编号。Maps a technology ID.</summary>
    public int MapTech(int id) => Map(ProtoKind.Tech, id);
    /// <summary>转换教程编号。Maps a tutorial ID.</summary>
    public int MapTutorial(int id) => Map(ProtoKind.Tutorial, id);
    /// <summary>转换模型编号。Maps a model ID.</summary>
    public int MapModel(int id) => Map(ProtoKind.Model, id);
    /// <summary>解码通用信号并转换其引用的原型。Decodes a signal and maps its referenced proto.</summary>
    public int MapEncodedSignal(int id) => MapSignal(id, Map);

    internal static int MapSignal(int id, Func<ProtoKind, int, int> map)
    {
        if (id <= 0 || id > ProtoIdAllocationPolicy.MaxEncodedSignalId || id is >= 12000 and < 20000) return id;
        var (kind, offset) = id switch
        {
            < 1000 => (ProtoKind.Signal, 0),
            < 12000 => (ProtoKind.Item, 0),
            < 40000 => (ProtoKind.Recipe, 20000),
            _ => (ProtoKind.Tech, 40000)
        };
        if (id == offset) return id;
        int mapped = map(kind, id - offset);
        if (mapped == 0) return 0;
        if (kind == ProtoKind.Item && mapped < 1000) throw new InvalidDataException($"Item {mapped} cannot be encoded as a signal.");
        return offset + mapped;
    }
}
