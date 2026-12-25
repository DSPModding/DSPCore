using System;

namespace DSPCore;

public sealed partial class ProtoPhaseContext
{
    /// <summary>按本模组或限定的物品键克隆物品。Clones an item from a local or qualified item key.</summary>
    public ItemProtoBuilder CloneItem(ProtoStableId stableId, string sourceItemKey)
    {
        var source = GetItem(sourceItemKey);
        return CloneFrom(stableId, source, null);
    }

    /// <summary>按本模组或限定的物品键克隆建筑。Clones a building from a local or qualified item key.</summary>
    public ItemProtoBuilder CloneBuilding(ProtoStableId stableId, string sourceItemKey, int modelIndex = 0)
    {
        var source = GetItem(sourceItemKey);
        return CloneFrom(stableId, source, modelIndex);
    }

    private ModelProto[] CloneModels(ItemProto source, string key, int preferred)
    {
        if (source.ModelIndex <= 0) throw new InvalidOperationException($"Item {source.ID} has no building model to clone.");
        int count = Math.Max(1, source.ModelCount);
        if (source.ModelIndex >= ModelProto.MAX_ARRAY_SIZE || count > ModelProto.MAX_ARRAY_SIZE - source.ModelIndex)
            throw new InvalidOperationException($"Invalid source model range for item {source.ID}.");
        var models = new ModelProto[count];
        for (int i = 0; i < count; i++)
        {
            int id = source.ModelIndex + i;
            var model = Access.FindModel(id) ?? throw new InvalidOperationException($"Missing source model {id}.");
            ProtoIdSnapshot.CheckBinding(model.PrefabPath ?? string.Empty);
            models[i] = ModelRuntime.CloneForRegistration(model);
        }
        // Keep the primary and its variants adjacent so validation never relies on mutable model IDs to group them.
        lock (StableProtoIdRuntime.SyncRoot)
        {
            RegisterModel(new ProtoStableId(key, preferred) { RangeLength = count }, models[0]);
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
    internal ItemProtoBuilder CreateBuilding(ProtoStableId stableId, string prefabPath)
    {
        if (string.IsNullOrWhiteSpace(prefabPath)) throw new ArgumentException(nameof(prefabPath));
        ProtoIdSnapshot.CheckBinding(prefabPath);
        var item = CreateItem(stableId).Type(EItemType.Production).Proto;
        var model = AddBuildingModel(stableId.Key, item, prefabPath);
        return new ItemProtoBuilder(OwnerModGuid, stableId.Key, item, model);
    }

    /// <summary>给已有建筑绑定独立模型，沿用物品的描述字段和建造序号。Binds a separate model using the item's description fields and build index.</summary>
    public ModelProto AddBuildingModel(ProtoStableId stableId, ItemProto item, string prefabPath)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        if (item == null) throw new ArgumentNullException(nameof(item));
        if (string.IsNullOrWhiteSpace(prefabPath)) throw new ArgumentException("A prefab path is required.", nameof(prefabPath));
        var model = RegisterModel(stableId, new ModelProto { Name = stableId.Key, PrefabPath = prefabPath });
        return BindBuilding(item, model, item.DescFields ?? Array.Empty<int>(), item.BuildIndex);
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
    public ModelProto RegisterModel(ProtoStableId stableId, ModelProto model)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.Register(typeof(ModelProto), model, OwnerModGuid, Phase, ProtoKind.Model, null, stableId);
        return model;
    }

    /// <summary>注册独立信号并立即分配编号。Registers a standalone signal and assigns its ID immediately.</summary>
    public SignalProto RegisterSignal(ProtoStableId stableId, SignalProto signal)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.Register(typeof(SignalProto), signal, OwnerModGuid, Phase, ProtoKind.Signal, null, stableId);
        return signal;
    }

    /// <summary>用稳定身份、图标路径和格位创建信号。Creates a signal with a stable identity, icon path and grid cell.</summary>
    public SignalProto CreateSignal(ProtoStableId stableId, string iconPath, int gridIndex, string iconTag = "")
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        return RegisterSignal(stableId, new SignalProto { Name = stableId.Key, IconPath = iconPath, GridIndex = gridIndex,
            IconTag = iconTag == "" ? "" : TextIconTag.Require(iconTag) });
    }

    /// <summary>用稳定身份、布局和触发器创建教程。Creates a tutorial with a stable identity, layout and determinator.</summary>
    public TutorialProto CreateTutorial(ProtoStableId stableId, string layoutFileName, string determinatorName, params long[] determinatorParams)
    {
        if (stableId == null) throw new ArgumentNullException(nameof(stableId));
        return RegisterTutorial(stableId, new TutorialProto { Name = stableId.Key, LayoutFileName = layoutFileName,
            DeterminatorName = determinatorName, DeterminatorParams = determinatorParams });
    }

    /// <summary>按编号查找可见模型。Gets a visible model by ID.</summary>
    public ModelProto GetModel(int id) =>
        TryGetModel(id, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Model '{id}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 ModelProto。Tries to find a visible ModelProto in this phase.</summary>
    public bool TryGetModel(int id, out ModelProto proto)
    {
        proto = (Access.FindModel(id))!;
        return proto != null;
    }
    /// <summary>按编号查找可见信号。Gets a visible signal by ID.</summary>
    public SignalProto GetSignal(int id) =>
        TryGetSignal(id, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Signal '{id}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 SignalProto。Tries to find a visible SignalProto in this phase.</summary>
    public bool TryGetSignal(int id, out SignalProto proto)
    {
        proto = (Access.FindSignal(id))!;
        return proto != null;
    }
    /// <summary>按稳定键查找模型。Finds a model by stable key.</summary>
    public ModelProto GetModel(string key) =>
        TryGetModel(key, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Model '{key}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 ModelProto。Tries to find a visible ModelProto in this phase.</summary>
    public bool TryGetModel(string key, out ModelProto proto)
    {
        proto = (TryGetModelId(key, out int id) ? Access.FindModel(id) : null)!;
        return proto != null;
    }
    /// <summary>按稳定键查找信号。Finds a signal by stable key.</summary>
    public SignalProto GetSignal(string key) =>
        TryGetSignal(key, out var proto) ? proto : throw new InvalidOperationException($"{OwnerModGuid}: unknown Signal '{key}' during {Phase}.");

    /// <summary>尝试查找当前阶段可见的 SignalProto。Tries to find a visible SignalProto in this phase.</summary>
    public bool TryGetSignal(string key, out SignalProto proto)
    {
        proto = (TryGetSignalId(key, out int id) ? Access.FindSignal(id) : null)!;
        return proto != null;
    }
    /// <summary>解析本地或跨模组模型键。Resolves a local or qualified model key.</summary>
    public bool TryGetModelId(string key, out int id) => ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Model, OwnerModGuid, key, out id);
    /// <summary>解析本地或跨模组信号键。Resolves a local or qualified signal key.</summary>
    public bool TryGetSignalId(string key, out int id) => ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Signal, OwnerModGuid, key, out id);

    /// <summary>声明指定来源格式中的历史编号。Declares a historical ID for a specific source format.</summary>
    public void RegisterLegacyId(ProtoKind kind, string stableKey, int savedId, string migration) =>
        StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(kind, OwnerModGuid, stableKey, savedId, migration));

    /// <summary>声明只属于指定建筑的历史模型编号。Declares an old model ID restricted to one building identity.</summary>
    public void RegisterLegacyBuildingModel(string itemKey, string modelKey, int savedModelIndex, string migration) =>
        StableProtoIdRuntime.RegisterLegacy(new LegacyProtoId(ProtoKind.Model, OwnerModGuid, modelKey, savedModelIndex, migration, itemKey));
}
