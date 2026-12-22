using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DSPCore;

internal static class VeinShader
{
    private static readonly IconSetShaderPatcher.TargetShaderSpec[] Targets =
    {
        new("VF Shaders/Forward/PBR Standard Vein Metal"),
        new("VF Shaders/Forward/PBR Standard Vein Stone"),
        new(VeinShaderPrograms.Outline)
    };
    private static readonly Dictionary<Material, (Shader Previous, Shader Applied)> Original = new();
    private static AssetBundle? bundle;

    internal static void Apply()
    {
        if (bundle != null) return;
        AssetBundle? candidate = null;
        try
        {
            var paths = new Dictionary<string, long>();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 ||
                !IconSetShaderPatcher.TryExtractTargetShaders(Path.Combine(Application.dataPath, "resources.assets"),
                    out var version, out var platform, out var hash, out var sources, Targets, paths))
                throw new NotSupportedException("The vanilla DX11 vein shaders are unavailable.");
            var palette = new Color[64];
            for (int i = 15; i < palette.Length; i++)
            {
                if (VeinRuntime.ShaderColor(i) is not Color32 color) continue;
                Color tint = color;
                palette[i] = QualitySettings.activeColorSpace == ColorSpace.Linear ? tint.linear : tint;
                palette[i].a = 1;
            }
            var shaders = new List<(string, byte[])>();
            foreach (var (spec, source) in sources)
            {
                if (spec.ShaderName == VeinShaderPrograms.Outline)
                {
                    shaders.Insert(0, (spec.ShaderName, source));
                    continue;
                }
                var bytes = IconSetDxbcPatcher.PatchSerializedShaderObject(source, 0, false, false, out _,
                    chunk => VeinShaderPrograms.Rewrite(chunk, palette, spec.ShaderName == Targets[0].ShaderName));
                shaders.Add((spec.ShaderName, VeinShaderPrograms.BindOutline(
                    bytes ?? throw new InvalidDataException(spec.ShaderName), paths[VeinShaderPrograms.Outline])));
            }
            candidate = AssetBundle.LoadFromMemory(IconSetDxbcPatcher.BuildUncompressedUnityFsBundle(version, platform, hash,
                shaders, bundleId: "CAB-dspcore-veins"));
            if (candidate == null) throw new InvalidDataException("Cannot load the vein shader bundle.");
            var replacements = new Dictionary<string, Shader>();
            foreach (var (name, _) in shaders)
            {
                var shader = candidate.LoadAsset<Shader>(name);
                if (shader == null || !shader.isSupported) throw new InvalidDataException(name);
                if (name == VeinShaderPrograms.Outline) continue;
                if (shader.passCount < 4) throw new InvalidDataException("Missing vein highlight pass: " + name);
                replacements.Add(name, shader);
            }
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material == null || material.shader == null || !replacements.TryGetValue(material.shader.name, out var shader)) continue;
                Original.Add(material, (material.shader, shader));
                material.shader = shader;
            }
            if (Original.Count == 0) throw new InvalidOperationException("No loaded vein materials.");
            bundle = candidate;
        }
        catch (Exception ex)
        {
            Restore();
            if (candidate != null) candidate.Unload(true);
            DspCore.Logger?.LogWarning($"DSPCore kept vanilla vein shading: {ex.Message}");
        }
    }

    internal static void Restore()
    {
        foreach (var pair in Original)
            if (pair.Key != null && pair.Key.shader == pair.Value.Applied) pair.Key.shader = pair.Value.Previous;
        Original.Clear();
        if (bundle != null) bundle.Unload(true);
        bundle = null;
    }
}
