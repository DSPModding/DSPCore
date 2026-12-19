using UnityEngine;

namespace DSPCore;

internal static class MaterialOverrideRuntime
{
    internal static void Apply(PrefabDesc prefab, System.Collections.Generic.IReadOnlyList<PrefabMaterialOverride> overrides, int modelIndex = 0)
    {
        if (prefab == null) throw new System.ArgumentNullException(nameof(prefab));
        if (overrides == null) throw new System.ArgumentNullException(nameof(overrides));
        for (var i = 0; i < overrides.Count; i++)
        {
            var item = overrides[i] ?? throw new System.ArgumentException("Material override entries cannot be null.", nameof(overrides));
            var material = Resolve(item, modelIndex);
            ModelRuntime.MarkSharedMaterial(material);
            if (item.Lod < 0)
            {
                var materials = prefab.materials
                    ?? throw new System.InvalidOperationException($"Model {modelIndex} prefab has no base material array for slot {item.Slot}.");
                if (item.Slot >= materials.Length)
                {
                    throw new System.ArgumentOutOfRangeException(nameof(item.Slot), $"Model {modelIndex} has only {materials.Length} base material slot(s).");
                }

                materials[item.Slot] = material;
                continue;
            }

            var layers = item.Blueprint ? prefab.lodBlueprintMaterials : prefab.lodMaterials;
            if (layers == null || item.Lod >= layers.Length || layers[item.Lod] == null)
            {
                throw new System.ArgumentException($"Model {modelIndex} prefab has no {(item.Blueprint ? "blueprint " : string.Empty)}LOD material layer {item.Lod}.");
            }

            var layer = layers[item.Lod];
            if (item.Slot >= layer.Length)
            {
                throw new System.ArgumentOutOfRangeException(nameof(item.Slot), $"Model {modelIndex} LOD {item.Lod} has only {layer.Length} material slot(s).");
            }

            layer[item.Slot] = material;
        }
    }

    private static Material Resolve(PrefabMaterialOverride item, int modelIndex)
    {
        if (item.Material != null) return item.Material;
        var path = item.MaterialPath!;
        if (VirtualIconRegistry.TryResolveAsset(path, typeof(Material), out var mounted) && mounted is Material mountedMaterial)
        {
            return mountedMaterial;
        }

        var material = Resources.Load<Material>(path);
        if (material == null)
        {
            throw new System.InvalidOperationException($"Model {modelIndex} material override slot {item.Slot} could not load '{path}'.");
        }

        return material;
    }
}
