using System;
using UnityEngine;

namespace DSPCore;

/// <summary>为一个独立绘制的巨构部件复用近景和远景网格。Reuses near and far meshes for one independently drawn stellar part.</summary>
public sealed class VirtualMappedMesh : IDisposable
{
    private readonly Mesh staticMesh;
    private readonly Vector3[] vertices;
    private readonly Vector3[] normals;
    private readonly Vector4[] tangents;
    private Mesh? dynamicMesh;
    private Vector3[] mappedVertices = null!;
    private Vector3[]? mappedNormals;
    private Vector4[]? mappedTangents;
    private bool disposed;

    /// <summary>缓存可读网格的顶点通道并创建静态副本。Caches vertex channels from a readable mesh and creates a static clone.</summary>
    public VirtualMappedMesh(Mesh sourceMesh)
    {
        if (sourceMesh == null) throw new ArgumentNullException(nameof(sourceMesh));
        if (!sourceMesh.isReadable) throw new ArgumentException("Virtual mapping requires a readable mesh.", nameof(sourceMesh));
        vertices = sourceMesh.vertices;
        normals = sourceMesh.normals;
        tangents = sourceMesh.tangents;
        staticMesh = StellarVirtualMapping.CreateOversizedBoundsClone(sourceMesh);
    }

    /// <summary>按世界空间包围半径选择静态或逐顶点映射路径，绘制第一个子网格。Draws the first submesh using the world-space radius to select static or per-vertex rendering.</summary>
    public void Draw(Material material, in VectorLF3 worldOrigin, Quaternion worldRotation, Vector3 localScale, Vector3 cameraPos,
        double boundingRadius, int layer = 0, Camera? camera = null, MaterialPropertyBlock? propertyBlock = null)
    {
        if (disposed) throw new ObjectDisposedException(nameof(VirtualMappedMesh));
        double dx = worldOrigin.x - cameraPos.x, dy = worldOrigin.y - cameraPos.y, dz = worldOrigin.z - cameraPos.z;
        if (!StellarVirtualMapping.NeedsVirtualMapping(Math.Sqrt(dx * dx + dy * dy + dz * dz), boundingRadius))
        {
            Graphics.DrawMesh(staticMesh, Matrix4x4.TRS((Vector3)worldOrigin, worldRotation, localScale), material, layer, camera, 0, propertyBlock);
            return;
        }

        dynamicMesh ??= CreateDynamicMesh();
        StellarVirtualMapping.TransformVertices(vertices, normals, tangents, worldOrigin, worldRotation, localScale,
            cameraPos, mappedVertices, mappedNormals, mappedTangents);
        dynamicMesh.vertices = mappedVertices;
        if (mappedNormals != null) dynamicMesh.normals = mappedNormals;
        if (mappedTangents != null) dynamicMesh.tangents = mappedTangents;
        dynamicMesh.bounds = staticMesh.bounds;
        Graphics.DrawMesh(dynamicMesh, Matrix4x4.identity, material, layer, camera, 0, propertyBlock);
    }

    private Mesh CreateDynamicMesh()
    {
        mappedVertices = new Vector3[vertices.Length];
        if (normals.Length > 0) mappedNormals = new Vector3[normals.Length];
        if (tangents.Length > 0) mappedTangents = new Vector4[tangents.Length];
        var mesh = UnityEngine.Object.Instantiate(staticMesh);
        mesh.MarkDynamic();
        return mesh;
    }

    /// <summary>销毁本实例创建的网格，保留源网格和材质。Destroys owned mesh clones and leaves the source mesh and materials intact.</summary>
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        UnityEngine.Object.Destroy(staticMesh);
        if (dynamicMesh != null) UnityEngine.Object.Destroy(dynamicMesh);
    }
}
