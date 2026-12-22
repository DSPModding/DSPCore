using System;

namespace DSPCore;

public static partial class ModExtensions
{
    /// <summary>在主线程按当前配方编号刷新耗电、溢出和基础类型查表。Refreshes power, overflow and base-type lookups by current recipe ID on the main thread.</summary>
    public static void RebuildRecipes(this ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        RecipeProjectionRuntime.Rebuild();
    }
}
