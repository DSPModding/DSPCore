using System;

namespace DSPCore;

/// <summary>
/// 超过原版 6 种原料上限的配方槽位核心计算与数组辅助逻辑（零分配稳态路径）。
/// Core allocation-free helpers for recipes with more than the vanilla 6-ingredient limit.
/// </summary>
internal static class RecipeSlotRuntime
{
    internal const int VanillaNeedSlots = 6;
    private const float ServingCellWidth = 50f;
    private const float ServingRightPadding = 28f;

    // 研究和生产共用左侧区域。原版按钮的命中框为 96×96，右下方还要留出提示文字。
    internal static (float X, float Y, float Scale) LabSlot(int index, int count)
    {
        int rows = Math.Max(3, (count - 1) / 3 + 1);
        float pitch = Math.Min(105f, 344f / rows);
        return ((index % 3 - 1) * 96f - 18f, ((rows - 1) * 0.5f - index / 3) * pitch, Math.Min(0.95f, pitch / 105f));
    }

    // A cargo occupies ten bytes. Four one-based base-100 digits follow the center marker.
    internal static int CargoIndex(byte[] buffer, int length, int center, int capacity)
    {
        if (length < 10 || length > buffer.Length || center < 4 || center > length - 6 || buffer[center] != 250) return -1;
        int index = 0;
        for (int offset = 4; offset > 0; offset--)
        {
            int digit = buffer[center + offset] - 1;
            if ((uint)digit >= 100) return -1;
            index = index * 100 + digit;
        }
        return index < capacity ? index : -1;
    }

    internal static bool ContainsNeed(int[]? needs, int itemId)
    {
        if (needs == null || itemId == 0) return false;
        for (int i = 0; i < needs.Length; i++)
        {
            if (needs[i] == itemId) return true;
        }
        return false;
    }

    internal static int IndexOfNeed(int[]? needs, int itemId)
    {
        if (needs == null || itemId == 0) return -1;
        for (int i = 0; i < needs.Length; i++)
        {
            if (needs[i] == itemId) return i;
        }
        return -1;
    }

    internal static bool MatchesBulletNeedTail(int[] needs, int bulletId)
    {
        for (int i = VanillaNeedSlots - 1; i < needs.Length; i++)
            if (needs[i] == bulletId) return true;
        return false;
    }

    internal static int HasNeedFromSlot5(int[]? needs)
    {
        if (needs == null || needs.Length <= 5) return 0;
        if (needs[5] != 0) return 1;
        for (int i = 6; i < needs.Length; i++)
        {
            if (needs[i] != 0) return 1;
        }
        return 0;
    }

    internal static int SplitInc(ref int n, ref int m, int p)
    {
        if (n == 0) return 0;
        int num = m / n;
        int num2 = m - num * n;
        n -= p;
        num2 -= n;
        num = num2 > 0 ? num * p + num2 : num * p;
        m -= num;
        return num;
    }

    internal static void EnsureNeedsLength(ref int[]? needs, int requiredCount)
    {
        int target = requiredCount > VanillaNeedSlots ? requiredCount : VanillaNeedSlots;
        if (needs != null && needs.Length >= target) return;
        var next = new int[target];
        if (needs != null)
        {
            Array.Copy(needs, next, needs.Length);
        }
        needs = next;
    }

    // 原版读档只调整库存数组。旧配方多出的需求会被分拣器继续读取。
    internal static void RestoreNeedsLength(ref int[]? needs, int requiredCount)
    {
        Array.Resize(ref needs, Math.Max(VanillaNeedSlots, requiredCount));
    }

    internal static void FillAssemblerNeeds(
        int[] requires,
        int[] requireCounts,
        int[] served,
        int[] needs,
        int speedOverride,
        int timeSpend)
    {
        int n = requires.Length;
        int denom = timeSpend > 0 ? timeSpend : 1;
        int buffer = speedOverride * 180 / denom + 1;
        if (buffer < 2) buffer = 2;

        int cap = needs.Length;
        int limit = n < cap ? n : cap;
        for (int i = 0; i < limit; i++)
        {
            needs[i] = i < served.Length && i < requireCounts.Length && served[i] < requireCounts[i] * buffer
                ? requires[i]
                : 0;
        }
        for (int i = limit; i < cap; i++)
        {
            needs[i] = 0;
        }
    }

    internal static bool FillLabAssembleNeeds(
        int[] requires,
        int[] requireCounts,
        int[] served,
        int[] needs,
        int speedOverride,
        int timeSpend,
        bool hasNextLab = false)
    {
        int n = requires.Length;
        int buffer = timeSpend > 5400000 ? 6 : 3 * ((speedOverride + 5001) / 10000) + 3;
        // UpdateOutputToNext keeps a batch plus a reserve and only transfers the excess.
        int headroom = hasNextLab ? (timeSpend > 5400000 ? 2 : 2 + speedOverride / 20000) : 0;
        if (n <= VanillaNeedSlots)
        {
            int i = 0;
            while (i < n && i < requireCounts.Length && requireCounts[i] <= buffer - headroom) i++;
            if (i == n) return false;
        }

        int cap = needs.Length;
        int limit = n < cap ? n : cap;
        for (int i = 0; i < limit; i++)
        {
            needs[i] = i < served.Length && i < requireCounts.Length && served[i] < Math.Max(buffer, (long)requireCounts[i] + headroom)
                ? requires[i]
                : 0;
        }
        for (int i = limit; i < cap; i++)
        {
            needs[i] = 0;
        }
        return true;
    }

    internal static int TryInsertIntoServed(
        int[] requires,
        int[] served,
        int[] incServed,
        int itemId,
        byte itemCount,
        byte itemInc,
        out byte remainInc)
    {
        remainInc = itemInc;
        int limit = requires.Length;
        if (served.Length < limit) limit = served.Length;
        if (incServed.Length < limit) limit = incServed.Length;
        for (int i = 0; i < limit; i++)
        {
            if (requires[i] != itemId) continue;
            served[i] += itemCount;
            incServed[i] += itemInc;
            remainInc = 0;
            return itemCount;
        }
        return 0;
    }

    internal static int TryPickFromProduced(int[]? products, int[]? produced, int filter, int[] needs)
    {
        if (products == null || produced == null) return 0;
        int limit = products.Length < produced.Length ? products.Length : produced.Length;
        for (int i = 0; i < limit; i++)
        {
            int id = products[i];
            if (id <= 0 || produced[i] <= 0) continue;
            if (filter != 0 && filter != id) continue;
            if (!ContainsNeed(needs, id)) continue;
            produced[i]--;
            return id;
        }
        return 0;
    }

    internal static float AssemblerWindowRequiredWidth(float baseWidth, float servingX, int inputCount)
    {
        if (inputCount <= 0) return baseWidth;
        float needed = servingX + ServingCellWidth * inputCount + 4f + ServingRightPadding;
        return needed > baseWidth ? needed : baseWidth;
    }
}
