using System;

namespace DSPCore;

/// <summary>为绑定的模组登记物品提示属性。Registers item tooltip properties for the bound mod.</summary>
public static class ModItemExtensions
{
    /// <summary>为物品对象登记提示属性并跟随其编号变化。Binds a tooltip property to an item across ID changes.</summary>
    public static ItemProto SetPropertyDisplay(this ModContext mod, ItemProto item, int descField, Func<string>? name = null, Func<string>? value = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        ContentPresentationRuntime.RegisterItemProperty(item, descField, mod.Guid, name, value);
        return item;
    }

    /// <summary>按当前物品编号登记提示属性，冲突时返回 false。Registers a tooltip property by current item ID and returns false on conflict.</summary>
    public static bool SetPropertyDisplay(this ModContext mod, int itemId, int descField, Func<string>? name = null, Func<string>? value = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return ContentPresentationRuntime.RegisterItemProperty(itemId, descField, mod.Guid, name, value);
    }
}
