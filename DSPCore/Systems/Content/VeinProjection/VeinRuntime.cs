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
    private static int vanillaColorMask;
    private static volatile int activeVeinTypeCount = VeinRegistry.VanillaVeinTypeCount;
    private static Color32[] activeVeinColors = (Color32[])VanillaColors.Clone();
    private static VeinCategory[] activeCategories = Array.Empty<VeinCategory>();
    private static Texture2D? generatedColorTexture;
    private static readonly System.Reflection.FieldInfo? SandboxVeinProtosField =
        HarmonyLib.AccessTools.Field(typeof(UISandboxMenu), "veinProtos");

    public static bool HasCustomVeins => customVeinsApplied;

    public static int GetVeinTypeCount() => customVeinsApplied ? activeVeinTypeCount : VeinRegistry.VanillaVeinTypeCount;

    /// <summary>无锁读取当前生效的矿脉枚举上限，供 UI 枚举循环使用。Reads the currently active vein enum bound without locking for UI enum loops.</summary>
    public static int GetActiveVeinTypeCount() => customVeinsApplied ? activeVeinTypeCount : DspCore.Veins.PublishedTypeCount;

    internal static string GetVanillaVeinName(int id)
    {
        var vein = LDB.veins?.Select(id);
        if (!string.IsNullOrWhiteSpace(vein?.name)) return vein!.name;
        if (!string.IsNullOrWhiteSpace(vein?.Name)) return vein!.Name;
        return ((EVeinType)id).ToString();
    }

    internal static int GetMiningItem(VeinProto? vein) => vein?.MiningItem ?? 0;

    // Oil starts the highlighted section, but retains its name when unobserved.
    internal static bool IsNormalDetailVein(int id)
    {
        var categories = activeCategories;
        return id < (int)EVeinType.Oil || ((uint)id < (uint)categories.Length && categories[id] == VeinCategory.Normal);
    }

    internal static bool IsRareDetailVein(int id) => id > (int)EVeinType.Oil && !IsNormalDetailVein(id);

    // The star loop runs through both sections. The planet's second loop starts directly at oil.
    internal static int NextDetailVeinId(int id)
    {
        if (id < VeinRegistry.VanillaVeinTypeCount - 1 && id != (int)EVeinType.Coal) return id + 1;
        var category = IsNormalDetailVein(id) ? VeinCategory.Normal : VeinCategory.Rare;
        var categories = activeCategories;
        for (int next = Math.Max(id + 1, VeinRegistry.VanillaVeinTypeCount); next < categories.Length; next++)
            if (categories[next] == category) return next;
        return category == VeinCategory.Normal ? (int)EVeinType.Oil : VeinRegistry.MaxVeinId + 1;
    }

    // Vanilla converts this zero-based index to an ID before every lookup.
    internal static int NextPlanetNormalIndex(int index)
    {
        int next = NextDetailVeinId(index + 1);
        return next == (int)EVeinType.Oil ? VeinRegistry.MaxVeinId : next - 1;
    }

    public static void Apply()
    {
        var allocated = DspCore.Veins.GetAllocated();
        if (allocated.Count == 0)
        {
            customVeinsApplied = false;
            activeVeinTypeCount = VeinRegistry.VanillaVeinTypeCount;
            activeVeinColors = (Color32[])VanillaColors.Clone();
            activeCategories = Array.Empty<VeinCategory>();
            vanillaColorMask = DspCore.Veins.ApplyColorOverrides(activeVeinColors);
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
            proto.ModelCount = desc.ModelCount;
            proto.MiningTime = desc.MiningTime;
            proto.MiningAudio = desc.MiningAudio;
            proto.CircleRadius = desc.CircleRadius;
            proto.MinerBaseModelIndex = desc.MinerBaseModelIndex;
            proto.MinerCircleModelIndex = desc.MinerCircleModelIndex;

            if (desc.Configure == null) continue;
            try
            {
                desc.Configure(proto);
                if (proto.MiningItem is <= 0 or >= 12000 || proto.MiningTime <= 0 ||
                    proto.ModelIndex <= 0 || proto.ModelIndex >= ModelProto.MAX_ARRAY_SIZE ||
                    proto.ModelCount <= 0 || proto.ModelCount > ModelProto.MAX_ARRAY_SIZE - proto.ModelIndex)
                    throw new InvalidOperationException($"Vein {desc.Id} has invalid mining or model settings.");
                if (proto.ID != veinId)
                    throw new InvalidOperationException($"Vein {desc.Id} must retain its allocated ID {veinId}.");
            }
            catch (Exception ex)
            {
                proto.ID = veinId;
                proto.MiningItem = desc.MiningItemId;
                proto.MiningTime = desc.MiningTime;
                proto.ModelIndex = desc.ModelIndex;
                proto.ModelCount = desc.ModelCount;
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

        var categories = new VeinCategory[maxId + 1];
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
                categories[veinId] = desc.Category;
                colors[veinId] = desc.Color;
                StableProtoIdRuntime.Activate(ProtoKind.Vein, veinId, desc.OwnerModGuid);
            }
        }

        vanillaColorMask = DspCore.Veins.ApplyColorOverrides(colors);
        activeCategories = categories;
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
        if (!customVeinsApplied && vanillaColorMask == 0) return;
        if (customVeinsApplied) VeinShader.Apply();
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
            ApplyToModel(256, propId, material => material.SetTexture(propId, tex));
            ApplyToModel(59, propId, material => material.SetTexture(propId, tex));

            // Vanilla crystal veins share materials but select separate _ColorN properties by type.
            for (int id = 1; id < VeinRegistry.VanillaVeinTypeCount; id++)
            {
                if ((vanillaColorMask & (1 << id)) == 0) continue;
                var vein = LDB.veins.Select(id);
                if (vein == null) continue;
                int slot = Shader.PropertyToID(id == (int)EVeinType.Oil ? "_Color" : "_Color" + id);
                var color = colors[id];
                for (int i = 0; i < Math.Max(1, vein.ModelCount); i++)
                    ApplyToModel(vein.ModelIndex + i, slot, material => material.SetColor(slot, color));
            }
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore failed to update vein or miner materials: {ex.Message}");
        }
    }

    private const int SandboxColumns = 8;
    private static VeinProto[,]? sandboxTable;
    private static VeinProto?[] sandboxPages = Array.Empty<VeinProto?>();
    private static int sandboxOffset;

    public static void PopulateSandboxVeins()
    {
        RestoreSandboxPage();
        sandboxPages = Array.Empty<VeinProto?>();
        sandboxTable = null;
        if (!customVeinsApplied || SandboxVeinProtosField?.GetValue(null) is not VeinProto[,] table ||
            table.GetLength(0) < 3 || table.GetLength(1) <= SandboxColumns) return;

        var visible = new List<VeinProto>();
        foreach (var (id, descriptor) in DspCore.Veins.GetAllocated())
        {
            if (!descriptor.ShowInSandbox) continue;
            var proto = LDB.veins.Select(id);
            if (proto != null) visible.Add(proto);
        }
        int next = 0;
        for (int row = 1; row <= 2; row++)
        for (int column = 1; column <= SandboxColumns; column++)
        {
            var previous = table[row, column];
            if (previous != null && !DspCore.Veins.TryGetDescriptor(previous.ID, out _)) continue;
            table[row, column] = next < visible.Count ? visible[next++] : null!;
        }
        if (next == visible.Count) return;

        // GetVeinProto, the hotkeys and the highlight loop all address columns 1..8.
        sandboxTable = table;
        sandboxPages = new VeinProto?[SandboxColumns + visible.Count - next];
        for (int i = 0; i < SandboxColumns; i++) sandboxPages[i] = table[1, i + 1];
        for (int i = next; i < visible.Count; i++) sandboxPages[SandboxColumns + i - next] = visible[i];
    }

    internal static bool NextSandboxPage()
    {
        if (sandboxOffset + SandboxColumns >= sandboxPages.Length)
        {
            RestoreSandboxPage();
            return false;
        }
        ShowSandboxPage(sandboxOffset + SandboxColumns);
        return true;
    }

    internal static void RestoreSandboxPage()
    {
        if (sandboxOffset != 0) ShowSandboxPage(0);
    }

    private static void ShowSandboxPage(int offset)
    {
        sandboxOffset = offset;
        for (int i = 0; i < SandboxColumns; i++)
            sandboxTable![1, i + 1] = offset + i < sandboxPages.Length ? sandboxPages[offset + i]! : null!;
    }

    internal static Color32? ShaderColor(int id)
    {
        if ((uint)id >= activeVeinColors.Length) return null;
        bool tinted = id < VeinRegistry.VanillaVeinTypeCount ? (vanillaColorMask & (1 << id)) != 0 : activeCategories[id] != 0;
        return tinted ? activeVeinColors[id] : null;
    }

    internal static void ResetForTests()
    {
        customVeinsApplied = false;
        activeVeinTypeCount = VeinRegistry.VanillaVeinTypeCount;
        vanillaColorMask = 0;
        activeVeinColors = (Color32[])VanillaColors.Clone();
        activeCategories = Array.Empty<VeinCategory>();
        generatedColorTexture = null;
        RestoreSandboxPage();
        sandboxTable = null;
        sandboxPages = Array.Empty<VeinProto?>();
    }

    private static void ApplyToModel(int modelId, int propId, Action<Material> apply)
    {
        var desc = LDB.models?.Select(modelId)?.prefabDesc;
        if (desc == null) return;
        ApplyMaterials(desc.materials);
        if (desc.lodMaterials != null)
            foreach (var materials in desc.lodMaterials) ApplyMaterials(materials);

        void ApplyMaterials(Material[]? materials)
        {
            if (materials == null) return;
            foreach (var material in materials)
                if (material != null && material.HasProperty(propId)) apply(material);
        }
    }

    private static int NextPowerOfTwo(int value)
    {
        int p = 1;
        while (p < value && p < 4096) p <<= 1;
        return p;
    }
}
