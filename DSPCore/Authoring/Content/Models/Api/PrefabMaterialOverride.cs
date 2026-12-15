using System;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 描述对预制体某个材质槽位的替换，可按基础材质、LOD 材质或蓝图 LOD 材质定位。
/// Describes a replacement for one prefab material slot, targeting base, LOD, or blueprint LOD materials.
/// </summary>
public sealed class PrefabMaterialOverride
{
    /// <summary>
    /// 按资源路径创建材质替换；路径可为已挂载资产包虚拟路径或 Unity 资源路径。
    /// Creates a material replacement from a resource path, which may be a mounted bundle virtual path or Unity resource path.
    /// </summary>
    /// <param name="slot">材质槽位索引。Material slot index.</param>
    /// <param name="materialPath">材质资源路径。Material resource path.</param>
    /// <param name="lod">LOD 索引；-1 表示基础材质。LOD index; -1 targets base materials.</param>
    /// <param name="blueprint">是否替换蓝图 LOD 材质。Whether to replace blueprint LOD materials.</param>
    public PrefabMaterialOverride(int slot, string materialPath, int lod = -1, bool blueprint = false)
    {
        ValidateTarget(slot, lod, blueprint);
        if (string.IsNullOrWhiteSpace(materialPath)) throw new ArgumentException("A material override requires a resource path.", nameof(materialPath));
        Slot = slot;
        Lod = lod;
        Blueprint = blueprint;
        MaterialPath = materialPath;
    }

    /// <summary>
    /// 按现成材质实例创建材质替换。
    /// Creates a material replacement from an existing material instance.
    /// </summary>
    /// <param name="slot">材质槽位索引。Material slot index.</param>
    /// <param name="material">材质实例。Material instance.</param>
    /// <param name="lod">LOD 索引；-1 表示基础材质。LOD index; -1 targets base materials.</param>
    /// <param name="blueprint">是否替换蓝图 LOD 材质。Whether to replace blueprint LOD materials.</param>
    public PrefabMaterialOverride(int slot, Material material, int lod = -1, bool blueprint = false)
    {
        ValidateTarget(slot, lod, blueprint);
        Material = material ?? throw new ArgumentNullException(nameof(material));
        Slot = slot;
        Lod = lod;
        Blueprint = blueprint;
    }

    /// <summary>目标材质槽位索引。 Target material slot index.</summary>
    public int Slot { get; }

    /// <summary>LOD 索引；-1 表示基础材质。 LOD index; -1 targets base materials.</summary>
    public int Lod { get; }

    /// <summary>是否替换蓝图 LOD 材质。 Whether blueprint LOD materials are targeted.</summary>
    public bool Blueprint { get; }

    /// <summary>可选材质资源路径。 Optional material resource path.</summary>
    public string? MaterialPath { get; }

    /// <summary>可选现成材质实例。 Optional existing material instance.</summary>
    public Material? Material { get; }

    private static void ValidateTarget(int slot, int lod, bool blueprint)
    {
        if (slot < 0) throw new ArgumentOutOfRangeException(nameof(slot));
        if (lod < -1) throw new ArgumentOutOfRangeException(nameof(lod));
        if (blueprint && lod < 0) throw new ArgumentException("Blueprint material overrides require a non-negative LOD index.", nameof(blueprint));
    }
}
