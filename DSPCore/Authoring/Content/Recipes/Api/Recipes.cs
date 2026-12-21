using System;

namespace DSPCore;

/// <summary>提供配方投射的刷新入口。Provides access to recipe projection refresh.</summary>
public static class ModRecipeExtensions
{
    /// <summary>在主线程按当前配方编号刷新耗电、溢出和基础类型查表。Refreshes power, overflow and base-type lookups by current recipe ID on the main thread.</summary>
    public static void RebuildRecipes(this ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        RecipeProjectionRuntime.Rebuild();
    }
}
