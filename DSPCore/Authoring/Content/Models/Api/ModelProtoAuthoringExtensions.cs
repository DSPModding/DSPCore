using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 提供 ModelProto 的作者侧链式配置扩展。
/// Provides author-facing chainable configuration extensions for ModelProto.
/// </summary>
public static class ModelProtoAuthoringExtensions
{
    /// <summary>
    /// 声明从当前模型克隆出一个新模型。
    /// Declares a new model cloned from the current model.
    /// </summary>
    /// <param name="source">来源模型原型。Source model proto.</param>
    /// <param name="modelIndex">新模型索引。New model index.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="configureModel">模型配置回调。Model configuration callback.</param>
    /// <param name="configurePrefab">预制体配置回调。Prefab configuration callback.</param>
    /// <returns>同一个来源模型原型，便于继续链式调用。The same source model proto for chaining.</returns>
    public static ModelProto CloneAsModel(
        this ModelProto source,
        int modelIndex,
        string ownerModGuid,
        Action<ModelProto>? configureModel = null,
        Action<PrefabDesc>? configurePrefab = null)
    {
        return CloneAsModel(source, modelIndex, ownerModGuid, configureModel, configurePrefab, Array.Empty<PrefabMaterialOverride>());
    }

    /// <summary>
    /// 声明从当前模型克隆出一个带预制体材质替换的新模型。
    /// Declares a new model cloned from the current model with prefab material replacements.
    /// </summary>
    /// <param name="source">来源模型原型。Source model proto.</param>
    /// <param name="modelIndex">新模型索引。New model index.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="configureModel">模型配置回调。Model configuration callback.</param>
    /// <param name="configurePrefab">预制体配置回调。Prefab configuration callback.</param>
    /// <param name="materialOverrides">预制体材质替换列表。Prefab material replacement list.</param>
    /// <returns>同一个来源模型原型，便于继续链式调用。The same source model proto for chaining.</returns>
    public static ModelProto CloneAsModel(
        this ModelProto source,
        int modelIndex,
        string ownerModGuid,
        Action<ModelProto>? configureModel,
        Action<PrefabDesc>? configurePrefab,
        IReadOnlyList<PrefabMaterialOverride> materialOverrides)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        Models.CloneModel(source.ID, modelIndex, ownerModGuid, configureModel, configurePrefab, materialOverrides);
        return source;
    }

    /// <summary>
    /// 在模型预制体完成加载或克隆后应用材质替换。
    /// Applies material replacements after the model prefab is loaded or cloned.
    /// </summary>
    /// <param name="model">目标模型原型。Target model proto.</param>
    /// <param name="overrides">材质替换列表。Material replacement list.</param>
    /// <returns>同一个模型原型，便于继续链式调用。The same model proto for chaining.</returns>
    public static ModelProto OverridePrefabMaterials(this ModelProto model, params PrefabMaterialOverride[] overrides)
    {
        if (model == null) throw new ArgumentNullException(nameof(model));
        if (overrides == null) throw new ArgumentNullException(nameof(overrides));
        if (overrides.Length == 0) return model;
        var copy = (PrefabMaterialOverride[])overrides.Clone();
        for (var i = 0; i < copy.Length; i++)
        {
            if (copy[i] == null) throw new ArgumentException("Material override entries cannot be null.", nameof(overrides));
        }

        ModelRuntime.OnPrefab(model, prefab => MaterialOverrideRuntime.Apply(prefab, copy, model.ID));
        return model;
    }
}
