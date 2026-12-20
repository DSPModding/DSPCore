using System;
using DSPCore;
using UnityEngine;

internal static class FramePresetExample
{
    internal static void Register(ModContext mod, int nodeProto, int frameProto,
        Func<DysonSphere, (float Radius, float Speed, Vector3 A, Vector3 B)> plan,
        Action<DysonSphere> draw, Action<DysonSphere> open)
    {
        mod.RegisterMegaStructure(new MegaStructureDescriptor("frame", "frame.name")
        {
            RocketItemIds = new[] { 1503 },
            SailItemIds = new[] { 1501 },
            BuildPreset = sphere =>
            {
                var shape = plan(sphere);
                var layer = sphere.AddLayer(shape.Radius, Quaternion.identity, shape.Speed)
                    ?? throw new InvalidOperationException("No layer available");
                int a = layer.NewDysonNode(nodeProto, shape.A);
                int b = layer.NewDysonNode(nodeProto, shape.B);
                if (a <= 0 || b <= 0 || a == b || layer.NewDysonFrame(frameProto, a, b, false) <= 0)
                    throw new InvalidOperationException("Frame construction plan failed");
            },
            OnDraw = draw,
            OpenEditor = open,
            FormatPowerLabels = _ => new MegaStructurePowerLabels { Label1 = "Nodes" },
            FormatPowerValues = sphere => new MegaStructurePowerValues(Value1: sphere.totalNodeCount.ToString())
        });
    }
}
