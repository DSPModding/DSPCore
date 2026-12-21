using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace DSPCore;

internal static class IconSetShaderPatcher
{
    private readonly struct TargetShaderSpec
    {
        public readonly string ShaderName;
        public readonly bool IsWarningShader;
        public readonly bool AllowPixelShader;

        public TargetShaderSpec(string shaderName, bool isWarningShader = false, bool allowPixelShader = false)
        {
            ShaderName = shaderName;
            IsWarningShader = isWarningShader;
            AllowPixelShader = allowPixelShader;
        }
    }

    private static readonly TargetShaderSpec[] TargetShaders =
    {
        new("VF Shaders/Batching/Cargo Instancing"),
        new("VF Shaders/Batching/Trash Instancing"),
        new("VF Shaders/Batching/Trash Instancing Highlight"),
        new("VF Shaders/Batching/Entity Sign Batch", allowPixelShader: true),
        new("VF Shaders/Batching/Warning Batch", isWarningShader: true, allowPixelShader: true),
        new("UI Ex/Marker Scene UI"),
        new("VF Shaders/Forward/Logistic Drone Effect Instancing"),
        new("VF Shaders/Forward/Logistic Ship Effect Instancing")
    };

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

    private static bool TryExtractTargetShaders(
        string resourcesPath,
        out string unityVersion,
        out int targetPlatform,
        out byte[] shaderTypeHash,
        out List<(TargetShaderSpec Spec, byte[] Bytes)> extracted)
    {
        unityVersion = string.Empty;
        targetPlatform = 19;
        shaderTypeHash = Array.Empty<byte>();
        extracted = new List<(TargetShaderSpec, byte[])>(TargetShaders.Length);

        using var fs = File.OpenRead(resourcesPath);
        using var r = new BinaryReader(fs, Encoding.UTF8, leaveOpen: true);

        ReadBE32(r); // metaSize32
        ReadBE32(r); // fileSize32
        uint version = ReadBE32(r);
        uint dataOffset32 = ReadBE32(r);
        r.ReadBytes(4); // endian + reserved

        long dataOffset = dataOffset32;
        if (version >= 22)
        {
            ReadBE32(r); // metaSize
            ReadBE64(r); // fileSize64
            dataOffset = ReadBE64(r);
            ReadBE64(r); // unknown
        }

        unityVersion = ReadCString(r);
        targetPlatform = r.ReadInt32();
        bool enableTypeTree = r.ReadByte() != 0;
        if (enableTypeTree)
        {
            return false;
        }

        int typeCount = r.ReadInt32();
        var typeClassIds = new int[typeCount];
        for (int i = 0; i < typeCount; i++)
        {
            int classId = r.ReadInt32();
            r.ReadBytes(3); // isStripped + scriptTypeIndex
            if (classId == 114)
            {
                r.ReadBytes(16); // script hash
            }

            byte[] hash = r.ReadBytes(16);
            typeClassIds[i] = classId;
            if (classId == 48 && shaderTypeHash.Length == 0)
            {
                shaderTypeHash = hash;
            }
        }

        if (shaderTypeHash.Length != 16)
        {
            return false;
        }

        int objectCount = r.ReadInt32();
        var shaderRanges = new List<(long Offset, int Size)>();
        for (int i = 0; i < objectCount; i++)
        {
            Align4(fs);
            r.ReadInt64(); // pathId
            long byteStart = version >= 22 ? r.ReadInt64() : r.ReadUInt32();
            uint byteSize = r.ReadUInt32();
            int typeId = r.ReadInt32();
            if (typeId >= 0 && typeId < typeCount && typeClassIds[typeId] == 48 && byteSize > 64 && byteSize < 4 * 1024 * 1024)
            {
                shaderRanges.Add((dataOffset + byteStart, (int)byteSize));
            }
        }

        var specByName = new Dictionary<string, TargetShaderSpec>(StringComparer.Ordinal);
        var specBytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        for (int i = 0; i < TargetShaders.Length; i++)
        {
            specByName[TargetShaders[i].ShaderName] = TargetShaders[i];
            specBytes[TargetShaders[i].ShaderName] = Encoding.ASCII.GetBytes(TargetShaders[i].ShaderName);
        }

        var matched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (offset, size) in shaderRanges)
        {
            fs.Position = offset;
            byte[] objBytes = r.ReadBytes(size);
            foreach (var kv in specBytes)
            {
                if (matched.Contains(kv.Key)) continue;
                if (ContainsExactLengthPrefixedString(objBytes, kv.Value))
                {
                    matched.Add(kv.Key);
                    extracted.Add((specByName[kv.Key], objBytes));
                    break;
                }
            }

            if (matched.Count == TargetShaders.Length)
            {
                break;
            }
        }

        // Require at least the 4 core world shaders (Cargo, Trash, EntitySign, Warning) to succeed.
        return matched.Contains("VF Shaders/Batching/Cargo Instancing")
            && matched.Contains("VF Shaders/Batching/Trash Instancing")
            && matched.Contains("VF Shaders/Batching/Entity Sign Batch")
            && matched.Contains("VF Shaders/Batching/Warning Batch");
    }

    private static bool ContainsExactLengthPrefixedString(byte[] haystack, byte[] needle)
    {
        int nLen = needle.Length;
        int limit = haystack.Length - nLen - 4;
        for (int i = 0; i <= limit; i += 4)
        {
            if (BitConverter.ToInt32(haystack, i) != nLen) continue;
            bool eq = true;
            for (int j = 0; j < nLen; j++)
            {
                if (haystack[i + 4 + j] != needle[j])
                {
                    eq = false;
                    break;
                }
            }
            if (eq) return true;
        }

        return false;
    }

    private static uint ReadBE32(BinaryReader r)
    {
        byte[] b = r.ReadBytes(4);
        return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
    }

    private static long ReadBE64(BinaryReader r)
    {
        byte[] b = r.ReadBytes(8);
        ulong v = 0;
        for (int i = 0; i < 8; i++) v = (v << 8) | b[i];
        return (long)v;
    }

    private static string ReadCString(BinaryReader r)
    {
        var bytes = new List<byte>(32);
        byte b;
        while ((b = r.ReadByte()) != 0) bytes.Add(b);
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private static void Align4(Stream s)
    {
        long mod = s.Position & 3;
        if (mod != 0) s.Position += 4 - mod;
    }
}
