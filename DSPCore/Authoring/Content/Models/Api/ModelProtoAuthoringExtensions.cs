using System;

namespace DSPCore;

/// <summary>
/// 提供 ModelProto 的作者侧链式配置扩展。
/// Provides author-facing chainable configuration extensions for ModelProto.
/// </summary>
public static class ModelProtoAuthoringExtensions
{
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
