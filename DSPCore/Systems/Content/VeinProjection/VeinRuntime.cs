using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

internal static class VeinRuntime
{
    private static readonly Color32[] VanillaColors =
    {
        new Color(0.538f, 0.538f, 0.538f), // 0 Default
        new Color(0.288f, 0.587f, 0.858f), // 1 Iron
        new Color(1.000f, 0.490f, 0.307f), // 2 Copper
        new Color(0.214f, 0.745f, 0.531f), // 3 Silicium
        new Color(1.000f, 1.000f, 1.000f), // 4 Titanium
        new Color(0.483f, 0.461f, 0.444f), // 5 Stone
        new Color(0.113f, 0.130f, 0.140f), // 6 Coal
        new Color(0.000f, 0.000f, 0.000f), // 7 Oil
        new Color(1.000f, 1.000f, 1.000f), // 8 Fireice
        new Color(0.489f, 0.601f, 0.745f), // 9 Diamond
        new Color(0.091f, 0.377f, 0.217f), // 10 Fractal
        new Color(0.538f, 0.613f, 0.078f), // 11 Crysrub
        new Color(0.575f, 0.270f, 0.830f), // 12 Grat
        new Color(0.571f, 0.708f, 0.647f), // 13 Bamboo
        new Color(0.349f, 0.222f, 0.247f), // 14 Mag
    };

    private static volatile bool customVeinsApplied;
    private static volatile int activeVeinTypeCount = VeinRegistry.VanillaVeinTypeCount;
    private static Color32[] activeVeinColors = (Color32[])VanillaColors.Clone();
    private static Texture2D? generatedColorTexture;
    private static readonly System.Reflection.FieldInfo? SandboxVeinProtosField =
        HarmonyLib.AccessTools.Field(typeof(UISandboxMenu), "veinProtos");

    public static bool HasCustomVeins => customVeinsApplied;

    public static int GetVeinTypeCount() => customVeinsApplied ? activeVeinTypeCount : VeinRegistry.VanillaVeinTypeCount;

    /// <summary>无锁读取当前生效的矿脉枚举上限，供 UI 枚举循环使用。Reads the currently active vein enum bound without locking for UI enum loops.</summary>
    public static int GetActiveVeinTypeCount() => customVeinsApplied ? activeVeinTypeCount : DspCore.Veins.PublishedTypeCount;

    internal static int GetMiningItem(VeinProto? vein) => vein?.MiningItem ?? 0;

    public static void Apply()
    {
        var allocated = DspCore.Veins.GetAllocated();
        if (allocated.Count == 0)
        {
            customVeinsApplied = false;
            activeVeinTypeCount = VeinRegistry.VanillaVeinTypeCount;
            activeVeinColors = (Color32[])VanillaColors.Clone();
            return;
        }

        var veinsSet = LDB.veins;
        if (veinsSet?.dataArray == null)
        {
            return;
        }

        var existingById = new Dictionary<int, VeinProto>();
        var list = new List<VeinProto>(veinsSet.dataArray.Length + allocated.Count);
        for (int i = 0; i < veinsSet.dataArray.Length; i++)
        {
            var existing = veinsSet.dataArray[i];
            if (existing == null) continue;
            existingById[existing.ID] = existing;
            list.Add(existing);
        }

        int maxId = VeinRegistry.VanillaVeinTypeCount - 1;
        foreach (var (veinId, desc) in allocated)
        {
            if (veinId > maxId) maxId = veinId;
            if (!existingById.TryGetValue(veinId, out var proto))
            {
                proto = new VeinProto { ID = veinId };
                list.Add(proto);
                existingById[veinId] = proto;
            }

            proto.ID = veinId;
            proto.Name = desc.Name;
            proto.Description = desc.Description;
            proto.IconPath = desc.IconPath;
            proto.IconTag = desc.IconTag;
            proto.MiningItem = desc.MiningItemId;
            proto.MiningEffect = desc.MiningEffect;
            proto.ModelIndex = desc.ModelIndex;
            proto.ModelCount = Math.Max(1, desc.ModelCount);
            proto.MiningTime = Math.Max(1, desc.MiningTime);
            proto.MiningAudio = desc.MiningAudio;
            proto.CircleRadius = desc.CircleRadius;
            proto.MinerBaseModelIndex = desc.MinerBaseModelIndex;
            proto.MinerCircleModelIndex = desc.MinerCircleModelIndex;

            try
            {
                desc.Configure?.Invoke(proto);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(desc.OwnerModGuid, ex, new ErrorDiagnosticContext(ProtoId: veinId, Note: $"Vein Configure failed: {desc.Id}"));
            }
        }

        list.Sort((a, b) => a.ID.CompareTo(b.ID));
        veinsSet.dataArray = list.ToArray();
        veinsSet.OnAfterDeserialize();
        // OnAfterDeserialize resets display names after vanilla has already preloaded the veins.
        foreach (var proto in list)
        {
            if (!DspCore.Veins.TryGetDescriptor(proto.ID, out var descriptor))
            {
                proto.RefreshTranslation();
                continue;
            }

            try { proto.Preload(); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex, new ErrorDiagnosticContext(ProtoId: proto.ID));
            }
        }

        var colors = new Color32[maxId + 1];
        for (int i = 0; i < VanillaColors.Length && i < colors.Length; i++)
        {
            colors[i] = VanillaColors[i];
        }
        for (int i = VanillaColors.Length; i < colors.Length; i++)
        {
            colors[i] = VanillaColors[0];
        }
        foreach (var (veinId, desc) in allocated)
        {
            if (veinId >= 0 && veinId < colors.Length)
            {
                colors[veinId] = desc.Color;
            }
        }

        activeVeinColors = colors;
        activeVeinTypeCount = maxId + 1;
        customVeinsApplied = true;
        RefreshPlanetModelingCaches();
    }

    public static void RefreshPlanetModelingCaches()
    {
        var dataArray = LDB.veins?.dataArray;
        if (dataArray == null || dataArray.Length == 0)
        {
            return;
        }

        int maxId = VeinRegistry.VanillaVeinTypeCount - 1;
        for (int i = 0; i < dataArray.Length; i++)
        {
            var proto = dataArray[i];
            if (proto != null && proto.ID > maxId)
            {
                maxId = proto.ID;
            }
        }

        int length = maxId + 1;
        var products = new int[length];
        var modelIndexs = new int[length];
        var modelCounts = new int[length];
        var protos = new VeinProto[length];
        for (int i = 0; i < dataArray.Length; i++)
        {
            var proto = dataArray[i];
            if (proto == null || (uint)proto.ID >= (uint)length)
            {
                continue;
            }

            products[proto.ID] = proto.MiningItem;
            modelIndexs[proto.ID] = proto.ModelIndex;
            modelCounts[proto.ID] = proto.ModelCount;
            protos[proto.ID] = proto;
        }

        PlanetModelingManager.veinProducts = products;
        PlanetModelingManager.veinModelIndexs = modelIndexs;
        PlanetModelingManager.veinModelCounts = modelCounts;
        PlanetModelingManager.veinProtos = protos;
    }

    public static void ApplyMinerColorTextures()
    {
        if (!customVeinsApplied) return;
        try
        {
            var colors = activeVeinColors;
            int width = Math.Max(64, NextPowerOfTwo(colors.Length));
            var tex = generatedColorTexture;
            if (tex == null || tex.width != width)
            {
                tex = new Texture2D(width, 1, TextureFormat.RGBA32, false, false)
                {
                    name = "DSPCore_VeinColorTex",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                generatedColorTexture = tex;
            }

            var pixels = new Color32[width];
            for (int i = 0; i < width; i++)
            {
                pixels[i] = i < colors.Length ? colors[i] : VanillaColors[0];
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            int propId = Shader.PropertyToID("_VeinColorTex");
            ApplyTextureToModel(256, propId, tex); // Advanced Mining Machine
            ApplyTextureToModel(59, propId, tex);  // Miner Circle
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore failed to update _VeinColorTex on miner materials: {ex.Message}");
        }
    }

    public static void PopulateSandboxVeins()
    {
        if (!customVeinsApplied) return;
        var veinProtos = SandboxVeinProtosField?.GetValue(null) as VeinProto[,];
        if (veinProtos == null) return;
        var allocated = DspCore.Veins.GetAllocated();
        int rows = veinProtos.GetLength(0);
        int cols = veinProtos.GetLength(1);
        foreach (var (veinId, desc) in allocated)
        {
            if (!desc.ShowInSandbox) continue;
            var proto = LDB.veins.Select(veinId);
            if (proto == null) continue;

            bool alreadyPlaced = false;
            for (int r = 0; r < rows && !alreadyPlaced; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (ReferenceEquals(veinProtos[r, c], proto))
                    {
                        alreadyPlaced = true;
                        break;
                    }
                }
            }
            if (alreadyPlaced) continue;

            bool placed = false;
            for (int r = Math.Min(1, rows - 1); r < rows && !placed; r++)
            {
                for (int c = 1; c < cols; c++)
                {
                    if (veinProtos[r, c] == null)
                    {
                        veinProtos[r, c] = proto;
                        placed = true;
                        break;
                    }
                }
            }
        }
    }

    public static uint RefVeinDataToAnimDataState(ref VeinData data)
    {
        if (!customVeinsApplied || data.modelIndex > 2) return (uint)data.type;
        return PackColor(data.type);
    }

    public static uint VeinDataToAnimDataState(VeinData data)
    {
        if (!customVeinsApplied || data.modelIndex > 2) return (uint)data.type;
        return PackColor(data.type);
    }

    internal static void ResetForTests()
    {
        customVeinsApplied = false;
        activeVeinTypeCount = VeinRegistry.VanillaVeinTypeCount;
        activeVeinColors = (Color32[])VanillaColors.Clone();
        generatedColorTexture = null;
    }

    private static uint PackColor(EVeinType type)
    {
        int idx = (int)type;
        var colors = activeVeinColors;
        Color32 color = (uint)idx < (uint)colors.Length ? colors[idx] : VanillaColors[0];
        return ((uint)color.a << 24) | ((uint)color.b << 16) | ((uint)color.g << 8) | color.r;
    }

    private static void ApplyTextureToModel(int modelId, int propId, Texture2D texture)
    {
        var model = LDB.models?.Select(modelId);
        var desc = model?.prefabDesc;
        if (desc == null) return;

        if (desc.materials != null)
        {
            for (int i = 0; i < desc.materials.Length; i++)
            {
                if (desc.materials[i] != null && desc.materials[i].HasProperty(propId))
                {
                    desc.materials[i].SetTexture(propId, texture);
                }
            }
        }

        if (desc.lodMaterials != null)
        {
            for (int lod = 0; lod < desc.lodMaterials.Length; lod++)
            {
                var mats = desc.lodMaterials[lod];
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].HasProperty(propId))
                    {
                        mats[i].SetTexture(propId, texture);
                    }
                }
            }
        }
    }

    private static int NextPowerOfTwo(int value)
    {
        int p = 1;
        while (p < value && p < 4096) p <<= 1;
        return p;
    }
}
