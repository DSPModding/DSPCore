using System;

namespace DSPCore;

public sealed partial class ItemProtoBuilder
{
    /// <summary>
    /// 为构建器生成的所有模型预制体应用材质替换。
    /// Applies material replacements to every model prefab created by the builder.
    /// </summary>
    public ItemProtoBuilder OverridePrefabMaterials(params PrefabMaterialOverride[] overrides)
    {
        if (overrides == null) throw new ArgumentNullException(nameof(overrides));
        if (overrides.Length == 0) return this;
        var copy = (PrefabMaterialOverride[])overrides.Clone();
        for (var i = 0; i < copy.Length; i++)
        {
            if (copy[i] == null) throw new ArgumentException("Material override entries cannot be null.", nameof(overrides));
        }

        return ConfigurePrefab(prefab => MaterialOverrideRuntime.Apply(prefab, copy));
    }
}
