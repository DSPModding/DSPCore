using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理模型和预制体扩展声明。
/// Manages model and prefab augmentation declarations.
/// </summary>
internal sealed class ModelRegistry
{
    private readonly Dictionary<int, ModelDescriptor> descriptors = new();
    private readonly List<int> order = new();

    internal bool Contains(int id) => descriptors.ContainsKey(id);

    /// <summary>
    /// 注册一个模型克隆声明。
    /// Registers a model clone declaration.
    /// </summary>
    /// <param name="descriptor">模型描述。Model descriptor.</param>
    public void Register(ModelDescriptor descriptor)
    {
        if (descriptor == null) throw new System.ArgumentNullException(nameof(descriptor));
        StableProtoIdRuntime.ValidateOwner(descriptor.OwnerModGuid);
        ProtoIdSnapshot.CheckBinding(descriptor.PrefabPath ?? string.Empty);
        ValidateSource(descriptor);
        lock (StableProtoIdRuntime.SyncRoot)
        {
            if (ModelRuntime.IsApplied)
                throw new System.InvalidOperationException("Model descriptors must be registered before model projection is applied.");
            RegisterValidated(descriptor);
        }
    }

    private static void ValidateSource(ModelDescriptor descriptor)
    {
        if (descriptor.PrefabPath == null)
        {
            if (descriptor.SourceModelIndex <= 0 || descriptor.SourceModelIndex >= ModelProto.MAX_ARRAY_SIZE)
                throw new System.ArgumentOutOfRangeException(nameof(descriptor), $"Source model index {descriptor.SourceModelIndex} is outside 1..{ModelProto.MAX_ARRAY_SIZE - 1}.");
            if (descriptor.SourceModelIndex == descriptor.ModelIndex)
                throw new System.InvalidOperationException($"Model {descriptor.ModelIndex} cannot clone itself.");
        }
        else if (descriptor.SourceModelIndex != 0)
        {
            throw new System.ArgumentOutOfRangeException(nameof(descriptor), "A mounted prefab model cannot declare a source model index.");
        }
    }

    private void RegisterValidated(ModelDescriptor descriptor)
    {
        int id = descriptor.ModelIndex;
        if (id <= 0 || id >= ModelProto.MAX_ARRAY_SIZE) throw new System.ArgumentOutOfRangeException(nameof(descriptor));
        if (descriptors.TryGetValue(id, out var other))
        {
            if (other.OwnerModGuid.Trim() != descriptor.OwnerModGuid.Trim() || other.SourceModelIndex != descriptor.SourceModelIndex)
                throw new System.InvalidOperationException($"Model {id} already claimed by {other.OwnerModGuid} from {other.SourceModelIndex}.");
        }
        else
        {
            if (DspCore.ProtoRegistration.HasModel(id)) throw new System.InvalidOperationException($"Model {id} is registered as a proto.");
            order.Add(id);
        }
        descriptors[id] = descriptor;
    }

    /// <summary>
    /// 获取所有模型描述快照。
    /// Gets a snapshot of all model descriptors.
    /// </summary>
    /// <returns>模型描述集合。Model descriptor collection.</returns>
    public IReadOnlyList<ModelDescriptor> GetAll()
    {
        lock (StableProtoIdRuntime.SyncRoot) return order.ConvertAll(id => descriptors[id]).ToArray();
    }
}
