using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;

namespace DSPCore;

internal static class BuildBarSave
{
    internal static void Write(BinaryWriter writer, IReadOnlyDictionary<BuildBarSlot, int> overrides)
    {
        writer.Write(1);
        writer.Write(overrides.Count);
        foreach (var pair in overrides)
        {
            writer.Write(pair.Key.Category);
            writer.Write(pair.Key.Row);
            writer.Write(pair.Key.Index);
            writer.Write(pair.Value);
        }
    }

    internal static Dictionary<BuildBarSlot, int> Read(BinaryReader reader)
    {
        if (reader.ReadInt32() != 1) throw new InvalidDataException("Unknown BuildBar version.");
        int count = reader.ReadInt32();
        if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 16)
            throw new InvalidDataException("Invalid BuildBar entry count.");
        var result = new Dictionary<BuildBarSlot, int>();
        for (int i = 0; i < count; i++)
        {
            var slot = new BuildBarSlot(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            int item = reader.ReadInt32();
            if (!BuildBarRegistry.IsSupportedSlot(slot) || item < 0 || result.ContainsKey(slot)) throw new InvalidDataException("Invalid BuildBar override.");
            result.Add(slot, item);
        }
        return result;
    }

    internal static void Apply(IReadOnlyDictionary<BuildBarSlot, int> overrides)
    {
        var map = ProtoIdLoadContext.Current;
        // Resolve all required references before replacing the previous world's projection.
        if (map != null) overrides = overrides.ToDictionary(pair => pair.Key, pair => map.MapItem(pair.Value));
        DspCore.BuildBar.ClearPlayerOverrides();
        foreach (var pair in overrides) DspCore.BuildBar.SetPlayerOverride(pair.Key, pair.Value);
    }
}

internal sealed class BuildBarSaveHandler : IOptionalSaveHandler
{
    // 旧版配置只导入普通分类，保留第 9 类的地基/植树与沙盒槽位迁移。
    // Legacy config only imports ordinary categories, preserving category 9 foundation/planting and sandbox slot migration.
    private const int RebindBuildBarMaxCategory = 8;
    private const int RebindBuildBarMaxIndex = 10;
    private const string RebindBuildBarSection = "BuildBarBinds";
    private const string RebindBuildBarConfigRelativePath = "RebindBuildBar/CustomBarBind.cfg";

    public bool HasData
    {
        get
        {
            if (DspCore.BuildBar.HasPlayerOverrides) return true;
            // An absent block would re-import legacy bindings after the player restored defaults.
            try { return ReadRebindBuildBarConfig().Any(); }
            catch (Exception ex) when (IsConfigError(ex))
            {
                DspCore.Errors.ReportException("DSPCore.BuildBar", ex);
                return true; // Preserve the reset even if another process temporarily locks the config.
            }
        }
    }

    public void Export(BinaryWriter writer) => BuildBarSave.Write(writer, DspCore.BuildBar.GetPlayerOverrides());

    public void Import(BinaryReader reader)
    {
        BuildBarSave.Apply(BuildBarSave.Read(reader));
        BuildBarRuntime.Apply();
    }

    public void IntoOtherSave()
    {
        if (ProtoIdSaveRuntime.Overrides is { } overrides) BuildBarSave.Apply(overrides);
        else
        {
            DspCore.BuildBar.ClearPlayerOverrides();
            ImportRebindBuildBarConfig();
        }
        BuildBarRuntime.Apply();
    }

    private static void ImportRebindBuildBarConfig()
    {
        var imported = new Dictionary<BuildBarSlot, int>();
        var map = ProtoIdLoadContext.Current;
        try
        {
            foreach (var binding in ReadRebindBuildBarConfig())
            {
                int item = binding.ItemId;
                if (item > 0 && map != null && !map.TryMap(ProtoKind.Item, item, out item))
                {
                    DspCore.Logger?.LogWarning($"Skipped unresolved RebindBuildBar item {binding.ItemId}.");
                    continue;
                }
                imported[binding.Slot] = item;
            }
        }
        catch (Exception ex) when (IsConfigError(ex))
        {
            DspCore.Errors.ReportException("DSPCore.BuildBar", ex);
            DspCore.Logger?.LogWarning($"Failed to import {RebindBuildBarConfigRelativePath}: {ex.Message}");
            return;
        }

        foreach (var pair in imported) DspCore.BuildBar.SetPlayerOverride(pair.Key, pair.Value);
        if (imported.Count > 0)
            DspCore.Logger?.LogInfo($"Imported {imported.Count} RebindBuildBar build bar overrides from {RebindBuildBarConfigRelativePath}.");
    }

    private static bool IsConfigError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or NotSupportedException;

    private static IEnumerable<(BuildBarSlot Slot, int ItemId)> ReadRebindBuildBarConfig()
    {
        var path = Path.Combine(Paths.ConfigPath, RebindBuildBarConfigRelativePath);
        if (!File.Exists(path)) yield break;
        var inBuildBarSection = false;
        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
            if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
            {
                var section = line.Substring(1, line.Length - 2);
                inBuildBarSection = string.Equals(section, RebindBuildBarSection, StringComparison.Ordinal);
                continue;
            }

            if (!inBuildBarSection) continue;
            var separator = line.IndexOf('=');
            if (separator <= 0) continue;
            if (!int.TryParse(line.Substring(0, separator).Trim(), out var buildIndex) ||
                !int.TryParse(line.Substring(separator + 1).Trim(), out var itemId)) continue;

            var category = buildIndex / 100;
            var index = buildIndex % 100;
            if (category < 1 || category > RebindBuildBarMaxCategory ||
                index < 1 || index > RebindBuildBarMaxIndex || itemId < 0) continue;

            yield return (new BuildBarSlot(category, 1, index), itemId);
        }
    }
}
