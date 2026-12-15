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
