using System;
using UnityEngine;
using static DSPCore.StellarVirtualMapping;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void StellarMappingTests()
    {
        static double Depth(double r) => MapPoint(new VectorLF3(r, 0, 0), default, out _).x;
        foreach (double r in new[] { 0, 9999, 10000 })
        {
            MapPoint(r + 123, 4, 5, 123, 4, 5, out var x, out var y, out var z, out var s);
            Equal((r + 123, 4d, 5d, 1d), (x, y, z, s), "identity including threshold");
        }
        False(NeedsVirtualMapping(9000, 1000), "entire sphere within identity region");
        True(NeedsVirtualMapping(9000.01, 1000), "sphere straddles boundary");
        MapPoint(40123, 30200, -9970, 123, 200, 30, out var vx, out var vy, out var vz, out var scale);
        True(Math.Abs((vx - 123) / 40000 - scale) < 1e-14 && Math.Abs((vy - 200) / 30000 - scale) < 1e-14 &&
            Math.Abs((vz - 30) / -10000 - scale) < 1e-14, "collinear with offset camera");
        True(Math.Abs(Depth(40000) - 23862.94361119891) < 1e-9, "1 AU");
        True(Math.Abs(Depth(160000) - 37725.88722239781) < 1e-9, "4 AU");
        True(Math.Abs(Depth(2000000) - 62983.17366548036) < 1e-9, "50 AU");
        double previous = 0;
        foreach (double r in new[] { 9999, 10000, 10001, 32000, 36000, 40000, 44000, 48000, 152000, 156000, 160000, 164000, 168000, 2000000 })
        {
            True(Depth(r) > previous, "strict depth ordering across both Dyson shells");
            previous = Depth(r);
        }

        var game = GameMain.data = new GameData { dysonSpheres = [new(), new()], mainPlayer = new Player { uPosition = new(1e12, 0, 0) } };
        var star = new StarData { id = 1, index = 0, uPosition = new(1e12 + 0.25, 2, 3) };
        Equal(game.dysonSpheres[0], GetDysonSphere(game, star), "index instead of id");
        star.index = 1;
        star.id = 2;
        Equal(game.dysonSpheres[1], GetDysonSphere(game, star), "last star");
        star.index = -1;
        True(GetDysonSphere(game, star) == null && GetDysonSphere(null, star) == null, "missing sphere");
        Equal(new VectorLF3(.25, 2, 3), ComputeRelativePosition(star, null), "space position");
        var rotation = new Quaternion(0, 0, 1, 0);
        var planet = new PlanetData { uPosition = new(1e12, 0, 0), runtimeRotation = rotation };
        Equal(new VectorLF3(-.25, -2, 3), ComputeRelativePosition(star, planet), "planet rotation and double precision");
        var source = new Mesh { vertices = [new(2, 0, 0)], normals = [new(0, 1, 0)], tangents = [new(1, 0, 0, -1)] };
        var origin = new VectorLF3(40204, 12, 5);
        var camera = new Vector3(200, 12, 5);
        var material = new Material();
        var clone = CloneMaterialWithoutVertaAnim(material);
        True(material.Animated && !clone.Animated, "material isolation");
        using var renderer = new VirtualMappedMesh(source);
        renderer.Draw(clone, new VectorLF3(20, 0, 0), rotation, Vector3.one, camera, 100);
        var near = Graphics.LastMesh;
        True(!near.Dynamic && near != source && Graphics.LastMatrix.Origin.x == 20, "static clone with TRS");
        Equal(default, source.bounds, "shared bounds unchanged");
        Equal(SafeBoundsExtent * 2, near.bounds.size.x, "clone bounds");
        var localScale = new Vector3(2, 3, 4);
        renderer.Draw(clone, origin, rotation, localScale, camera, 100);
        var far = Graphics.LastMesh;
        True(far.Dynamic && far != near && Graphics.LastMatrix == Matrix4x4.identity, "dynamic world submission");
        Equal(new Vector3((float)(200 + Depth(40000)), 12, 5), far.vertices[0], "offset camera and scaled vertex");
        Equal(new Vector3(0, -1, 0), far.normals[0], "pure rotation normal");
        Equal(new Vector4(-1, 0, 0, -1), far.tangents[0], "tangent handedness");
        renderer.Draw(clone, new VectorLF3(-39796, 12, 5), rotation, localScale, camera, 100);
        Equal(new Vector3((float)(200 - 23862.94361119891), 12, 5), Graphics.LastMesh.vertices[0], "opposite shell uses the original vertex instead of projecting the prior draw again");
        Equal(new Vector3(2, 0, 0), source.vertices[0], "shared mesh stays reusable across cameras");
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            renderer.Draw(clone, origin, rotation, localScale, camera, 100);
            renderer.Draw(clone, default, rotation, localScale, camera, 100);
        }
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "steady draw paths");
        True(ReferenceEquals(near, Graphics.LastMesh), "returning to near space uses the static mesh");
        Equal(new Vector3(2, 0, 0), near.vertices[0], "far projection never overwrites near geometry");
        renderer.Dispose();
        Equal(far, UnityEngine.Object.LastDestroyed, "dynamic clone destroyed");
        Reject<ObjectDisposedException>(() => renderer.Draw(clone, origin, rotation, localScale, camera, 100));
    }

    private static void VertaFrameTests()
    {
        foreach (int size in new[] { 3, 6, 9, 10 })
        {
            var frame = new VertaBuffer { vertexType = (VertType)size, vertexSize = size, vertexCount = 2,
                frameCount = 2, frameStride = 2 * size, data = new float[4 * size] };
            for (int i = 0; i < frame.data.Length; i++) frame.data[i] = i;
            var mesh = new Mesh { vertices = [default, default], normals = [default, default], tangents = [default, new(0, 0, 0, -1)] };
            var baked = BakeVertaFrame(mesh, frame, 1);
            var initial = BakeVertaFrame(mesh, frame, 0);
            Equal(new Vector3(0, 1, 2), initial.vertices[0], "rewind returns the first frame");
            Equal(new Vector3(2 * size, 2 * size + 1, 2 * size + 2), baked.vertices[0], "rewind leaves the last baked frame intact");
            int p = 3 * size;
            Equal(new Vector3(p, p + 1, p + 2), baked.vertices[1], "frame and vertex strides");
            if (size >= 6) Equal(new Vector3(p + 3, p + 4, p + 5), baked.normals[1], "normal offset");
            if (size >= 9) Equal(new Vector4(p + 6, p + 7, p + 8, -1), baked.tangents[1], "tangent ignores color");
            Equal(default, mesh.vertices[1], "bake leaves source intact");
            Reject<ArgumentOutOfRangeException>(() => BakeVertaFrame(mesh, frame, 2));
            frame.data = [];
            Reject<ArgumentException>(() => BakeVertaFrame(mesh, frame, 0));
        }
    }

    private static void StellarMappingValidationTests()
    {
        var vertices = new[] { new Vector3(1, 0, 0) };
        var dest = new Vector3[1];
        Reject<ArgumentNullException>(() => TransformVertices(null!, null, null, default, Quaternion.identity, Vector3.one, default, dest));
        Reject<ArgumentNullException>(() => TransformVertices(vertices, null, null, default, Quaternion.identity, Vector3.one, default, null!));
        Reject<ArgumentException>(() => TransformVertices(new[] { new Vector3(1, 0, 0), new Vector3(2, 0, 0) }, null, null, default, Quaternion.identity, Vector3.one, default, dest));
        Reject<ArgumentException>(() => TransformVertices(vertices, new[] { Vector3.one }, null, default, Quaternion.identity, Vector3.one, default, dest, new[] { Vector3.one, Vector3.one }));
        Reject<ArgumentException>(() => TransformVertices(vertices, null, new[] { new Vector4(1, 0, 0, 1) }, default, Quaternion.identity, Vector3.one, default, dest, null, new[] { new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1) }));

        Equal(default, dest[0], "invalid channel sizes fail before writing any position");
        TransformVertices(vertices, null, null, new VectorLF3(4, 5, 6), Quaternion.identity, Vector3.one, default, dest);
        Equal(new Vector3(5, 5, 6), dest[0], "caller can reuse the same destination after rejection");
        Reject<ArgumentOutOfRangeException>(() => NeedsVirtualMapping(double.NaN, 0));
        Reject<ArgumentOutOfRangeException>(() => NeedsVirtualMapping(0, double.NaN));
        Reject<ArgumentOutOfRangeException>(() => NeedsVirtualMapping(0, -1));
        Reject<ArgumentOutOfRangeException>(() => NeedsVirtualMapping(-1, 0));
        Reject<ArgumentOutOfRangeException>(() => NeedsVirtualMapping(double.PositiveInfinity, 0));
        Reject<ArgumentOutOfRangeException>(() => NeedsVirtualMapping(0, double.PositiveInfinity));

        var mesh = new Mesh { vertices = [default] };
        foreach (var extent in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue })
        {
            Reject<ArgumentOutOfRangeException>(() => CreateOversizedBoundsClone(mesh, extent));
        }

        var frame = new VertaBuffer { vertexType = VertType.V, vertexSize = 3, vertexCount = 1, frameCount = 1, frameStride = 3, data = new float[3] };
        mesh.isReadable = false;
        Reject<ArgumentException>(() => BakeVertaFrame(mesh, frame, 0));
    }
}
