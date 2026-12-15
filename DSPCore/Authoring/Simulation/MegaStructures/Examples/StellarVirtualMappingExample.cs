using System;
using DSPCore;
using UnityEngine;

internal sealed class StellarVirtualMappingExample : IDisposable
{
    private readonly VirtualMappedMesh part;
    private readonly Material material;

    internal StellarVirtualMappingExample(Mesh source, Material shared, VertaBuffer? animation = null)
    {
        var pose = animation == null ? source : StellarVirtualMapping.BakeVertaFrame(source, animation, animation.frameCount - 1);
        try { part = new VirtualMappedMesh(pose); }
        finally { if (pose != source) UnityEngine.Object.Destroy(pose); }
        material = StellarVirtualMapping.CloneMaterialWithoutVertaAnim(shared);
    }

    internal void Draw(StarData star, double radius)
    {
        var camera = GameCamera.main;
        if (camera == null || StellarVirtualMapping.GetDysonSphere(GameMain.data, star) == null) return;
        var planet = GameMain.localPlanet;
        var origin = StellarVirtualMapping.ComputeRelativePosition(star, planet);
        var rotation = planet == null ? Quaternion.identity : Quaternion.Inverse(planet.runtimeRotation);
        part.Draw(material, origin, rotation, Vector3.one, camera.transform.position, radius, camera: camera);
    }

    /// <summary>释放绘制实例和专用材质。Releases the renderer and its private material.</summary>
    public void Dispose()
    {
        part.Dispose();
        UnityEngine.Object.Destroy(material);
    }
}
