using System;

namespace DSPCore;

/// <summary>
/// 为建筑流式构建器添加预制体材质替换配置。
/// Adds prefab material replacement configuration to a building fluent builder.
/// </summary>
public static class ItemProtoBuilderMaterialExtensions
{
    /// <summary>
    /// 为构建器生成的所有模型预制体应用材质替换。
    /// Applies material replacements to every model prefab created by the builder.
    /// </summary>
    public static ItemProtoBuilder OverridePrefabMaterials(this ItemProtoBuilder builder, params PrefabMaterialOverride[] overrides)
    {
        if (builder == null) throw new ArgumentNullException(nameof(builder));
        if (overrides == null) throw new ArgumentNullException(nameof(overrides));
        if (overrides.Length == 0) return builder;
        var copy = (PrefabMaterialOverride[])overrides.Clone();
        for (var i = 0; i < copy.Length; i++)
        {
            if (copy[i] == null) throw new ArgumentException("Material override entries cannot be null.", nameof(overrides));
        }

        return builder.ConfigurePrefab(prefab => MaterialOverrideRuntime.Apply(prefab, copy));
    }
}
