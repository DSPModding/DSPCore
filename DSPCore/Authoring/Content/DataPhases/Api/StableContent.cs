using System;

namespace DSPCore;

public sealed partial class ProtoPhaseContext
{
    /// <summary>按本模组或限定的物品键克隆物品。Clones an item from a local or qualified item key.</summary>
    public ItemProtoBuilder CloneItem(string stableKey, string sourceItemKey, string? nameKey = null, int preferredId = 0)
    {
        var source = FindItem(sourceItemKey) ?? throw new InvalidOperationException($"Unknown item {sourceItemKey}.");
        return CloneFrom(stableKey, source, nameKey, preferredId, null);
    }

    /// <summary>按本模组或限定的物品键克隆建筑。Clones a building from a local or qualified item key.</summary>
    public ItemProtoBuilder CloneBuilding(string stableKey, string sourceItemKey, string? nameKey = null, int preferredId = 0, int modelIndex = 0)
    {
        var source = FindItem(sourceItemKey) ?? throw new InvalidOperationException($"Unknown building {sourceItemKey}.");
        return CloneFrom(stableKey, source, nameKey, preferredId, modelIndex);
    }

    private ModelProto[] CloneModels(ItemProto source, string key, int preferred)
    {
        if (source.ModelIndex <= 0) return Array.Empty<ModelProto>();
        int count = Math.Max(1, source.ModelCount);
        if (source.ModelIndex >= ModelProto.MAX_ARRAY_SIZE || count > ModelProto.MAX_ARRAY_SIZE - source.ModelIndex)
            throw new InvalidOperationException($"Invalid source model range for item {source.ID}.");
        var models = new ModelProto[count];
        for (int i = 0; i < count; i++)
        {
            int id = source.ModelIndex + i;
            var model = Access.FindModel(id) ?? throw new InvalidOperationException($"Missing source model {id}.");
            ProtoIdSnapshot.CheckBinding(model.PrefabPath ?? string.Empty);
            models[i] = ModelRuntime.CloneModel(model, 0);
        }
        // Keep the primary and its variants adjacent so validation never relies on mutable model IDs to group them.
        lock (StableProtoIdRuntime.SyncRoot)
        {
            RegisterModel(models[0], new ProtoStableId(key, preferred) { RangeLength = count });
            for (int i = 0; i < count; i++)
            {
                var model = models[i];
                model.ID = models[0].ID + i;
                if (model.prefabDesc != null) model.prefabDesc.modelIndex = model.ID;
                if (i > 0) registryFacade.Register(typeof(ModelProto), model, OwnerModGuid, Phase, ProtoKind.Model);
            }
        }
        return models;
    }

    /// <summary>用预制体路径创建单模型建筑。Creates a single-model building from a prefab path.</summary>
    public ItemProtoBuilder CreateBuilding(string stableKey, string prefabPath, string? nameKey = null, int[]? descFields = null, int buildIndex = 0)
    {
        if (string.IsNullOrWhiteSpace(prefabPath)) throw new ArgumentException(nameof(prefabPath));
        var item = CreateItem(stableKey, nameKey).Type(EItemType.Production).Proto;
        var model = AddBuildingModel(item, stableKey, prefabPath, descFields ?? Array.Empty<int>(), buildIndex);
        return new ItemProtoBuilder(OwnerModGuid, stableKey, item, model);
    }

    /// <summary>按稳定键给建筑绑定独立模型。Binds a separate model to a building by stable key.</summary>
    public ModelProto AddBuildingModel(ItemProto item, string stableKey, string prefabPath, int[] descFields, int buildIndex = 0)
    {
        if (item == null) throw new ArgumentNullException(nameof(item));
        if (string.IsNullOrWhiteSpace(prefabPath)) throw new ArgumentException("A prefab path is required.", nameof(prefabPath));
        if (descFields == null) throw new ArgumentNullException(nameof(descFields));
        var model = RegisterModel(new ModelProto { Name = stableKey, PrefabPath = prefabPath }, ProtoStableId.Of(stableKey));
        return BindBuilding(item, model, descFields, buildIndex);
    }

    internal static ModelProto BindBuilding(ItemProto item, ModelProto model, int[] descFields, int buildIndex)
    {
        if (item == null) throw new ArgumentNullException(nameof(item));
        if (descFields == null) throw new ArgumentNullException(nameof(descFields));
        if (item.Type == EItemType.Unknown) item.Type = EItemType.Production;
        item.ModelIndex = model.ID;
        item.ModelCount = 1;
        item.BuildIndex = buildIndex;
        item.BuildMode = 1;
        item.IsEntity = item.CanBuild = true;
        item.DescFields = descFields;
        item.Upgrades ??= Array.Empty<int>();
        return model;
    }

    /// <summary>注册稳定模型并立即分配编号。Registers a stable model and assigns its ID immediately.</summary>
    public ModelProto RegisterModel(ModelProto model, ProtoStableId stableId)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        registryFacade.Register(typeof(ModelProto), model, OwnerModGuid, Phase, ProtoKind.Model, null, stableId);
        return model;
    }

    /// <summary>注册独立信号并立即分配编号。Registers a standalone signal and assigns its ID immediately.</summary>
    public SignalProto RegisterSignal(SignalProto signal, ProtoStableId stableId)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        registryFacade.Register(typeof(SignalProto), signal, OwnerModGuid, Phase, ProtoKind.Signal, null, stableId);
        return signal;
    }

    /// <summary>用稳定键、图标路径和格位创建信号。Creates a signal with a stable key, icon path and grid cell.</summary>
    public SignalProto CreateSignal(string stableKey, string iconPath, int gridIndex, string iconTag = "") =>
        RegisterSignal(new SignalProto { Name = stableKey, IconPath = iconPath, GridIndex = gridIndex, IconTag = iconTag }, ProtoStableId.Of(stableKey));

    /// <summary>用布局和触发器创建教程。Creates a tutorial with a layout and determinator.</summary>
    public TutorialProto CreateTutorial(string stableKey, string layoutFileName, string determinatorName, params long[] determinatorParams) =>
        RegisterTutorial(new TutorialProto { Name = stableKey, LayoutFileName = layoutFileName, DeterminatorName = determinatorName,
            DeterminatorParams = determinatorParams }, ProtoStableId.Of(stableKey));

    /// <summary>按稳定键查找模型。Finds a model by stable key.</summary>
    public ModelProto? FindModel(string key) => TryResolveModelId(key, out int id) ? Access.FindModel(id) : null;
    /// <summary>按稳定键查找信号。Finds a signal by stable key.</summary>
    public SignalProto? FindSignal(string key) => TryResolveSignalId(key, out int id) ? Access.FindSignal(id) : null;
    /// <summary>解析本地或跨模组模型键。Resolves a local or qualified model key.</summary>
    public bool TryResolveModelId(string key, out int id) => ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Model, OwnerModGuid, key, out id);
    /// <summary>解析本地或跨模组信号键。Resolves a local or qualified signal key.</summary>
    public bool TryResolveSignalId(string key, out int id) => ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Signal, OwnerModGuid, key, out id);

    /// <summary>声明指定来源格式中的历史编号。Declares a historical ID for a specific source format.</summary>
    public void RegisterLegacyId(ProtoKind kind, string stableKey, int savedId, string migration) =>
        StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(kind, OwnerModGuid, stableKey, savedId, migration));

    /// <summary>声明只属于指定建筑的历史模型编号。Declares an old model ID restricted to one building identity.</summary>
    public void RegisterLegacyBuildingModel(string itemKey, string modelKey, int savedModelIndex, string migration) =>
        StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(ProtoKind.Model, OwnerModGuid, modelKey, savedModelIndex, migration, itemKey));
}
