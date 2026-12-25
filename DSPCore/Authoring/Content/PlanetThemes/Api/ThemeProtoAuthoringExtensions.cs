using System;

namespace DSPCore;

public static partial class GameExtensions
{
    /// <summary>
    /// 设置指定矿脉类型（1..63，支持自定义矿脉）在该星球主题中的常规分布参数，自动扩容 VeinSpot / VeinCount / VeinOpacity 数组。
    /// Sets normal vein distribution parameters for a vein type ID (1..63, including custom veins), automatically resizing ThemeProto arrays.
    /// </summary>
    /// <param name="theme">星球主题原型。Planet theme proto.</param>
    /// <param name="veinTypeId">矿脉类型 ID（如 (int)EVeinType.Iron 或矿脉 Register 返回值）。Vein type ID.</param>
    /// <param name="spotCount">矿脉群数量权重。Vein spot count weight.</param>
    /// <param name="veinCount">每群矿脉数量系数。Vein count factor.</param>
    /// <param name="opacity">矿脉生成不透明度/丰富度系数。Vein opacity/richness factor.</param>
    /// <returns>同一个 ThemeProto，便于链式调用。The same ThemeProto for chaining.</returns>
    public static ThemeProto SetVeinDistribution(this ThemeProto theme, int veinTypeId, int spotCount, float veinCount, float opacity)
    {
        if (theme == null) throw new ArgumentNullException(nameof(theme));
        PlanetThemeRuntime.CheckMutation(theme);
        if (veinTypeId <= 0 || veinTypeId > VeinRegistry.MaxVeinId)
        {
            throw new ArgumentOutOfRangeException(nameof(veinTypeId), veinTypeId,
                $"Vein type ID must be between 1 and {VeinRegistry.MaxVeinId}.");
        }

        if (spotCount < 0) throw new ArgumentOutOfRangeException(nameof(spotCount));
        ValidateFactor(veinCount, nameof(veinCount));
        ValidateFactor(opacity, nameof(opacity));
        int index = veinTypeId - 1;
        theme.VeinSpot = EnsureLength(theme.VeinSpot, index + 1);
        theme.VeinCount = EnsureLength(theme.VeinCount, index + 1);
        theme.VeinOpacity = EnsureLength(theme.VeinOpacity, index + 1);

        theme.VeinSpot[index] = spotCount;
        theme.VeinCount[index] = veinCount;
        theme.VeinOpacity[index] = opacity;
        return theme;
    }

    /// <summary>
    /// 向该星球主题添加或更新一条珍奇矿脉分布规则（同步维护 RareVeins 与 4 元组 RareSettings）。
    /// Adds or updates a rare vein entry on this planet theme, keeping RareVeins and 4-float RareSettings synchronized.
    /// </summary>
    /// <param name="theme">星球主题原型。Planet theme proto.</param>
    /// <param name="veinTypeId">矿脉类型编号。Vein type ID.</param>
    /// <param name="spawnChance">出生星系的基础生成概率。Base spawn probability in the starting system.</param>
    /// <param name="minSpots">其他星系的基础生成概率。Base spawn probability in other systems.</param>
    /// <param name="maxSpots">生成后每次追加一组矿的概率。Probability of adding another group after a successful spawn.</param>
    /// <param name="countMultiplier">同时影响每组矿点数量与丰度的系数。Factor affecting both deposit count per group and richness.</param>
    public static ThemeProto SetRareVein(
        this ThemeProto theme,
        int veinTypeId,
        float spawnChance,
        float minSpots,
        float maxSpots,
        float countMultiplier)
    {
        if (theme == null) throw new ArgumentNullException(nameof(theme));
        PlanetThemeRuntime.CheckMutation(theme);
        if (veinTypeId <= 0 || veinTypeId > VeinRegistry.MaxVeinId)
        {
            throw new ArgumentOutOfRangeException(nameof(veinTypeId), veinTypeId,
                $"Vein type ID must be between 1 and {VeinRegistry.MaxVeinId}.");
        }

        ValidateFactor(spawnChance, nameof(spawnChance));
        ValidateFactor(minSpots, nameof(minSpots));
        ValidateFactor(maxSpots, nameof(maxSpots));
        ValidateFactor(countMultiplier, nameof(countMultiplier));
        var veins = theme.RareVeins ?? Array.Empty<int>();
        var settings = theme.RareSettings ?? Array.Empty<float>();
        int existingIndex = Array.IndexOf(veins, veinTypeId);
        if (existingIndex >= 0)
        {
            if (Array.LastIndexOf(veins, veinTypeId) != existingIndex)
            {
                RemoveRareEntries(theme, veins, veinTypeId, existingIndex + 1);
                veins = theme.RareVeins!;
                settings = theme.RareSettings;
            }
            settings = EnsureLength(settings, veins.Length * 4);
            settings[existingIndex * 4] = spawnChance;
            settings[existingIndex * 4 + 1] = minSpots;
            settings[existingIndex * 4 + 2] = maxSpots;
            settings[existingIndex * 4 + 3] = countMultiplier;
            theme.RareSettings = settings;
            return theme;
        }

        int newIndex = veins.Length;
        Array.Resize(ref veins, newIndex + 1);
        veins[newIndex] = veinTypeId;
        settings = EnsureLength(settings, (newIndex + 1) * 4);
        settings[newIndex * 4] = spawnChance;
        settings[newIndex * 4 + 1] = minSpots;
        settings[newIndex * 4 + 2] = maxSpots;
        settings[newIndex * 4 + 3] = countMultiplier;
        theme.RareVeins = veins;
        theme.RareSettings = settings;
        return theme;
    }

    /// <summary>
    /// 从该星球主题中移除指定珍奇矿脉及其对应的 4 项 RareSettings 参数。
    /// Removes a rare vein entry and its corresponding 4-float RareSettings slice from this planet theme.
    /// </summary>
    public static ThemeProto RemoveRareVein(this ThemeProto theme, int veinTypeId)
    {
        if (theme == null) throw new ArgumentNullException(nameof(theme));
        PlanetThemeRuntime.CheckMutation(theme);
        var veins = theme.RareVeins;
        if (veins == null || veins.Length == 0) return theme;
        int index = Array.IndexOf(veins, veinTypeId);
        if (index < 0) return theme;

        RemoveRareEntries(theme, veins, veinTypeId, index);
        return theme;
    }

    private static void RemoveRareEntries(ThemeProto theme, int[] veins, int id, int start)
    {
        int remaining = veins.Length;
        for (int i = start; i < veins.Length; i++)
            if (veins[i] == id) remaining--;
        var kept = new int[remaining];
        var tuples = new float[checked(remaining * 4)];
        var settings = theme.RareSettings ?? Array.Empty<float>();
        for (int i = 0, j = 0; i < veins.Length; i++)
        {
            if (i >= start && veins[i] == id) continue;
            kept[j] = veins[i];
            int offset = checked(i * 4);
            if (offset < settings.Length) Array.Copy(settings, offset, tuples, j * 4, Math.Min(4, settings.Length - offset));
            j++;
        }
        theme.RareVeins = kept;
        theme.RareSettings = tuples;
    }

    /// <summary>
    /// 设置气态巨星的采集物 ID 与采集速率数组。
    /// Sets gas giant harvestable item IDs and extraction speed factors.
    /// </summary>
    public static ThemeProto SetGasGiantResources(this ThemeProto theme, int[] itemIds, float[] speeds)
    {
        if (theme == null) throw new ArgumentNullException(nameof(theme));
        PlanetThemeRuntime.CheckMutation(theme);
        if (itemIds == null) throw new ArgumentNullException(nameof(itemIds));
        if (speeds == null) throw new ArgumentNullException(nameof(speeds));
        if (itemIds.Length != speeds.Length)
        {
            throw new ArgumentException("Gas item IDs and speeds must have the same length.", nameof(speeds));
        }

        for (int i = 0; i < itemIds.Length; i++)
        {
            if (itemIds[i] is <= 0 or >= 12000) throw new ArgumentOutOfRangeException(nameof(itemIds), itemIds[i], $"Invalid gas item at index {i}.");
            ValidateFactor(speeds[i], nameof(speeds));
        }
        theme.GasItems = (int[])itemIds.Clone();
        theme.GasSpeeds = (float[])speeds.Clone();
        return theme;
    }

    private static void ValidateFactor(float value, string name)
    {
        if (value < 0 || float.IsNaN(value) || float.IsInfinity(value))
            throw new ArgumentOutOfRangeException(name, value, "Expected a finite non-negative value.");
    }

    private static T[] EnsureLength<T>(T[]? source, int minLength)
    {
        if (source != null && source.Length >= minLength) return source;
        var next = new T[minLength];
        if (source != null && source.Length > 0)
        {
            Array.Copy(source, next, source.Length);
        }
        return next;
    }
}
