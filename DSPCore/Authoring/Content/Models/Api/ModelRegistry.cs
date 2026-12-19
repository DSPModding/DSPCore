using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理模型和预制体扩展声明。
/// Manages model and prefab augmentation declarations.
/// </summary>
public sealed class ModelRegistry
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
        lock (StableProtoIdRuntime.SyncRoot) RegisterValidated(descriptor);
    }

    private void RegisterValidated(ModelDescriptor descriptor)
    {
        int id = descriptor.ModelIndex;
        if (id <= 0 || id >= ModelProto.MAX_ARRAY_SIZE) throw new System.ArgumentOutOfRangeException(nameof(descriptor));
        if (descriptors.TryGetValue(id, out var other))
        {
            if (other.OwnerModGuid != descriptor.OwnerModGuid || other.SourceModelIndex != descriptor.SourceModelIndex)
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
