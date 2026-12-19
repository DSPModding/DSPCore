using System;

namespace DSPCore;

/// <summary>
/// 配方溢出掩码的位定义，位 0 到 4 对应第 1 到第 5 项产物，位 5 表示全部产物。
/// Bit definitions for recipe overflow masks; bits 0 through 4 select products 1 through 5 and bit 5 enables all products.
/// </summary>
public static class RecipeOverflowMasks
{
    /// <summary>
    /// 不允许任何产物溢出。
    /// No product is allowed to overflow.
    /// </summary>
    public const int None = 0;

    /// <summary>
    /// 允许第 1 项产物溢出。
    /// Allows the first product to overflow.
    /// </summary>
    public const int FirstProduct = 1;

    /// <summary>
    /// 允许第 2 项产物溢出。
    /// Allows the second product to overflow.
    /// </summary>
    public const int SecondProduct = 2;

    /// <summary>
    /// 允许第 3 项产物溢出。
    /// Allows the third product to overflow.
    /// </summary>
    public const int ThirdProduct = 4;

    /// <summary>
    /// 允许第 4 项产物溢出。
    /// Allows the fourth product to overflow.
    /// </summary>
    public const int FourthProduct = 8;

    /// <summary>
    /// 允许第 5 项产物溢出。
    /// Allows the fifth product to overflow.
    /// </summary>
    public const int FifthProduct = 16;

    /// <summary>
    /// 允许全部产物溢出，与 ProjectGenesis 数据位布局兼容。
    /// Allows every product to overflow, compatible with the ProjectGenesis data bit layout.
    /// </summary>
    public const int All = 32;

    /// <summary>
    /// 第 1 到第 5 项产物的位集合。
    /// Bit mask covering the first through fifth products.
    /// </summary>
    public const int Products = FirstProduct | SecondProduct | ThirdProduct | FourthProduct | FifthProduct;

    internal const int ValidMask = Products | All;
}

/// <summary>
/// 提供配方耗电倍率和产物溢出策略的作者侧扩展方法。
/// Provides author-facing extension methods for recipe power factor and product overflow policy.
/// </summary>
public static class RecipeProjectionExtensions
{
    /// <summary>
    /// 控制该配方的物品提示是否追加耗电和溢出说明，默认显示。
    /// Controls whether the item tooltip includes power and overflow hints for this recipe, enabled by default.
    /// </summary>
    public static RecipeProto SetRecipeHints(this RecipeProto recipe, bool enabled)
    {
        if (recipe == null) throw new ArgumentNullException(nameof(recipe));
        RecipeProjectionRuntime.SetRecipeHints(recipe, enabled);
        return recipe;
    }

    /// <summary>
    /// 设置配方额外耗电倍率，默认值为 1。
    /// Sets the recipe extra power factor; the default is 1.
    /// </summary>
    /// <param name="recipe">配方原型。Recipe proto.</param>
    /// <param name="powerFactor">耗电倍率，必须大于等于 1。Power factor; must be at least 1.</param>
    /// <returns>同一个配方原型，便于继续链式调用。The same recipe proto for chaining.</returns>
    public static RecipeProto SetPowerFactor(this RecipeProto recipe, int powerFactor)
    {
        if (recipe == null)
        {
            throw new ArgumentNullException(nameof(recipe));
        }

        if (powerFactor < RecipeProjectionRuntime.DefaultPowerFactor)
        {
            throw new ArgumentOutOfRangeException(nameof(powerFactor), powerFactor, "Power factor must be at least 1.");
        }

        RecipeProjectionRuntime.SetPowerFactor(recipe, powerFactor);
        return recipe;
    }

    /// <summary>
    /// 读取配方额外耗电倍率，未声明时返回默认值 1。
    /// Gets the recipe extra power factor, returning the default 1 when undeclared.
    /// </summary>
    /// <param name="recipe">配方原型。Recipe proto.</param>
    /// <returns>耗电倍率。Power factor.</returns>
    public static int GetPowerFactor(this RecipeProto recipe)
    {
        if (recipe == null)
        {
            throw new ArgumentNullException(nameof(recipe));
        }

        return RecipeProjectionRuntime.GetPowerFactor(recipe);
    }

    /// <summary>
    /// 设置配方产物溢出掩码，默认值为 0。
    /// Sets the recipe product overflow mask; the default is 0.
    /// </summary>
    /// <param name="recipe">配方原型。Recipe proto.</param>
    /// <param name="overflowMask">由 RecipeOverflowMasks 组合出的溢出掩码。Overflow mask composed from RecipeOverflowMasks.</param>
    /// <returns>同一个配方原型，便于继续链式调用。The same recipe proto for chaining.</returns>
    public static RecipeProto SetOverflowMask(this RecipeProto recipe, int overflowMask)
    {
        if (recipe == null)
        {
            throw new ArgumentNullException(nameof(recipe));
        }

        if (overflowMask < 0 || (overflowMask & ~RecipeOverflowMasks.ValidMask) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(overflowMask), overflowMask, "Overflow mask must only use bits 0 through 5.");
        }

        RecipeProjectionRuntime.SetOverflowMask(recipe, overflowMask);
        return recipe;
    }

    /// <summary>
    /// 读取配方产物溢出掩码，未声明时返回默认值 0。
    /// Gets the recipe product overflow mask, returning the default 0 when undeclared.
    /// </summary>
    /// <param name="recipe">配方原型。Recipe proto.</param>
    /// <returns>溢出掩码。Overflow mask.</returns>
    public static int GetOverflowMask(this RecipeProto recipe)
    {
        if (recipe == null)
        {
            throw new ArgumentNullException(nameof(recipe));
        }

        return RecipeProjectionRuntime.GetOverflowMask(recipe);
    }
}
