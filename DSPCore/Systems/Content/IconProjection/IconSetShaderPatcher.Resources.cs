using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DSPCore;

internal static partial class IconSetShaderPatcher
{
    internal readonly struct TargetShaderSpec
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

    internal static bool TryExtractTargetShaders(
        string resourcesPath,
        out string unityVersion,
        out int targetPlatform,
        out byte[] shaderTypeHash,
        out List<(TargetShaderSpec Spec, byte[] Bytes)> extracted, TargetShaderSpec[]? targets = null,
        Dictionary<string, long>? pathIds = null)
    {
        unityVersion = string.Empty;
        targetPlatform = 19;
        shaderTypeHash = Array.Empty<byte>();
        targets ??= TargetShaders;
        extracted = new List<(TargetShaderSpec, byte[])>(targets.Length);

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
        var shaderRanges = new List<(long Offset, int Size, long PathId)>();
        for (int i = 0; i < objectCount; i++)
        {
            Align4(fs);
            long pathId = r.ReadInt64();
            long byteStart = version >= 22 ? r.ReadInt64() : r.ReadUInt32();
            uint byteSize = r.ReadUInt32();
            int typeId = r.ReadInt32();
            if (typeId >= 0 && typeId < typeCount && typeClassIds[typeId] == 48 && byteSize > 64 && byteSize < 4 * 1024 * 1024)
            {
                shaderRanges.Add((dataOffset + byteStart, (int)byteSize, pathId));
            }
        }

        var specByName = new Dictionary<string, TargetShaderSpec>(StringComparer.Ordinal);
        var specBytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        for (int i = 0; i < targets.Length; i++)
        {
            specByName[targets[i].ShaderName] = targets[i];
            specBytes[targets[i].ShaderName] = Encoding.ASCII.GetBytes(targets[i].ShaderName);
        }

        var matched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (offset, size, pathId) in shaderRanges)
        {
            fs.Position = offset;
            byte[] objBytes = r.ReadBytes(size);
            foreach (var kv in specBytes)
            {
                if (matched.Contains(kv.Key)) continue;
                if (ContainsExactLengthPrefixedString(objBytes, kv.Value))
                {
                    matched.Add(kv.Key);
                    if (pathIds != null) pathIds[kv.Key] = pathId;
                    extracted.Add((specByName[kv.Key], objBytes));
                    break;
                }
            }

            if (matched.Count == targets.Length)
            {
                break;
            }
        }

        if (targets != TargetShaders) return matched.Count == targets.Length;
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
