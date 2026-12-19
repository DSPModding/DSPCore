using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace DSPCore;

internal static class RecipeProjectionRuntime
{
    internal const int DefaultPowerFactor = 1;
    internal const int DefaultOverflowMask = RecipeOverflowMasks.None;
    private const string HintColorStart = "<color=\"#FD965ECC\">";
    private const string HintColorEnd = "</color>";

    private static readonly Dictionary<RecipeProto, int> DeclaredPowerFactors = new(ReferenceComparer<RecipeProto>.Instance);
    private static readonly Dictionary<RecipeProto, int> DeclaredOverflowMasks = new(ReferenceComparer<RecipeProto>.Instance);
    private static readonly HashSet<RecipeProto> HiddenHints = new(ReferenceComparer<RecipeProto>.Instance);
    private static readonly Dictionary<RecipeProto, ERecipeType> BaseRecipeTypes = new(ReferenceComparer<RecipeProto>.Instance);
    private static int[] powerFactorsByRecipeId = new[] { DefaultPowerFactor };
    private static int[] overflowMasksByRecipeId = new int[1];
    private static ERecipeType[] baseRecipeTypesByRecipeId = new[] { ERecipeType.None };

    internal static void SetRecipeHints(RecipeProto recipe, bool enabled)
    {
        if (enabled) HiddenHints.Remove(recipe);
        else HiddenHints.Add(recipe);
    }

    internal static void SetPowerFactor(RecipeProto recipe, int powerFactor)
    {
        DeclaredPowerFactors[recipe] = powerFactor;
    }

    internal static void SetOverflowMask(RecipeProto recipe, int overflowMask)
    {
        DeclaredOverflowMasks[recipe] = overflowMask;
    }

    internal static int GetPowerFactor(RecipeProto recipe)
    {
        return DeclaredPowerFactors.TryGetValue(recipe, out var factor) ? factor : GetPowerFactor(recipe.ID);
    }

    internal static int GetOverflowMask(RecipeProto recipe)
    {
        return DeclaredOverflowMasks.TryGetValue(recipe, out var mask) ? mask : GetOverflowMask(recipe.ID);
    }

    /// <summary>
    /// 记录配方在自定义类型投影前的原版类型。Records a recipe's base type before custom type projection.
    /// </summary>
    internal static void RecordBaseRecipeType(RecipeProto recipe, ERecipeType recipeType)
    {
        if (IsVanillaRecipeType(recipeType) || !BaseRecipeTypes.ContainsKey(recipe))
        {
            BaseRecipeTypes[recipe] = recipeType;
        }
    }

    /// <summary>
    /// 按最终配方 ID 重建只读查表。Rebuilds the read-only lookup tables by final recipe ID.
    /// </summary>
    internal static void Rebuild()
    {
        var recipes = LDB.recipes?.dataArray;
        var maxId = 0;
        if (recipes != null)
        {
            for (var i = 0; i < recipes.Length; i++)
            {
                var recipe = recipes[i];
                if (recipe != null && recipe.ID > maxId && recipe.ID < 12000)
                {
                    maxId = recipe.ID;
                }
            }
        }

        var powers = CreateTable(maxId + 1, DefaultPowerFactor);
        var masks = new int[maxId + 1];
        var baseTypes = new ERecipeType[maxId + 1];
        if (recipes != null)
        {
            for (var i = 0; i < recipes.Length; i++)
            {
                var recipe = recipes[i];
                if (recipe == null)
                {
                    continue;
                }

                var id = recipe.ID;
                if (id <= 0 || id >= powers.Length)
                {
                    continue;
                }

                if (DeclaredPowerFactors.TryGetValue(recipe, out var factor))
                {
                    powers[id] = factor;
                }

                if (DeclaredOverflowMasks.TryGetValue(recipe, out var mask))
                {
                    masks[id] = mask;
                }

                var baseType = recipe.Type;
                if (IsVanillaRecipeType(baseType) || !BaseRecipeTypes.TryGetValue(recipe, out var recorded))
                {
                    BaseRecipeTypes[recipe] = baseType;
                }
                else
                {
                    baseType = recorded;
                }

                baseTypes[id] = baseType;
            }
        }

        powerFactorsByRecipeId = powers;
        overflowMasksByRecipeId = masks;
        baseRecipeTypesByRecipeId = baseTypes;
    }

    internal static int GetPowerFactor(int recipeId)
    {
        var table = powerFactorsByRecipeId;
        return (uint)recipeId < (uint)table.Length ? table[recipeId] : DefaultPowerFactor;
    }

    internal static int GetOverflowMask(int recipeId)
    {
        var table = overflowMasksByRecipeId;
        return (uint)recipeId < (uint)table.Length ? table[recipeId] : DefaultOverflowMask;
    }

    internal static ERecipeType GetEffectiveRecipeType(int recipeId, ERecipeType fallback)
    {
        var table = baseRecipeTypesByRecipeId;
        return (uint)recipeId < (uint)table.Length && table[recipeId] != ERecipeType.None ? table[recipeId] : fallback;
    }

    private static bool IsVanillaRecipeType(ERecipeType recipeType)
    {
        var value = (int)recipeType;
        return (value >= (int)ERecipeType.None && value <= (int)ERecipeType.Fractionate) || recipeType == ERecipeType.Research;
    }

    internal static bool TryComputeRequiredEnergy(
        int recipeId,
        bool replicating,
        int speedOverride,
        int extraPowerRatio,
        long workEnergyPerTick,
        out long requiredEnergy)
    {
        requiredEnergy = 0;
        if (!replicating)
        {
            return false;
        }

        var factor = GetPowerFactor(recipeId);
        if (factor < 2)
        {
            return false;
        }

        requiredEnergy = ComputeRequiredEnergy(factor, speedOverride, extraPowerRatio, workEnergyPerTick);
        return true;
    }

    internal static long ComputeRequiredEnergy(int powerFactor, int speedOverride, int extraPowerRatio, long workEnergyPerTick)
    {
        var extraEnergy = (long)speedOverride * powerFactor / 2;
        return (extraEnergy + workEnergyPerTick) * (1000 + extraPowerRatio) / 1000;
    }

    internal static long ComputeExtraPowerWatts(int recipeId, int speedOverride, int extraPowerRatio)
    {
        var factor = GetPowerFactor(recipeId);
        if (factor < 2)
        {
            return 0;
        }

        return (long)speedOverride * factor / 2 * (1000 + extraPowerRatio) / 100 * 6;
    }

    internal static bool IsProductAllowed(int overflowMask, int productIndex)
    {
        if ((overflowMask & RecipeOverflowMasks.All) != 0)
        {
            return true;
        }

        return productIndex >= 0 && productIndex < 5 && (overflowMask & (1 << productIndex)) != 0;
    }

    internal static int ProductLimit(int recipeId, ERecipeType recipeType, int productCount)
    {
        return ProductLimit(GetEffectiveRecipeType(recipeId, recipeType), productCount);
    }

    internal static int ProductLimit(ERecipeType recipeType, int productCount)
    {
        if (productCount <= 0)
        {
            return 0;
        }

        switch (recipeType)
        {
            case ERecipeType.Smelt:
                return 100;
            case ERecipeType.Assemble:
                return productCount * 10;
            default:
                return productCount * 20;
        }
    }

    /// <summary>
    /// 执行多产物配方的产物入账与溢出策略。Runs product accounting and overflow policy for multi-product recipes.
    /// </summary>
    internal static bool TryProduceProducts(
        ERecipeType recipeType,
        int overflowMask,
        int[] products,
        int[] productCounts,
        int[] produced,
        int[] productRegister)
    {
        var length = products.Length;
        if (length == 0)
        {
            return true;
        }

        if (overflowMask == 0)
        {
            for (var i = 0; i < length; i++)
            {
                if (IsProductFull(recipeType, produced[i], productCounts[i]))
                {
                    return false;
                }
            }

            for (var i = 0; i < length; i++)
            {
                var count = productCounts[i];
                produced[i] += count;
                var product = products[i];
                lock (productRegister)
                {
                    productRegister[product] += count;
                }
            }

            return true;
        }

        var overflowCount = 0;
        for (var i = 0; i < length; i++)
        {
            if (!IsProductFull(recipeType, produced[i], productCounts[i]))
            {
                continue;
            }

            if (!IsProductAllowed(overflowMask, i))
            {
                return false;
            }

            overflowCount++;
        }

        if (overflowCount == length)
        {
            return false;
        }

        for (var i = 0; i < length; i++)
        {
            var count = productCounts[i];
            if (IsProductAllowed(overflowMask, i) && IsProductFull(recipeType, produced[i], count))
            {
                // 分拣器可能只取走一件；放不下整批时不能凭空补齐库存。
                produced[i] = Math.Min(produced[i], ProductLimit(recipeType, count));
                continue;
            }

            produced[i] += count;
            var product = products[i];
            lock (productRegister)
            {
                productRegister[product] += count;
            }
        }

        return true;
    }

    internal static bool TryProduceProductsForRecipe(
        int recipeId,
        ERecipeType recipeType,
        int overflowMask,
        int[] products,
        int[] productCounts,
        int[] produced,
        int[] productRegister)
    {
        return TryProduceProducts(
            GetEffectiveRecipeType(recipeId, recipeType),
            overflowMask,
            products,
            productCounts,
            produced,
            productRegister);
    }

    internal static bool TryProduceExtraProducts(
        int recipeId,
        ERecipeType recipeType,
        int overflowMask,
        int[] products,
        int[] productCounts,
        int[] produced,
        int[] productRegister)
    {
        if (overflowMask == 0)
        {
            return false;
        }

        var effectiveType = GetEffectiveRecipeType(recipeId, recipeType);
        for (var i = 0; i < products.Length; i++)
        {
            var count = productCounts[i];
            if (IsProductAllowed(overflowMask, i) && IsProductFull(effectiveType, produced[i], count))
            {
                // 满仓允许溢出的产物在增产周期同样跳过，不虚增产量统计。
                continue;
            }

            produced[i] += count;
            var product = products[i];
            lock (productRegister)
            {
                productRegister[product] += count;
            }
        }

        return true;
    }

    private static bool IsProductFull(ERecipeType recipeType, int produced, int productCount)
    {
        if (recipeType == ERecipeType.Smelt)
        {
            return produced + productCount > 100;
        }

        var maxProducts = recipeType == ERecipeType.Assemble ? 9 : 19;
        return produced > productCount * maxProducts;
    }

    internal static string ResolveRecipeDescription(RecipeProto? recipe, string? original)
    {
        var result = original ?? string.Empty;
        if (recipe == null || HiddenHints.Contains(recipe))
        {
            return result;
        }

        var factor = GetPowerFactor(recipe.ID);
        var mask = GetOverflowMask(recipe.ID);
        if (factor < 2 && mask == 0)
        {
            return result;
        }

        var zh = Localization.isZHCN;
        if (!zh && Localization.CurrentLanguageLCID != Localization.LCID_ENUS) return result;
        var builder = new StringBuilder(result);
        if (mask != 0)
        {
            var overflowText = DescribeOverflow(mask, zh);
            if (!string.IsNullOrEmpty(overflowText))
            {
                builder.Append('\n').Append(HintColorStart).Append(overflowText).Append(HintColorEnd);
            }
        }

        if (factor >= 2)
        {
            builder.Append('\n')
                .Append(HintColorStart)
                .Append(zh ? "额外功率：" : "Extra power: ")
                .Append(ComputeExtraPowerWatts(recipe.ID, 10000, 0) / 1000)
                .Append(zh ? " kW（1 倍速，无增产）" : " kW (1× speed, no proliferation)")
                .Append(HintColorEnd);
        }

        return builder.ToString();
    }

    private static string? DescribeOverflow(int mask, bool zh)
    {
        if ((mask & RecipeOverflowMasks.All) != 0)
        {
            return zh ? "此配方允许所有产物溢出运行" : "This recipe allows all products to overflow.";
        }

        var count = 0;
        var builder = new StringBuilder();
        for (var i = 0; i < 5; i++)
        {
            if ((mask & (1 << i)) == 0)
            {
                continue;
            }

            if (count++ > 0)
            {
                builder.Append(zh ? "、" : ", ");
            }

            builder.Append(i + 1);
        }

        if (count == 0)
        {
            return null;
        }

        return zh
            ? $"此配方允许第 {builder} 项产物溢出运行"
            : $"This recipe allows products {builder} to overflow.";
    }

    private static int[] CreateTable(int length, int defaultValue)
    {
        var table = new int[length];
        if (defaultValue != 0)
        {
            for (var i = 0; i < table.Length; i++)
            {
                table[i] = defaultValue;
            }
        }

        return table;
    }

    internal static void ResetForTests()
    {
        DeclaredPowerFactors.Clear();
        DeclaredOverflowMasks.Clear();
        BaseRecipeTypes.Clear();
        HiddenHints.Clear();
        powerFactorsByRecipeId = new[] { DefaultPowerFactor };
        overflowMasksByRecipeId = new int[1];
        baseRecipeTypesByRecipeId = new[] { ERecipeType.None };
    }

    private sealed class ReferenceComparer<T> : IEqualityComparer<T> where T : class
    {
        internal static readonly ReferenceComparer<T> Instance = new();

        public bool Equals(T? x, T? y)
        {
            return ReferenceEquals(x, y);
        }

        public int GetHashCode(T obj)
        {
            return RuntimeHelpers.GetHashCode(obj);
        }
    }
}
