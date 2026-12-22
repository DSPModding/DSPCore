using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace DSPCore;

internal static partial class IconSetShaderPatcher
{
    private static AssetBundle? activeBundle;
    private static int loadedGridCount = IconSetDxbcPatcher.VanillaGridCount;
    private static readonly Dictionary<string, Shader> PatchedShaders = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Shader> OriginalShaders = new(StringComparer.Ordinal);

    private static ConditionalWeakTable<Material, Shader> originalByMaterial = new();

    internal static int ActiveGrid => activeBundle != null && PatchedShaders.Count != 0 ? loadedGridCount : IconSetDxbcPatcher.VanillaGridCount;
    public static int PatchedShaderCount => PatchedShaders.Count;

    public static bool EnsurePatchedShaders(int gridCount)
    {
        if (gridCount <= IconSetDxbcPatcher.VanillaGridCount)
        {
            RestoreOriginalShaders();
            return true;
        }

        if (loadedGridCount == gridCount && PatchedShaders.Count > 0 && activeBundle != null)
        {
            ApplyToAllLoadedMaterials();
            return true;
        }

        AssetBundle? candidate = null;
        try
        {
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Direct3D11) return false;
            string resourcesPath = Path.Combine(Application.dataPath, "resources.assets");
            if (!File.Exists(resourcesPath))
            {
                DspCore.Logger?.LogWarning($"DSPCore IconSet expansion: resources.assets not found at '{resourcesPath}'.");
                return false;
            }

            if (!TryExtractTargetShaders(resourcesPath, out string unityVersion, out int targetPlatform, out byte[] shaderTypeHash, out var extracted))
            {
                DspCore.Logger?.LogWarning("DSPCore IconSet expansion: failed to locate target shaders in resources.assets.");
                return false;
            }

            float invGrid = 1f / gridCount;
            var patchedList = new List<(string AssetKey, byte[] ShaderBytes)>(extracted.Count);
            foreach (var (spec, rawBytes) in extracted)
            {
                byte[]? patched = IconSetDxbcPatcher.PatchSerializedShaderObject(
                    rawBytes,
                    invGrid,
                    spec.IsWarningShader,
                    spec.AllowPixelShader,
                    out int ops);
                if (patched == null || ops <= 0)
                {
                    DspCore.Logger?.LogWarning($"DSPCore IconSet expansion: shader '{spec.ShaderName}' did not produce patched DXBC ops.");
                    return false;
                }

                patchedList.Add((spec.ShaderName, patched));
            }

            byte[] bundleBytes = IconSetDxbcPatcher.BuildUncompressedUnityFsBundle(
                unityVersion,
                targetPlatform,
                shaderTypeHash,
                patchedList, gridCount);

            candidate = AssetBundle.LoadFromMemory(bundleBytes);
            if (candidate == null)
            {
                DspCore.Logger?.LogWarning("DSPCore IconSet expansion: AssetBundle.LoadFromMemory returned null.");
                return false;
            }

            var nextShaders = new Dictionary<string, Shader>(StringComparer.Ordinal);
            foreach (var (assetKey, _) in patchedList)
            {
                var shader = candidate.LoadAsset<Shader>(assetKey);
                if (shader == null || !shader.isSupported)
                {
                    DspCore.Logger?.LogWarning($"DSPCore IconSet expansion: loaded shader '{assetKey}' is null or unsupported.");
                    return false;
                }

                nextShaders[assetKey] = shader;
            }

            RestoreOriginalShaders();
            activeBundle = candidate;
            candidate = null;
            loadedGridCount = gridCount;
            PatchedShaders.Clear();
            foreach (var kv in nextShaders)
            {
                PatchedShaders[kv.Key] = kv.Value;
            }

            ApplyToAllLoadedMaterials();
            return true;
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore IconSet expansion shader patching failed: {ex.Message}");
            return false;
        }
        finally
        {
            if (candidate != null) candidate.Unload(true);
        }
    }

    public static void ApplyToAllLoadedMaterials()
    {
        if (PatchedShaders.Count == 0)
        {
            return;
        }

        var materials = Resources.FindObjectsOfTypeAll<Material>();
        for (int i = 0; i < materials.Length; i++)
        {
            TryApplyToMaterial(materials[i]);
        }

        var builtin = Configs.builtin;
        if (builtin != null)
        {
            TryApplyToMaterial(builtin.cargoMat);
            TryApplyToMaterial(builtin.trashMat);
            TryApplyToMaterial(builtin.trashMatHighlight);
            TryApplyToMaterial(builtin.entitySignMat);
            TryApplyToMaterial(builtin.warningBatchMat);
            ApplyToMaterialArray(builtin.markerEffectMats);
            ApplyToMaterialArray(builtin.markerStarmapMats);
            ApplyToMaterialArray(builtin.markerSceneUIMats);
        }
    }

    public static void TryApplyToMaterial(Material? material)
    {
        if (material == null || material.shader == null || PatchedShaders.Count == 0)
        {
            return;
        }

        string name = material.shader.name;
        if (string.IsNullOrEmpty(name) || !PatchedShaders.TryGetValue(name, out var patched))
        {
            return;
        }

        if (ReferenceEquals(material.shader, patched))
        {
            return;
        }

        if (!OriginalShaders.ContainsKey(name))
        {
            OriginalShaders[name] = material.shader;
        }

        originalByMaterial.Remove(material);
        originalByMaterial.Add(material, material.shader);
        int queue = material.renderQueue;
        material.shader = patched;
        material.renderQueue = queue;
    }

    public static void RestoreOriginalShaders()
    {
        if (OriginalShaders.Count > 0)
        {
            var materials = Resources.FindObjectsOfTypeAll<Material>();
            for (int i = 0; i < materials.Length; i++)
            {
                var mat = materials[i];
                if (mat == null || mat.shader == null) continue;
                var current = mat.shader;
                if (!PatchedShaders.TryGetValue(current.name, out var patched) || current != patched) continue;
                // 直接修改过的材质按实例恢复；由游戏克隆的材质才回退到名称查找。
                if (!originalByMaterial.TryGetValue(mat, out var orig) || orig == null)
                    OriginalShaders.TryGetValue(current.name, out orig);
                if (orig != null)
                {
                    int queue = mat.renderQueue;
                    mat.shader = orig;
                    mat.renderQueue = queue;
                }
            }
            OriginalShaders.Clear();
            originalByMaterial = new ConditionalWeakTable<Material, Shader>();
        }

        UnloadActiveBundle();
        loadedGridCount = IconSetDxbcPatcher.VanillaGridCount;
        PatchedShaders.Clear();
    }

    private static void ApplyToMaterialArray(Material[]? materials)
    {
        if (materials == null) return;
        for (int i = 0; i < materials.Length; i++)
        {
            TryApplyToMaterial(materials[i]);
        }
    }

    private static void UnloadActiveBundle()
    {
        if (activeBundle != null)
        {
            try
            {
                activeBundle.Unload(true);
            }
            catch
            {
                // Ignore teardown unload errors.
            }
            activeBundle = null;
        }
    }
}
