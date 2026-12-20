using System;

namespace DSPCore;

/// <summary>提供配方投射的刷新入口。Provides access to recipe projection refresh.</summary>
public static class Recipes
{
    /// <summary>在主线程按当前配方编号刷新耗电、溢出和基础类型查表。Refreshes power, overflow and base-type lookups by current recipe ID on the main thread.</summary>
    public static void Rebuild() => RecipeProjectionRuntime.Rebuild();
}

/// <summary>使用绑定的模组身份登记配方。Registers recipes for the bound mod.</summary>
public static class ModRecipeExtensions
{
    /// <summary>登记配方并返回原对象。Registers the recipe and returns the original object.</summary>
    public static RecipeProto RegisterRecipe(this ModContext mod, RecipeProto proto,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.RegisterRecipe(proto, mod.Guid, phase, purpose);
        return proto;
    }

    /// <summary>登记带稳定键的配方并返回原对象。Registers the recipe with a stable key and returns the original object.</summary>
    public static RecipeProto RegisterRecipe(this ModContext mod, RecipeProto proto, ProtoStableId stableId,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.RegisterRecipe(proto, mod.Guid, stableId, phase, purpose);
        return proto;
    }
}
