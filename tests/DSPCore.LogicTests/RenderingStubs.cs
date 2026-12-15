using UnityEngine;

namespace DSPCore
{
    public readonly record struct VectorLF3(double x, double y, double z)
    {
        public static VectorLF3 operator -(VectorLF3 a, VectorLF3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static implicit operator Vector3(VectorLF3 v) => new((float)v.x, (float)v.y, (float)v.z);
    }

    public static class Maths
    {
        public static VectorLF3 QRotateLF(Quaternion q, VectorLF3 v)
        {
            double x = 2 * (q.y * v.z - q.z * v.y), y = 2 * (q.z * v.x - q.x * v.z), z = 2 * (q.x * v.y - q.y * v.x);
            return new(v.x + q.w * x + q.y * z - q.z * y, v.y + q.w * y + q.z * x - q.x * z, v.z + q.w * z + q.x * y - q.y * x);
        }
        public static VectorLF3 QInvRotateLF(Quaternion q, VectorLF3 v) => QRotateLF(new(-q.x, -q.y, -q.z, q.w), v);
    }

    public enum VertType { V = 3, VN = 6, VNT = 9, VNTC = 10 }
    public sealed class VertaBuffer
    {
        public VertType vertexType;
        public int vertexSize, vertexCount, frameCount, frameStride;
        public float[] data = [];
    }
}

namespace UnityEngine
{
    public readonly record struct Vector3(float x, float y, float z)
    {
        public static Vector3 zero => default;
        public static Vector3 one => new(1, 1, 1);
        public static Vector3 operator *(Vector3 v, float scale) => new(v.x * scale, v.y * scale, v.z * scale);
    }
    public record struct Vector4(float x, float y, float z, float w);
    public readonly record struct Quaternion(float x, float y, float z, float w)
    {
        public static Quaternion identity => new(0, 0, 0, 1);
        public static Vector3 operator *(Quaternion q, Vector3 v) => DSPCore.Maths.QRotateLF(q, new(v.x, v.y, v.z));
    }
    public readonly record struct Matrix4x4(Vector3 Origin, Quaternion Rotation, Vector3 Scale)
    {
        public static Matrix4x4 TRS(Vector3 origin, Quaternion rotation, Vector3 scale) => new(origin, rotation, scale);
        public static Matrix4x4 identity => new(default, Quaternion.identity, Vector3.one);
    }
    public readonly record struct Bounds(Vector3 center, Vector3 size);
    public sealed class Mesh : Object
    {
        private Vector3[] positions = [], directions = [];
        private Vector4[] tangentData = [];
        public Vector3[] vertices { get => (Vector3[])positions.Clone(); set => positions = value; }
        public Vector3[] normals { get => (Vector3[])directions.Clone(); set => directions = value; }
        public Vector4[] tangents { get => (Vector4[])tangentData.Clone(); set => tangentData = value; }
        public Bounds bounds;
        public bool Dynamic;
        public bool isReadable = true;
        public int vertexCount => positions.Length;
        public void MarkDynamic() => Dynamic = true;
        public void RecalculateBounds() { }
    }
    public sealed class MaterialPropertyBlock { }
    public sealed class Camera : Object { }
    public static class Graphics
    {
        public static Mesh LastMesh = null!;
        public static Matrix4x4 LastMatrix;
        public static void DrawMesh(Mesh mesh, Matrix4x4 matrix, Material material, int layer, Camera? camera, int submesh, MaterialPropertyBlock? block)
        {
            LastMesh = mesh;
            LastMatrix = matrix;
        }
    }
}
