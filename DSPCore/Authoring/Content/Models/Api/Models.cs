using System;
using UnityEngine;

namespace DSPCore;

public static partial class GameExtensions
{
    /// <summary>克隆模型并立即返回带稳定编号的副本，待加载的预制体在源配置完成后复制。Clones a model with its stable ID immediately and copies a pending prefab after source configuration.</summary>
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
        var clone = ModelRuntime.CloneForRegistration(source);
        if (clone.prefabDesc != null) recolor?.Invoke(clone.prefabDesc);
        data.RegisterModel(stableId, clone);
        if (clone.prefabDesc != null) clone.prefabDesc.modelIndex = clone.ID;
        else if (recolor != null) ModelRuntime.OnPrefab(clone, recolor);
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
        ProtoRegistrationRuntime.CheckContext(data);
        if (ModelRuntime.IsApplied) throw new InvalidOperationException("Model projection has already been applied.");
        lock (StableProtoIdRuntime.SyncRoot) ProtoRegistrationRuntime.CheckRegistrationPhase(data.Phase, callback: false, data.OwnerModGuid);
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
