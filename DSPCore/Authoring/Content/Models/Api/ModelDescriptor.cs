using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 描述一个从原版或其他模型克隆出的模型扩展。
/// Describes a model extension cloned from a vanilla or modded model.
/// </summary>
internal sealed class ModelDescriptor
{
    /// <summary>从挂载的预制体创建模型描述。Describes a model backed by a mounted prefab.</summary>
    public ModelDescriptor(string ownerModGuid, int modelIndex, string prefabPath, UnityEngine.Material[]? materialOverrides = null,
        Action<ModelProto>? configureModel = null, Action<PrefabDesc>? configurePrefab = null)
        : this(ownerModGuid, 0, modelIndex, configureModel, configurePrefab)
    {
        if (string.IsNullOrWhiteSpace(prefabPath)) throw new ArgumentException("A prefab path is required.", nameof(prefabPath));
        PrefabPath = prefabPath;
        Materials = (UnityEngine.Material[]?)materialOverrides?.Clone();
    }

    /// <summary>挂载的预制体路径，克隆模型时为空。Gets the mounted prefab path, or null for clones.</summary>
    public string? PrefabPath { get; }
    internal UnityEngine.Material[]? Materials { get; }

    /// <summary>
    /// 创建模型描述。
    /// Creates a model descriptor.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="sourceModelIndex">来源模型索引。Source model index.</param>
    /// <param name="modelIndex">新模型索引。New model index.</param>
    /// <param name="configureModel">模型配置回调。Model configuration callback.</param>
    /// <param name="configurePrefab">预制体配置回调。Prefab configuration callback.</param>
    public ModelDescriptor(
        string ownerModGuid,
        int sourceModelIndex,
        int modelIndex,
        Action<ModelProto>? configureModel = null,
        Action<PrefabDesc>? configurePrefab = null)
        : this(ownerModGuid, sourceModelIndex, modelIndex, configureModel, configurePrefab, null)
    {
    }

    /// <summary>
    /// 创建带预制体材质替换的模型描述。
    /// Creates a model descriptor with prefab material replacements.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="sourceModelIndex">来源模型索引。Source model index.</param>
    /// <param name="modelIndex">新模型索引。New model index.</param>
    /// <param name="configureModel">模型配置回调。Model configuration callback.</param>
    /// <param name="configurePrefab">预制体配置回调。Prefab configuration callback.</param>
    /// <param name="materialOverrides">预制体材质替换列表。Prefab material replacement list.</param>
    public ModelDescriptor(
        string ownerModGuid,
        int sourceModelIndex,
        int modelIndex,
        Action<ModelProto>? configureModel,
        Action<PrefabDesc>? configurePrefab,
        IReadOnlyList<PrefabMaterialOverride>? materialOverrides)
    {
        OwnerModGuid = ownerModGuid;
        SourceModelIndex = sourceModelIndex;
        ModelIndex = modelIndex;
        ConfigureModel = configureModel;
        ConfigurePrefab = configurePrefab;
        if (materialOverrides == null || materialOverrides.Count == 0)
        {
            MaterialOverrides = Array.Empty<PrefabMaterialOverride>();
        }
        else
        {
            var copy = new PrefabMaterialOverride[materialOverrides.Count];
            for (var i = 0; i < copy.Length; i++)
            {
                copy[i] = materialOverrides[i] ?? throw new ArgumentException("Material override entries cannot be null.", nameof(materialOverrides));
            }

            MaterialOverrides = Array.AsReadOnly(copy);
        }
    }

    /// <summary>
    /// 注册该模型的模组 GUID。
    /// GUID of the mod that registered this model.
    /// </summary>
    public string OwnerModGuid { get; }

    /// <summary>
    /// 来源模型索引。
    /// Source model index.
    /// </summary>
    public int SourceModelIndex { get; }

    /// <summary>
    /// 新模型索引。
    /// New model index.
    /// </summary>
    public int ModelIndex { get; }

    /// <summary>
    /// 模型配置回调。
    /// Model configuration callback.
    /// </summary>
    public Action<ModelProto>? ConfigureModel { get; }

    /// <summary>
    /// 预制体配置回调。
    /// Prefab configuration callback.
    /// </summary>
    public Action<PrefabDesc>? ConfigurePrefab { get; }

    /// <summary>
    /// 预制体材质替换列表。
    /// Prefab material replacement list.
    /// </summary>
    public IReadOnlyList<PrefabMaterialOverride> MaterialOverrides { get; }
}
