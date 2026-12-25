using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class PlanetThemeRuntime
{
    [ThreadStatic] private static ThemeProto? currentTheme;

    internal static void CheckMutation(ThemeProto theme)
    {
        if (!ReferenceEquals(currentTheme, theme)) ProtoRegistrationRuntime.CheckDeferredMutation();
    }

    public static void Apply()
    {
        var modifiers = DspCore.PlanetThemes.GetOrdered();
        if (modifiers.Count == 0) return;

        var themes = LDB.themes?.dataArray;
        if (themes == null || themes.Length == 0) return;

        var modified = new bool[themes.Length];
        for (int m = 0; m < modifiers.Count; m++)
        {
            var entry = modifiers[m];
            for (int i = 0; i < themes.Length; i++)
            {
                var theme = themes[i];
                if (theme == null) continue;
                if (entry.ThemeId.HasValue && theme.ID != entry.ThemeId.Value) continue;

                modified[i] = true;
                try
                {
                    var previous = currentTheme;
                    currentTheme = theme;
                    try { entry.Modifier(theme); }
                    finally { currentTheme = previous; }
                }
                catch (Exception ex)
                {
                    DspCore.Errors.ReportException(entry.OwnerModGuid, ex,
                        new ErrorDiagnosticContext(ProtoId: theme.ID, Note: $"PlanetTheme modifier failed on theme {theme.ID}"));
                }
            }
        }

        // 最终投射统一校验稀有矿引用与分布数组长度，避免原版按固定长度数组索引越界。
        // Validate rare vein references and distribution array bounds once after every modifier has run.
        for (int i = 0; i < themes.Length; i++)
        {
            if (modified[i] && themes[i] != null) NormalizeProjection(themes[i]);
        }
    }

    private static void NormalizeProjection(ThemeProto theme)
    {
        int requiredLength = Math.Max(0, VeinRuntime.GetVeinTypeCount() - 1);
        var rareVeins = theme.RareVeins;
        if (rareVeins != null && rareVeins.Length > 0)
        {
            var rareSettings = theme.RareSettings;
            var keptVeins = new List<int>(rareVeins.Length);
            var keptSettings = new List<float>(rareVeins.Length * 4);
            bool removed = false;
            ulong seen = 0;
            for (int i = 0; i < rareVeins.Length; i++)
            {
                int id = rareVeins[i];
                if (!IsProjectedVein(id))
                {
                    removed = true;
                    DspCore.Diagnostics.Warn("DSPCore", "theme.rareVein.unprojected",
                        $"Theme {theme.ID} dropped rare vein {id}: no registered or visible vein proto exists.", id.ToString());
                    continue;
                }
                // SetRareVein updates the first tuple. Keep that tuple when mods append duplicates.
                ulong bit = 1UL << id;
                if ((seen & bit) != 0)
                {
                    removed = true;
                    continue;
                }
                seen |= bit;
                if (id > requiredLength) requiredLength = id;
                keptVeins.Add(id);
                int offset = i * 4;
                for (int k = 0; k < 4; k++)
                {
                    keptSettings.Add(rareSettings != null && offset + k < rareSettings.Length
                        ? rareSettings[offset + k]
                        : 0f);
                }
            }

            if (removed)
            {
                theme.RareVeins = keptVeins.Count == 0 ? Array.Empty<int>() : keptVeins.ToArray();
                theme.RareSettings = keptSettings.Count == 0 ? Array.Empty<float>() : keptSettings.ToArray();
            }
            else if (rareSettings == null || rareSettings.Length < rareVeins.Length * 4)
            {
                var padded = new float[rareVeins.Length * 4];
                if (rareSettings != null) Array.Copy(rareSettings, padded, rareSettings.Length);
                theme.RareSettings = padded;
            }
        }

        if (requiredLength > 0)
        {
            theme.VeinSpot = EnsureLength(theme.VeinSpot, requiredLength);
            theme.VeinCount = EnsureLength(theme.VeinCount, requiredLength);
            theme.VeinOpacity = EnsureLength(theme.VeinOpacity, requiredLength);
        }
    }

    private static bool IsProjectedVein(int veinId)
    {
        if (veinId <= 0 || veinId > VeinRegistry.MaxVeinId) return false;
        if (veinId < VeinRegistry.VanillaVeinTypeCount) return true;
        return DspCore.Veins.TryGetDescriptor(veinId, out _) || LDB.veins?.Select(veinId) != null;
    }

    private static T[] EnsureLength<T>(T[]? source, int minLength)
    {
        if (source != null && source.Length >= minLength) return source;
        var next = new T[minLength];
        if (source != null && source.Length > 0) Array.Copy(source, next, source.Length);
        return next;
    }
}
