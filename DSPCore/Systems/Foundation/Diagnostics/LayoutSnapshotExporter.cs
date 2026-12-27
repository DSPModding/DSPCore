using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;

namespace DSPCore;

internal static class LayoutSnapshotExporter
{
    private const string Section = "Developer";
    private const string ExportKey = "ExportLayoutSnapshot";
    private const string SnapshotFileName = "dspcore-layout-snapshot.json";
    private const string AtlasFileName = "layout-iconset.png";

    private static OptionEntry<bool>? exportEnabled;
    private static bool exportedThisSession;

    internal static void Initialize()
    {
        exportedThisSession = false;
        // 默认关闭且不暴露到游戏内设置页，仅在 BepInEx .cfg 中由模组作者按需开启。
        var developer = DspCore.BuiltInSettings.Section(Section);
        UiLayoutRuntime.Initialize(developer);
        exportEnabled = developer.BindBool(
            ExportKey,
            defaultValue: false,
            description: "Export prototypes, icon atlas and available UI panels after OnProtosLoaded for DSPCore.LayoutEditor.");
        DspCore.ProtoRegistration.DataPostLoad(DSPCorePlugin.PluginGuid, _ => TryExportAfterPostLoad(), priority: int.MaxValue);
    }

    internal static void TryExportAfterPostLoad()
    {
        if (exportedThisSession || exportEnabled == null || !exportEnabled.Value)
        {
            return;
        }

        try
        {
            ExportNow();
            exportedThisSession = true;
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore layout snapshot export failed: {ex.Message}");
        }
    }

    internal static void ExportAndOpenFolder()
    {
        bool hasAtlas;
        try
        {
            hasAtlas = ExportNow();
            exportedThisSession = true;
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogError($"DSPCore layout snapshot export failed: {ex}");
            UIRealtimeTip.Popup(OptionText.ExportFailed.Translate(), true, 0);
            return;
        }

        if (!hasAtlas) UIRealtimeTip.Popup(OptionText.SnapshotOnly.Translate(), true, 0);
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(OutputDirectory)
            {
                UseShellExecute = true,
                CreateNoWindow = true
            })?.Dispose();
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"Could not open '{OutputDirectory}': {ex.Message}");
            UIRealtimeTip.Popup(OptionText.SnapshotSaved.Translate() + OutputDirectory, true, 0);
        }
    }

    private static string OutputDirectory => Path.Combine(Paths.ConfigPath, "DSPCore");

    private static bool ExportNow()
    {
        var outputDir = OutputDirectory;
        Directory.CreateDirectory(outputDir);

        var iconSet = GameMain.iconSet;
        bool hasAtlas = iconSet != null && iconSet.loaded && iconSet.texture != null;
        string atlasPath = Path.Combine(outputDir, AtlasFileName);
        if (hasAtlas && iconSet?.texture != null)
        {
            hasAtlas = TryWriteAtlasPng(iconSet.texture, atlasPath);
        }

        var itemOwners = new Dictionary<int, string>();
        var recipeOwners = new Dictionary<int, string>();
        var techOwners = new Dictionary<int, string>();
        var signalOwners = new Dictionary<int, string>();

        foreach (var entry in DspCore.ProtoRegistration.GetAll())
        {
            if (entry.Proto == null || string.IsNullOrEmpty(entry.OwnerModGuid)) continue;
            switch (entry.Proto)
            {
                case ItemProto item:
                    itemOwners[item.ID] = entry.OwnerModGuid;
                    break;
                case RecipeProto recipe:
                    recipeOwners[recipe.ID] = entry.OwnerModGuid;
                    break;
                case TechProto tech:
                    techOwners[tech.ID] = entry.OwnerModGuid;
                    break;
                case SignalProto signal:
                    signalOwners[signal.ID] = entry.OwnerModGuid;
                    break;
            }
        }

        var sb = new StringBuilder(1024 * 256);
        sb.Append("{\n");
        sb.Append("  \"schemaVersion\": 1,\n");
        sb.Append("  \"exportedAt\": "); AppendJsonString(sb, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)); sb.Append(",\n");
        sb.Append("  \"gameVersion\": "); AppendJsonString(sb, GameConfig.gameVersion.ToFullString()); sb.Append(",\n");
        sb.Append("  \"iconSet\": {\n");
        sb.Append("    \"gridCount\": ").Append(IconSetAtlasRuntime.GridCount).Append(",\n");
        sb.Append("    \"iconSize\": ").Append(IconSetDxbcPatcher.IconPixelSize).Append(",\n");
        sb.Append("    \"atlasFile\": "); AppendJsonString(sb, hasAtlas ? AtlasFileName : string.Empty); sb.Append(",\n");
        sb.Append("    \"originBottomLeft\": true\n");
        sb.Append("  },\n");

        // Tabs
        sb.Append("  \"tabs\": [\n");
        sb.Append("    {\"slot\": 1, \"id\": \"vanilla:items\", \"title\": "); AppendJsonString(sb, "组件公式".Translate()); sb.Append(", \"ownerModGuid\": \"vanilla\"},\n");
        sb.Append("    {\"slot\": 2, \"id\": \"vanilla:buildings\", \"title\": "); AppendJsonString(sb, "建筑公式".Translate()); sb.Append(", \"ownerModGuid\": \"vanilla\"}");
        var customTabs = DspCore.Tabs.GetRegistrations();
        for (int i = 0; i < customTabs.Count; i++)
        {
            var reg = customTabs[i];
            sb.Append(",\n    {\"slot\": ").Append(reg.Slot.Value)
              .Append(", \"id\": "); AppendJsonString(sb, reg.Descriptor.OwnerModGuid + ":" + reg.Descriptor.Id);
            sb.Append(", \"title\": "); AppendJsonString(sb, reg.Descriptor.Title.Translate());
            sb.Append(", \"ownerModGuid\": "); AppendJsonString(sb, reg.Descriptor.OwnerModGuid);
            sb.Append('}');
        }
        sb.Append("\n  ],\n");

        // Items
        sb.Append("  \"items\": [\n");
        var items = LDB.items?.dataArray ?? Array.Empty<ItemProto>();
        bool first = true;
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            if (item == null) continue;
            if (!first) sb.Append(",\n");
            first = false;
            uint iconIdx = iconSet?.itemIconIndex != null && (uint)item.ID < iconSet.itemIconIndex.Length
                ? iconSet.itemIconIndex[item.ID]
                : 0u;
            sb.Append("    {\"id\": ").Append(item.ID)
              .Append(", \"name\": "); AppendJsonString(sb, item.name ?? item.Name ?? string.Empty);
            sb.Append(", \"gridIndex\": ").Append(item.GridIndex)
              .Append(", \"type\": ").Append((int)item.Type)
              .Append(", \"buildIndex\": ").Append(item.BuildIndex)
              .Append(", \"iconIndex\": ").Append(iconIdx)
              .Append(", \"iconPath\": "); AppendJsonString(sb, item.IconPath ?? string.Empty);
            AppendSource(sb, itemOwners, ProtoKind.Item, item.ID);
        }
        sb.Append("\n  ],\n");

        // Recipes
        sb.Append("  \"recipes\": [\n");
        var recipes = LDB.recipes?.dataArray ?? Array.Empty<RecipeProto>();
        first = true;
        for (int i = 0; i < recipes.Length; i++)
        {
            var recipe = recipes[i];
            if (recipe == null) continue;
            if (!first) sb.Append(",\n");
            first = false;
            uint iconIdx = iconSet?.recipeIconIndex != null && (uint)recipe.ID < iconSet.recipeIconIndex.Length
                ? iconSet.recipeIconIndex[recipe.ID]
                : 0u;
            sb.Append("    {\"id\": ").Append(recipe.ID)
              .Append(", \"name\": "); AppendJsonString(sb, recipe.name ?? recipe.Name ?? string.Empty);
            sb.Append(", \"gridIndex\": ").Append(recipe.GridIndex)
              .Append(", \"type\": ").Append((int)recipe.Type)
              .Append(", \"timeSpend\": ").Append(recipe.TimeSpend)
              .Append(", \"items\": "); AppendIntArray(sb, recipe.Items);
            sb.Append(", \"itemCounts\": "); AppendIntArray(sb, recipe.ItemCounts);
            sb.Append(", \"results\": "); AppendIntArray(sb, recipe.Results);
            sb.Append(", \"resultCounts\": "); AppendIntArray(sb, recipe.ResultCounts);
            sb.Append(", \"preTechId\": ").Append(recipe.preTech != null ? recipe.preTech.ID : 0)
              .Append(", \"iconIndex\": ").Append(iconIdx)
              .Append(", \"iconPath\": "); AppendJsonString(sb, recipe.IconPath ?? string.Empty);
            AppendSource(sb, recipeOwners, ProtoKind.Recipe, recipe.ID);
        }
        sb.Append("\n  ],\n");

        // Techs
        sb.Append("  \"techs\": [\n");
        var techs = LDB.techs?.dataArray ?? Array.Empty<TechProto>();
        first = true;
        for (int i = 0; i < techs.Length; i++)
        {
            var tech = techs[i];
            if (tech == null) continue;
            if (!first) sb.Append(",\n");
            first = false;
            uint iconIdx = iconSet?.techIconIndex != null && (uint)tech.ID < iconSet.techIconIndex.Length
                ? iconSet.techIconIndex[tech.ID]
                : 0u;
            var position = tech.Position;
            if (!IsFinite(position.x) || !IsFinite(position.y))
            {
                throw new InvalidOperationException($"DSPCore layout snapshot cannot export tech {tech.ID} with non-finite position ({position.x.ToString(CultureInfo.InvariantCulture)}, {position.y.ToString(CultureInfo.InvariantCulture)}).");
            }

            int page = TechPageRuntime.PageForProto(tech);
            sb.Append("    {\"id\": ").Append(tech.ID)
              .Append(", \"name\": "); AppendJsonString(sb, tech.name ?? tech.Name ?? string.Empty);
            sb.Append(", \"page\": ").Append(page)
              .Append(", \"x\": ").Append(position.x.ToString("R", CultureInfo.InvariantCulture))
              .Append(", \"y\": ").Append(position.y.ToString("R", CultureInfo.InvariantCulture))
              .Append(", \"isHidden\": ").Append(tech.IsHiddenTech ? "true" : "false")
              .Append(", \"preTechs\": "); AppendIntArray(sb, tech.PreTechs);
            sb.Append(", \"preTechsImplicit\": "); AppendIntArray(sb, tech.PreTechsImplicit);
            sb.Append(", \"unlockRecipes\": "); AppendIntArray(sb, tech.UnlockRecipes);
            sb.Append(", \"hashNeeded\": ").Append(tech.HashNeeded)
              .Append(", \"items\": "); AppendIntArray(sb, tech.Items);
            sb.Append(", \"itemPoints\": "); AppendIntArray(sb, tech.ItemPoints);
            sb.Append(", \"iconIndex\": ").Append(iconIdx);
            AppendSource(sb, techOwners, ProtoKind.Tech, tech.ID);
        }
        sb.Append("\n  ],\n");

        // Signals
        sb.Append("  \"signals\": [\n");
        var signals = LDB.signals?.dataArray ?? Array.Empty<SignalProto>();
        first = true;
        for (int i = 0; i < signals.Length; i++)
        {
            var sig = signals[i];
            if (sig == null) continue;
            if (!first) sb.Append(",\n");
            first = false;
            uint iconIdx = iconSet?.signalIconIndex != null && (uint)sig.ID < iconSet.signalIconIndex.Length
                ? iconSet.signalIconIndex[sig.ID]
                : 0u;
            sb.Append("    {\"id\": ").Append(sig.ID)
              .Append(", \"name\": "); AppendJsonString(sb, sig.name ?? sig.Name ?? string.Empty);
            sb.Append(", \"gridIndex\": ").Append(sig.GridIndex)
              .Append(", \"iconIndex\": ").Append(iconIdx);
            AppendSource(sb, signalOwners, ProtoKind.Signal, sig.ID);
        }
        sb.Append("\n  ]\n}\n");

        string snapshotPath = Path.Combine(outputDir, SnapshotFileName);
        File.WriteAllText(snapshotPath, sb.ToString(), new UTF8Encoding(false));
        DspCore.Logger?.LogInfo($"DSPCore layout snapshot exported to '{snapshotPath}' (items={items.Length}, recipes={recipes.Length}, techs={techs.Length}, signals={signals.Length}, atlas={hasAtlas}).");
        UiLayoutRuntime.Export(outputDir);
        return hasAtlas;
    }

    // Templates/Vanilla (0.10.35.29659). Unregistered legacy additions outside the template stay unknown.
    private static bool IsVanillaId(ProtoKind kind, int id) => kind switch
    {
        ProtoKind.Item => id is >= 1000 and <= 1007 or >= 1011 and <= 1016 or 1030 or 1031 or 1099 or
            >= 1101 and <= 1131 or >= 1141 and <= 1143 or >= 1201 and <= 1206 or >= 1208 and <= 1211 or
            >= 1301 and <= 1305 or >= 1401 and <= 1407 or >= 1501 and <= 1503 or >= 1601 and <= 1613 or
            >= 1801 and <= 1804 or >= 2001 and <= 2003 or >= 2011 and <= 2014 or 2020 or
            2030 or 2040 or >= 2101 and <= 2107 or >= 2201 and <= 2213 or
            >= 2301 and <= 2319 or 2401 or 2901 or 2902 or >= 3001 and <= 3010 or
            >= 5001 and <= 5003 or >= 5101 and <= 5103 or 5111 or 5112 or >= 5201 and <= 5206 or
            >= 6001 and <= 6006,
        ProtoKind.Recipe => id is >= 1 and <= 162,
        ProtoKind.Tech => id is 1 or 1001 or 1002 or >= 1101 and <= 1105 or >= 1111 and <= 1114 or
            >= 1120 and <= 1126 or >= 1131 and <= 1134 or >= 1141 and <= 1145 or >= 1151 and <= 1153 or
            >= 1201 and <= 1203 or >= 1302 and <= 1305 or 1311 or 1312 or >= 1401 and <= 1403 or
            >= 1411 and <= 1417 or >= 1501 and <= 1509 or >= 1511 and <= 1513 or >= 1521 and <= 1523 or
            >= 1601 and <= 1608 or >= 1701 and <= 1705 or 1711 or 1712 or >= 1801 and <= 1824 or
            1826 or >= 1901 and <= 1904 or >= 2101 and <= 2106 or >= 2201 and <= 2208 or
            >= 2301 and <= 2307 or >= 2401 and <= 2407 or >= 2501 and <= 2506 or >= 2601 and <= 2606 or
            >= 2701 and <= 2706 or >= 2801 and <= 2807 or >= 2901 and <= 2906 or >= 2951 and <= 2956 or
            >= 3101 and <= 3106 or >= 3201 and <= 3208 or >= 3301 and <= 3306 or >= 3311 and <= 3316 or
            >= 3401 and <= 3407 or >= 3501 and <= 3510 or >= 3601 and <= 3606 or >= 3701 and <= 3706 or
            >= 3801 and <= 3803 or >= 3901 and <= 3904 or >= 4001 and <= 4005 or >= 4101 and <= 4104 or
            >= 4201 and <= 4206 or >= 5001 and <= 5006 or >= 5101 and <= 5106 or >= 5201 and <= 5206 or
            >= 5301 and <= 5305 or >= 5401 and <= 5405 or >= 5601 and <= 5605 or >= 5701 and <= 5705 or
            >= 5801 and <= 5807 or >= 5901 and <= 5907 or >= 6001 and <= 6006 or >= 6101 and <= 6106,
        _ => false
    };

    private static void AppendSource(StringBuilder sb, Dictionary<int, string> owners, ProtoKind kind, int id)
    {
        sb.Append(", \"sourceModGuid\": ");
        bool hasTarget = ProtoIds.TryGetStableKey(kind, id, out var target);
        bool vanilla = !owners.TryGetValue(id, out var owner) && !hasTarget && IsVanillaId(kind, id);
        AppendJsonString(sb, owner ?? (vanilla ? "vanilla" : "unknown"));
        if (hasTarget)
        {
            sb.Append(", \"target\": ");
            AppendJsonString(sb, target);
        }
        sb.Append(", \"isVanilla\": ").Append(vanilla ? "true" : "false").Append(", \"modifiedBy\": [");
        if (ProtoRegistrationRuntime.ModifiedBy?.TryGetValue((kind, id), out var writers) == true)
        {
            bool first = true;
            foreach (string writer in writers)
            {
                if (!first) sb.Append(',');
                AppendJsonString(sb, writer);
                first = false;
            }
        }
        sb.Append("]}");
    }

    private static bool TryWriteAtlasPng(Texture2D source, string outputPath)
    {
        if (source == null || source.width <= 0 || source.height <= 0) return false;
        RenderTexture? rt = null;
        Texture2D? readable = null;
        var prev = RenderTexture.active;
        try
        {
            rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            readable = new Texture2D(source.width, source.height, TextureFormat.ARGB32, false, false);
            readable.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0, false);
            readable.Apply(false, false);
            byte[] png = ImageConversion.EncodeToPNG(readable);
            if (png == null || png.Length == 0) return false;
            File.WriteAllBytes(outputPath, png);
            return true;
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore layout atlas PNG export skipped: {ex.Message}");
            return false;
        }
        finally
        {
            RenderTexture.active = prev;
            if (rt != null) RenderTexture.ReleaseTemporary(rt);
            if (readable != null) UnityEngine.Object.Destroy(readable);
        }
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static void AppendIntArray(StringBuilder sb, int[]? values)
    {
        sb.Append('[');
        if (values != null)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(values[i]);
            }
        }
        sb.Append(']');
    }

    private static void AppendJsonString(StringBuilder sb, string value)
    {
        sb.Append('"');
        if (!string.IsNullOrEmpty(value))
        {
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(ch);
                        break;
                }
            }
        }
        sb.Append('"');
    }
}
