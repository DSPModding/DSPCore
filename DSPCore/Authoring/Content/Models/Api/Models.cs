using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 模型和预制体扩展能力的短入口。
/// Short entry point for model and prefab augmentation capabilities.
/// </summary>
public static class Models
{
    /// <summary>在 Data 阶段按本模组稳定键克隆已加载模型。Queues a loaded model clone for Data under a local stable key.</summary>
    public static void CloneModel(this ModContext mod, string key, int sourceIndex, Action<PrefabDesc>? configurePrefab = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        mod.Data(data => data.CloneModel(key, sourceIndex, configurePrefab));
    }

    /// <summary>克隆已加载模型并返回分配了稳定编号的副本。Clones a loaded model and returns the copy with its stable ID assigned.</summary>
    public static ModelProto CloneModel(this ProtoPhaseContext data, string key, int sourceIndex, Action<PrefabDesc>? configurePrefab = null) =>
        RegisterClone(data, key, sourceIndex, configurePrefab, null);

    /// <summary>在 Data 阶段为原模型创建改色副本。Queues a recolored copy of the source model for Data.</summary>
    public static void RecolorModel(this ModContext mod, string key, int sourceIndex, Color32 color, int slot = 0)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        mod.Data(data => data.RecolorModel(key, sourceIndex, color, slot));
    }

    /// <summary>克隆模型并修改基础材质与普通 LOD 指定槽的 _Color。Clones a model and tints _Color at the selected base and regular LOD slot.</summary>
    public static ModelProto RecolorModel(this ProtoPhaseContext data, string key, int sourceIndex, Color32 color, int slot = 0)
    {
        if (slot < 0) throw new ArgumentOutOfRangeException(nameof(slot));
        return RegisterClone(data, key, sourceIndex, null, prefab => ModelRuntime.Recolor(prefab, color, slot));
    }

    private static ModelProto RegisterClone(ProtoPhaseContext data, string key, int sourceIndex,
        Action<PrefabDesc>? configurePrefab, Action<PrefabDesc>? recolor)
    {
        var stableId = ModelKey(data, key);
        if (sourceIndex <= 0 || sourceIndex >= ModelProto.MAX_ARRAY_SIZE) throw new ArgumentOutOfRangeException(nameof(sourceIndex));
        var source = data.Access.FindModel(sourceIndex);
        if (source?.prefabDesc == null || ReferenceEquals(source.prefabDesc, PrefabDesc.none))
            throw new InvalidOperationException($"Model {sourceIndex} has no loaded prefab to clone.");
        var clone = ModelRuntime.CloneModel(source, 0);
        recolor?.Invoke(clone.prefabDesc!);
        data.RegisterModel(clone, stableId);
        clone.prefabDesc!.modelIndex = clone.ID;
        if (configurePrefab != null) ModelRuntime.OnPrefab(clone, configurePrefab);
        return clone;
    }

    /// <summary>在 Data 阶段从挂载路径注册稳定模型。Queues a stable model from a mounted prefab path for Data.</summary>
    public static void ImportModel(this ModContext mod, string key, string prefabPath, Material[]? materials = null,
        Action<PrefabDesc>? configurePrefab = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        var snapshot = (Material[]?)materials?.Clone();
        mod.Data(data => data.ImportModel(key, prefabPath, snapshot, configurePrefab));
    }

    /// <summary>注册挂载的模型并在预加载后配置预制体。Registers a mounted model and configures its prefab after preload.</summary>
    public static ModelProto ImportModel(this ProtoPhaseContext data, string key, string prefabPath, Material[]? materials = null,
        Action<PrefabDesc>? configurePrefab = null)
    {
        var stableId = ModelKey(data, key);
        if (string.IsNullOrWhiteSpace(prefabPath)) throw new ArgumentException("A prefab path is required.", nameof(prefabPath));
        ProtoIdSnapshot.CheckBinding(prefabPath);
        if (!VirtualIconRegistry.TryResolveAsset(prefabPath, typeof(GameObject), out _))
            throw new InvalidOperationException($"Missing mounted prefab {prefabPath}.");
        var model = data.RegisterModel(new ModelProto { Name = stableId.Key, SID = stableId.Key, PrefabPath = prefabPath }, stableId);
        var snapshot = (Material[]?)materials?.Clone();
        ModelRuntime.OnPrefab(model, prefab =>
        {
            ModelRuntime.ApplyImportedMaterials(prefab, snapshot);
            configurePrefab?.Invoke(prefab);
        });
        return model;
    }

    private static ProtoStableId ModelKey(ProtoPhaseContext data, string key)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        if (data.Phase == CoreDataPhase.PostLoad || ModelRuntime.IsApplied)
            throw new InvalidOperationException("Models must be registered by DataFinalFixes.");
        lock (StableProtoIdRuntime.SyncRoot) ProtoRegistrationRuntime.CheckRegistrationPhase(data.Phase, callback: false);
        var stableId = ProtoStableId.Of(key);
        if (stableId.Key.IndexOf(':') >= 0) throw new ArgumentException("Use a local model key.", nameof(key));
        ProtoIdSnapshot.CheckName(stableId.Key);
        return stableId;
    }

    /// <summary>使用挂载的预制体和可选材质注册新模型。Registers a new model from a mounted prefab with optional materials.</summary>
    public static void FromAssetBundle(int modelIndex, string ownerModGuid, string prefabPath, Material[]? materialOverrides = null,
        Action<ModelProto>? configureModel = null, Action<PrefabDesc>? configurePrefab = null) =>
        Register(new ModelDescriptor(ownerModGuid, modelIndex, prefabPath, materialOverrides, configureModel, configurePrefab));

    /// <summary>
    /// 注册一个模型克隆声明。
    /// Registers a model clone declaration.
    /// </summary>
    /// <param name="sourceModelIndex">来源模型索引。Source model index.</param>
    /// <param name="modelIndex">新模型索引。New model index.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="configureModel">模型配置回调。Model configuration callback.</param>
    /// <param name="configurePrefab">预制体配置回调。Prefab configuration callback.</param>
    public static void CloneModel(
        int sourceModelIndex,
        int modelIndex,
        string ownerModGuid,
        Action<ModelProto>? configureModel = null,
        Action<PrefabDesc>? configurePrefab = null)
    {
        Register(new ModelDescriptor(ownerModGuid, sourceModelIndex, modelIndex, configureModel, configurePrefab));
    }

    /// <summary>
    /// 注册一个带预制体材质替换的模型克隆声明。
    /// Registers a model clone declaration with prefab material replacements.
    /// </summary>
    /// <param name="sourceModelIndex">来源模型索引。Source model index.</param>
    /// <param name="modelIndex">新模型索引。New model index.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="configureModel">模型配置回调。Model configuration callback.</param>
    /// <param name="configurePrefab">预制体配置回调。Prefab configuration callback.</param>
    /// <param name="materialOverrides">预制体材质替换列表。Prefab material replacement list.</param>
    public static void CloneModel(
        int sourceModelIndex,
        int modelIndex,
        string ownerModGuid,
        Action<ModelProto>? configureModel,
        Action<PrefabDesc>? configurePrefab,
        IReadOnlyList<PrefabMaterialOverride> materialOverrides)
    {
        Register(new ModelDescriptor(ownerModGuid, sourceModelIndex, modelIndex, configureModel, configurePrefab, materialOverrides));
    }

    /// <summary>
    /// 注册一个模型克隆声明。
    /// Registers a model clone declaration.
    /// </summary>
    /// <param name="descriptor">模型描述。Model descriptor.</param>
    public static void Register(ModelDescriptor descriptor)
    {
        DspCore.Models.Register(descriptor);
    }

    /// <summary>
    /// 立即对预制体应用材质替换，常用于自定义配置回调。
    /// Immediately applies material replacements to a prefab, useful inside custom configuration callbacks.
    /// </summary>
    /// <param name="prefab">目标预制体描述。Target prefab description.</param>
    /// <param name="overrides">材质替换列表。Material replacement list.</param>
    public static void ApplyPrefabMaterials(PrefabDesc prefab, params PrefabMaterialOverride[] overrides)
    {
        if (overrides == null) throw new ArgumentNullException(nameof(overrides));
        MaterialOverrideRuntime.Apply(prefab, overrides);
    }
}
