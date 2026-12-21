using System;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 模型和预制体扩展能力的短入口。
/// Short entry point for model and prefab augmentation capabilities.
/// </summary>
public static class Models
{
    /// <summary>克隆已加载模型并返回分配了稳定编号的副本。Clones a loaded model and returns the copy with its stable ID assigned.</summary>
    public static ModelProto CloneModel(this ProtoPhaseContext data, string key, int sourceModelIndex) =>
        RegisterClone(data, key, sourceModelIndex, null);

    /// <summary>克隆模型并修改基础材质与普通 LOD 指定槽的 _Color。Clones a model and tints _Color at the selected base and regular LOD slot.</summary>
    public static ModelProto RecolorModel(this ProtoPhaseContext data, string key, int sourceModelIndex, Color32 color, int slot = 0)
    {
        if (slot < 0) throw new ArgumentOutOfRangeException(nameof(slot));
        return RegisterClone(data, key, sourceModelIndex, prefab => ModelRuntime.Recolor(prefab, color, slot));
    }

    private static ModelProto RegisterClone(ProtoPhaseContext data, string key, int sourceModelIndex,
        Action<PrefabDesc>? recolor)
    {
        var stableId = ModelKey(data, key);
        if (sourceModelIndex <= 0 || sourceModelIndex >= ModelProto.MAX_ARRAY_SIZE) throw new ArgumentOutOfRangeException(nameof(sourceModelIndex));
        var source = data.GetModel(sourceModelIndex);
        if (source?.prefabDesc == null || ReferenceEquals(source.prefabDesc, PrefabDesc.none))
            throw new InvalidOperationException($"Model {sourceModelIndex} has no loaded prefab to clone.");
        var clone = ModelRuntime.CloneModel(source, 0);
        recolor?.Invoke(clone.prefabDesc!);
        data.RegisterModel(stableId, clone);
        clone.prefabDesc!.modelIndex = clone.ID;
        return clone;
    }

    /// <summary>注册挂载的模型并在预加载后配置预制体。Registers a mounted model and configures its prefab after preload.</summary>
    public static ModelProto ImportModel(this ProtoPhaseContext data, string key, string prefabPath, Material[]? materials = null)
    {
        var stableId = ModelKey(data, key);
        if (string.IsNullOrWhiteSpace(prefabPath)) throw new ArgumentException("A prefab path is required.", nameof(prefabPath));
        ProtoIdSnapshot.CheckBinding(prefabPath);
        if (!VirtualIconRegistry.TryResolveAsset(prefabPath, typeof(GameObject), out _))
            throw new InvalidOperationException($"Missing mounted prefab {prefabPath}.");
        var model = data.RegisterModel(stableId, new ModelProto { Name = stableId.Key, SID = stableId.Key, PrefabPath = prefabPath });
        var snapshot = (Material[]?)materials?.Clone();
        ModelRuntime.OnPrefab(model, prefab => ModelRuntime.ApplyImportedMaterials(prefab, snapshot));
        return model;
    }

    private static ProtoStableId ModelKey(ProtoPhaseContext data, string key)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (data.Phase == CoreDataPhase.PostLoad || ModelRuntime.IsApplied)
            throw new InvalidOperationException("Models must be registered by DataFinalFixes.");
        lock (StableProtoIdRuntime.SyncRoot) ProtoRegistrationRuntime.CheckRegistrationPhase(data.Phase, callback: false);
        var stableId = new ProtoStableId(key);
        if (stableId.Key.IndexOf(':') >= 0) throw new ArgumentException("Use a local model key.", nameof(key));
        ProtoIdSnapshot.CheckName(stableId.Key);
        return stableId;
    }

    /// <summary>
    /// 立即对预制体应用材质替换，常用于自定义配置回调。
    /// Immediately applies material replacements to a prefab, useful inside custom configuration callbacks.
    /// </summary>
    /// <param name="prefab">目标预制体描述。Target prefab description.</param>
    /// <param name="overrides">材质替换列表。Material replacement list.</param>
    public static void ApplyPrefabMaterials(this PrefabDesc prefab, params PrefabMaterialOverride[] overrides)
    {
        if (overrides == null) throw new ArgumentNullException(nameof(overrides));
        MaterialOverrideRuntime.Apply(prefab, overrides);
    }
}
