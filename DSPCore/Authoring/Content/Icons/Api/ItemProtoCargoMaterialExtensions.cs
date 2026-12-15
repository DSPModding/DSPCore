using System;

namespace DSPCore;

/// <summary>
/// 提供物品传送带货物材质的链式配置扩展。
/// Provides chainable cargo material configuration extensions for item protos.
/// </summary>
public static class ItemProtoCargoMaterialExtensions
{
    /// <summary>
    /// 设置物品传送带货物的完整材质参数，图集创建时按最终编号应用。
    /// Sets the full cargo material parameters for an item, applied using its final id when the atlas is created.
    /// </summary>
    /// <param name="item">物品原型。Item proto.</param>
    /// <param name="desc">货物材质描述，名称、编号、贴图和提交标记不参与图集写入。Cargo material descriptor; name, id, texture, and commit do not affect atlas output.</param>
    /// <returns>同一个物品原型，便于继续链式调用。The same item proto for chaining.</returns>
    public static ItemProto SetCargoIconDesc(this ItemProto item, IconToolNew.IconDesc desc)
    {
        if (item == null) throw new ArgumentNullException(nameof(item));
        if (desc == null) throw new ArgumentNullException(nameof(desc));
        CargoIconColors.Register(item, desc);
        return item;
    }
}
