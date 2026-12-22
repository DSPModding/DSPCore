using System;
using System.IO;
using UnityEngine;

namespace DSPCore
{
    internal static class VeinShader
    {
        internal static void Apply() { }
    }
}

namespace DSPCore.LogicTests
{
    internal static partial class Program
    {
        private static void VerifyVeinShaders(string folder)
        {
            var colors = new Color[64];
            colors[15] = new Color(0.4f, 0.6f, 0.8f, 1f);
            var targets = new[] { new IconSetShaderPatcher.TargetShaderSpec("VF Shaders/Forward/PBR Standard Vein Metal"),
                new IconSetShaderPatcher.TargetShaderSpec("VF Shaders/Forward/PBR Standard Vein Stone"),
                new IconSetShaderPatcher.TargetShaderSpec(VeinShaderPrograms.Outline) };
            var paths = new System.Collections.Generic.Dictionary<string, long>();
            True(IconSetShaderPatcher.TryExtractTargetShaders(Path.Combine(folder, "resources.assets"), out _, out _, out _,
                out var sources, targets, paths), "both shipped shaders and the outline must exist");
            long outline = paths[VeinShaderPrograms.Outline];
            foreach (var (spec, source) in sources)
            {
                if (spec.ShaderName == VeinShaderPrograms.Outline) continue;
                string name = spec.ShaderName.Split(' ')[^1];
                var updated = IconSetDxbcPatcher.PatchSerializedShaderObject(source, 0, false, false, out int changes, chunk =>
                {
                    Reject<InvalidDataException>(() => VeinShaderPrograms.Rewrite(chunk[..^1], colors, name == "Metal"));
                    var patched = VeinShaderPrograms.Rewrite(chunk, colors, name == "Metal");
                    Equal(BitConverter.ToInt32(chunk), BitConverter.ToInt32(patched), "subprogram count");
                    int replaced = 0;
                    for (int i = 0; i < BitConverter.ToInt32(chunk); i++)
                    {
                        int entry = 4 + i * 12;
                        int before = BitConverter.ToInt32(chunk, entry);
                        int length = BitConverter.ToInt32(chunk, entry + 4);
                        int after = BitConverter.ToInt32(patched, entry);
                        int nextLength = BitConverter.ToInt32(patched, entry + 4);
                        if (length == nextLength)
                            True(chunk.AsSpan(before, length).SequenceEqual(patched.AsSpan(after, length)), "unrelated variant unchanged");
                        else
                        {
                            int table = patched.AsSpan(after, nextLength).IndexOf(new byte[] { 0x35, 0x18, 0, 0, 2, 1, 0, 0 });
                            True(table >= 0, "immediate palette declaration");
                            Equal(0.6f, BitConverter.ToSingle(patched, after + table + 8 + 15 * 16 + 4), "custom green channel");
                            Equal(0f, BitConverter.ToSingle(patched, after + table + 8 + 14 * 16 + 12), "vanilla uses original material");
                            replaced++;
                        }
                    }
                    Equal(18, replaced, "forward and deferred color variants");
                    return patched;
                });
                True(updated != null && updated.Length > source.Length && changes > 0, name + " shader was patched");
                Reject<InvalidDataException>(() => VeinShaderPrograms.BindOutline(updated!, outline + 1));
                var bound = VeinShaderPrograms.BindOutline(updated!, outline);
                Equal(2L, BitConverter.ToInt64(bound, bound.Length - 40), "UsePass resolves to the first bundled asset");
                Equal(outline, BitConverter.ToInt64(source, source.Length - 40), "original dependency remains unchanged");
                Console.WriteLine("[PASS] " + name + " vein palette");
            }
        }
    }
}
