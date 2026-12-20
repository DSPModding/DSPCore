using System;

namespace DSPCore;

/// <summary>使用绑定的模组身份登记物品。Registers items for the bound mod.</summary>
public static class ModItemExtensions
{
    /// <summary>登记物品并返回原对象。Registers the item and returns the original object.</summary>
    public static ItemProto RegisterItem(this ModContext mod, ItemProto proto,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.RegisterItem(proto, mod.Guid, phase, purpose);
        return proto;
    }

    /// <summary>登记带稳定键的物品并返回原对象。Registers the item with a stable key and returns the original object.</summary>
    public static ItemProto RegisterItem(this ModContext mod, ItemProto proto, ProtoStableId stableId,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.RegisterItem(proto, mod.Guid, stableId, phase, purpose);
        return proto;
    }

    /// <summary>为物品对象登记提示属性并跟随其编号变化。Binds a tooltip property to an item across ID changes.</summary>
    public static ItemProto SetPropertyDisplay(this ModContext mod, ItemProto item, int descField, Func<string>? name, Func<string>? value)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        ContentPresentationRuntime.RegisterItemProperty(item, descField, mod.Guid, name, value);
        return item;
    }

    /// <summary>按当前物品编号登记提示属性，冲突时返回 false。Registers a tooltip property by current item ID and returns false on conflict.</summary>
    public static bool SetPropertyDisplay(this ModContext mod, int itemId, int descField, Func<string>? name, Func<string>? value)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return ContentPresentationRuntime.RegisterItemProperty(itemId, descField, mod.Guid, name, value);
    }
}
