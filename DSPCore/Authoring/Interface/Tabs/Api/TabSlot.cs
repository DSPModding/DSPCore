using System;

namespace DSPCore;

/// <summary>
/// 表示一个已分配的原型分页槽位。
/// Represents an assigned proto tab slot.
/// </summary>
/// <param name="Value">游戏分类编号。Game category value.</param>
public readonly partial record struct TabSlot(int Value)
{
    /// <summary>
    /// 第一个 DSPCore 自定义分页槽位。
    /// First DSPCore custom tab slot.
    /// </summary>
    public const int FirstCustomValue = 3;

    /// <summary>
    /// 获取原版第 1 或第 2 页的槽位。
    /// Gets the slot for vanilla page 1 or 2.
    /// </summary>
    public static TabSlot Vanilla(int page)
    {
        if (page is not (1 or 2)) throw new ArgumentOutOfRangeException(nameof(page), page, "Vanilla page must be 1 or 2.");
        return new TabSlot(page);
    }

    /// <summary>
    /// 按当前页、行号（1..9）和列号（1..99）生成物品或配方的原生格位。
    /// Encodes an item or recipe cell on this page using a row in 1..9 and column in 1..99.
    /// </summary>
    public int GridIndex(int row, int index) => GridIndex(Value, row, index);

    /// <summary>
    /// 获取这个槽位的游戏分类编号。
    /// Gets the game category value for this slot.
    /// </summary>
    /// <returns>游戏分类编号。Game category value.</returns>
    internal int ToCategory()
    {
        return Value;
    }
}
