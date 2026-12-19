using System;
using UnityEngine;

namespace DSPCore;

/// <summary>将恒星附近的几何体映射到游戏的对数深度空间。Maps stellar geometry into the game's logarithmic depth space.</summary>
public static class StellarVirtualMapping
{
    /// <summary>距离相机 0.25 AU 以内保持原坐标。Points within 0.25 AU of the camera retain their coordinates.</summary>
    public const double MappingThreshold = 10000.0;

    /// <summary>防止远处网格在顶点映射前被剔除的默认半边长。Default half extent for culling before vertex mapping.</summary>
    public const float SafeBoundsExtent = 2000000f;

    /// <summary>按相机距离映射世界坐标，并返回径向缩放比例。Maps a world point relative to the camera and returns its radial scale.</summary>
    public static void MapPoint(double wx, double wy, double wz, double camX, double camY, double camZ,
        out double vx, out double vy, out double vz, out double scale)
    {
        double dx = wx - camX, dy = wy - camY, dz = wz - camZ;
        double r = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (r <= MappingThreshold)
        {
            vx = wx;
            vy = wy;
            vz = wz;
            scale = 1.0;
            return;
        }

        scale = (Math.Log(r * 0.0001) + 1.0) * MappingThreshold / r;
        vx = camX + dx * scale;
        vy = camY + dy * scale;
        vz = camZ + dz * scale;
    }

    /// <summary>返回映射后的双精度坐标和径向缩放比例。Returns the mapped double-precision point and radial scale.</summary>
    public static VectorLF3 MapPoint(in VectorLF3 world, in VectorLF3 cameraPos, out double scale)
    {
        MapPoint(world.x, world.y, world.z, cameraPos.x, cameraPos.y, cameraPos.z, out double x, out double y, out double z, out scale);
        return new VectorLF3(x, y, z);
    }

    /// <summary>判断世界空间包围球是否超出恒等映射范围。Tests whether the world-space bounding sphere extends beyond the identity region.</summary>
    public static bool NeedsVirtualMapping(double centerDistance, double boundingRadius)
    {
        if (double.IsNaN(centerDistance) || double.IsInfinity(centerDistance) || centerDistance < 0)
            throw new ArgumentOutOfRangeException(nameof(centerDistance), "Center distance must be finite and non-negative.");
        if (double.IsNaN(boundingRadius) || double.IsInfinity(boundingRadius) || boundingRadius < 0)
            throw new ArgumentOutOfRangeException(nameof(boundingRadius), "Bounding radius must be finite and non-negative.");
        return centerDistance + boundingRadius > MappingThreshold;
    }

    /// <summary>将顶点写入预分配的世界坐标数组，法线和切线只做旋转。Writes mapped world vertices into caller buffers and only rotates normals and tangents.</summary>
    public static void TransformVertices(Vector3[] sourceVertices, Vector3[]? sourceNormals, Vector4[]? sourceTangents,
        in VectorLF3 worldOrigin, Quaternion worldRotation, Vector3 localScale, Vector3 cameraPos,
        Vector3[] destVertices, Vector3[]? destNormals = null, Vector4[]? destTangents = null)
    {
        if (sourceVertices == null) throw new ArgumentNullException(nameof(sourceVertices));
        if (destVertices == null) throw new ArgumentNullException(nameof(destVertices));
        if (destVertices.Length != sourceVertices.Length)
            throw new ArgumentException("Destination vertex buffer must match the source length.", nameof(destVertices));
        if (destNormals != null)
        {
            if (sourceNormals == null) throw new ArgumentNullException(nameof(sourceNormals));
            if (sourceNormals.Length != sourceVertices.Length || destNormals.Length != sourceVertices.Length)
                throw new ArgumentException("Normal channels must match the vertex count.", nameof(destNormals));
        }
        else if (sourceNormals != null && sourceNormals.Length != 0 && sourceNormals.Length != sourceVertices.Length)
        {
            throw new ArgumentException("Normal channels must match the vertex count.", nameof(sourceNormals));
        }

        if (destTangents != null)
        {
            if (sourceTangents == null) throw new ArgumentNullException(nameof(sourceTangents));
            if (sourceTangents.Length != sourceVertices.Length || destTangents.Length != sourceVertices.Length)
                throw new ArgumentException("Tangent channels must match the vertex count.", nameof(destTangents));
        }
        else if (sourceTangents != null && sourceTangents.Length != 0 && sourceTangents.Length != sourceVertices.Length)
        {
            throw new ArgumentException("Tangent channels must match the vertex count.", nameof(sourceTangents));
        }

        for (int i = 0; i < sourceVertices.Length; i++)
        {
            var v = sourceVertices[i];
            var offset = Maths.QRotateLF(worldRotation, new VectorLF3((double)v.x * localScale.x,
                (double)v.y * localScale.y, (double)v.z * localScale.z));
            MapPoint(worldOrigin.x + offset.x, worldOrigin.y + offset.y, worldOrigin.z + offset.z,
                cameraPos.x, cameraPos.y, cameraPos.z, out double x, out double y, out double z, out _);
            destVertices[i] = new Vector3((float)x, (float)y, (float)z);
            if (sourceNormals != null && destNormals != null) destNormals[i] = worldRotation * sourceNormals[i];
            if (sourceTangents != null && destTangents != null)
            {
                var t = sourceTangents[i];
                var rotated = worldRotation * new Vector3(t.x, t.y, t.z);
                destTangents[i] = new Vector4(rotated.x, rotated.y, rotated.z, t.w);
            }
        }
    }

    /// <summary>计算行星或玩家坐标系下的恒星位置，缺少参考对象时返回零。Computes the star position in the planet or player frame, returning zero for missing references.</summary>
    public static VectorLF3 ComputeRelativePosition(StarData? star, PlanetData? localPlanet)
    {
        if (star == null) return default;
        if (localPlanet != null) return Maths.QInvRotateLF(localPlanet.runtimeRotation, star.uPosition - localPlanet.uPosition);
        var player = GameMain.mainPlayer;
        return player == null ? default : star.uPosition - player.uPosition;
    }

    /// <summary>按恒星的零基下标查找戴森球，缺失或越界时返回空。Looks up a sphere by zero-based star index, returning null for missing or invalid entries.</summary>
    public static DysonSphere? GetDysonSphere(GameData? gameData, StarData? star)
    {
        var spheres = gameData?.dysonSpheres;
        return spheres != null && star != null && (uint)star.index < (uint)spheres.Length ? spheres[star.index] : null;
    }

    /// <summary>创建扩大包围盒的网格副本，由调用方销毁。Creates a mesh clone with oversized bounds for the caller to destroy.</summary>
    public static Mesh CreateOversizedBoundsClone(Mesh sourceMesh, float boundsExtent = SafeBoundsExtent)
    {
        if (sourceMesh == null) throw new ArgumentNullException(nameof(sourceMesh));
        if (float.IsNaN(boundsExtent) || float.IsInfinity(boundsExtent) || boundsExtent <= 0f ||
            boundsExtent > float.MaxValue / 2f)
            throw new ArgumentOutOfRangeException(nameof(boundsExtent), boundsExtent, "Bounds extent must be finite and positive without overflowing the bounds size.");
        var clone = UnityEngine.Object.Instantiate(sourceMesh);
        clone.bounds = new Bounds(Vector3.zero, Vector3.one * (2f * boundsExtent));
        return clone;
    }

    /// <summary>创建关闭顶点动画的材质副本，由调用方销毁。Creates a material clone without vertex animation for the caller to destroy.</summary>
    public static Material CloneMaterialWithoutVertaAnim(Material sourceMaterial)
    {
        if (sourceMaterial == null) throw new ArgumentNullException(nameof(sourceMaterial));
        var clone = new Material(sourceMaterial);
        clone.DisableKeyword("_ENABLE_ANIM");
        return clone;
    }

    /// <summary>从原版缓冲区提取零基帧，保留目标切线的手性。Extracts a zero-based vanilla frame, preserving the destination tangent handedness.</summary>
    public static void BakeVertaFrame(VertaBuffer buffer, int frameIndex, Vector3[] vertices, Vector3[]? normals = null, Vector4[]? tangents = null)
    {
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (frameIndex < 0 || frameIndex >= buffer.frameCount) throw new ArgumentOutOfRangeException(nameof(frameIndex));
        int size = buffer.vertexSize, count = buffer.vertexCount;
        if (size is not (3 or 6 or 9 or 10) || size != (int)buffer.vertexType || count <= 0 ||
            buffer.frameStride != (long)count * size || buffer.data == null || buffer.data.Length != (long)buffer.frameStride * buffer.frameCount)
            throw new ArgumentException("Invalid Verta layout or missing CPU frame data.", nameof(buffer));
        if (vertices == null || vertices.Length != count || (normals != null && normals.Length != count) || (tangents != null && tangents.Length != count))
            throw new ArgumentException("Each output channel must match the Verta vertex count.");

        // VNT stores three tangent floats. The tenth VNTC float is color, never tangent.w.
        int p = frameIndex * buffer.frameStride;
        var data = buffer.data;
        for (int i = 0; i < count; i++, p += size)
        {
            vertices[i] = new Vector3(data[p], data[p + 1], data[p + 2]);
            if (size >= 6 && normals != null) normals[i] = new Vector3(data[p + 3], data[p + 4], data[p + 5]);
            if (size >= 9 && tangents != null) tangents[i] = new Vector4(data[p + 6], data[p + 7], data[p + 8], tangents[i].w);
        }
    }

    /// <summary>将指定帧烘焙到新网格，调用方负责销毁副本。Bakes one pose into a new mesh owned by the caller.</summary>
    public static Mesh BakeVertaFrame(Mesh sourceMesh, VertaBuffer buffer, int frameIndex)
    {
        if (sourceMesh == null) throw new ArgumentNullException(nameof(sourceMesh));
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (!sourceMesh.isReadable) throw new ArgumentException("Baking requires a readable source mesh.", nameof(sourceMesh));
        var vertices = new Vector3[sourceMesh.vertexCount];
        var normals = buffer.vertexSize >= 6 ? new Vector3[vertices.Length] : null;
        var tangents = buffer.vertexSize >= 9 ? sourceMesh.tangents : null;
        if (tangents != null && tangents.Length == 0)
        {
            tangents = new Vector4[vertices.Length];
            for (int i = 0; i < tangents.Length; i++) tangents[i].w = 1f;
        }
        BakeVertaFrame(buffer, frameIndex, vertices, normals, tangents);
        var clone = UnityEngine.Object.Instantiate(sourceMesh);
        clone.vertices = vertices;
        if (normals != null) clone.normals = normals;
        if (tangents != null) clone.tangents = tangents;
        clone.RecalculateBounds();
        return clone;
    }
}
