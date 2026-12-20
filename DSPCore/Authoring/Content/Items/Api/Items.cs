using System;

namespace DSPCore;

/// <summary>
/// 物品原型注册入口。
/// Author-facing item proto registration entry point.
/// </summary>
public static class Items
{
    /// <summary>
    /// 注册一个物品原型并返回原对象，便于链式作者调用。
    /// Registers an item proto and returns the same object for author-side chaining.
    /// </summary>
    public static ItemProto Register(ItemProto proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        Register((object)proto, ownerModGuid, phase, purpose);
        return proto;
    }

    /// <summary>
    /// 注册一个带稳定身份的物品原型并返回原对象，便于链式作者调用。
    /// Registers an item proto with a stable identity and returns the same object for author-side chaining.
    /// </summary>
    /// <param name="proto">物品原型。Item proto.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>同一个物品原型，便于继续链式调用。The same item proto for chaining.</returns>
    public static ItemProto Register(ItemProto proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        DspCore.ProtoRegistration.RegisterItem(proto, ownerModGuid, stableId, phase, purpose);
        return proto;
    }

    /// <summary>
    /// 注册一个物品原型。
    /// Registers an item proto.
    /// </summary>
    public static void Register(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterItem(proto, ownerModGuid, phase, purpose);
    }

    /// <summary>
    /// 为指定物品的自定义 DescFields 属性键注册名称和数值显示，属性键须不小于 80 以避开原版属性键；其他模组已占用同一物品同一键时保留先注册者并记录冲突诊断。
    /// Registers the name and value display for a custom DescFields property key of one item; keys must be at least 80 to stay clear of vanilla keys, and the same item and key owned by another mod keeps the first registration and records a conflict diagnostic.
    /// </summary>
    /// <param name="itemId">物品原型 ID。Item proto ID.</param>
    /// <param name="descField">DescFields 中的属性键。Property key stored in DescFields.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="name">属性名称提供器，null 表示保留原版名称。Property name provider; null keeps the vanilla name.</param>
    /// <param name="value">属性数值提供器，null 表示保留原版数值。Property value provider; null keeps the vanilla value.</param>
    /// <returns>true 表示已登记；false 表示该物品属性键被其他模组占用。True when registered; false when another mod owns the item property key.</returns>
    public static bool SetPropertyDisplay(int itemId, int descField, string ownerModGuid, Func<string>? name, Func<string>? value)
    {
        return ContentPresentationRuntime.RegisterItemProperty(itemId, descField, ownerModGuid, name, value);
    }
}

/// <summary>使用绑定的模组身份登记物品。Registers items for the bound mod.</summary>
public static class ModItemExtensions
{
    /// <summary>登记物品并返回原对象。Registers an item and returns the original object.</summary>
    public static ItemProto RegisterItem(this ModContext mod, ItemProto proto,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return Items.Register(proto, mod.Guid, phase, purpose);
    }

    /// <summary>登记带稳定键的物品并返回原对象。Registers an item with a stable key and returns the original object.</summary>
    public static ItemProto RegisterItem(this ModContext mod, ItemProto proto, ProtoStableId stableId,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return Items.Register(proto, mod.Guid, stableId, phase, purpose);
    }

    /// <summary>为物品对象登记提示属性并跟随其编号变化。Binds a tooltip property to an item across ID changes.</summary>
    public static ItemProto SetPropertyDisplay(this ModContext mod, ItemProto item, int descField, Func<string>? name, Func<string>? value)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return item.SetPropertyDisplay(descField, mod.Guid, name, value);
    }

    /// <summary>按当前物品编号登记提示属性，冲突时返回 false。Registers a tooltip property by current item ID and returns false on conflict.</summary>
    public static bool SetPropertyDisplay(this ModContext mod, int itemId, int descField, Func<string>? name, Func<string>? value)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return Items.SetPropertyDisplay(itemId, descField, mod.Guid, name, value);
    }
}
