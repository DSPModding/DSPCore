using System;

namespace DSPCore;

/// <summary>
/// 提供 DSP 原生 GridIndex 编码辅助。
/// Provides helpers for encoding DSP native GridIndex values.
/// </summary>
public static class GridIndexes
{
    /// <summary>
    /// 从分页槽位、行和格子编号生成物品或配方 GridIndex。
    /// Creates an item or recipe GridIndex from a tab slot, row, and index.
    /// </summary>
    /// <param name="tab">分页槽位。Tab slot.</param>
    /// <param name="row">行编号，须为 1..9。Row number, in 1..9.</param>
    /// <param name="index">格子编号，须为 1..99。Cell index, in 1..99.</param>
    /// <returns>DSP 原生 GridIndex。DSP native GridIndex.</returns>
    public static int From(TabSlot tab, int row, int index)
    {
        return From(tab.Value, row, index);
    }

    /// <summary>
    /// 从游戏分类编号、行和格子编号生成物品或配方 GridIndex。
    /// Creates an item or recipe GridIndex from a game category value, row, and index.
    /// </summary>
    /// <param name="tab">游戏分类编号，须为正数。Game category value, which must be positive.</param>
    /// <param name="row">行编号，须为 1..9，避免进位到相邻分类。Row number in 1..9 so it cannot carry into another category.</param>
    /// <param name="index">格子编号，须为 1..99，避免进位到相邻行。Cell index in 1..99 so it cannot carry into another row.</param>
    /// <returns>DSP 原生 GridIndex。DSP native GridIndex.</returns>
    /// <exception cref="ArgumentOutOfRangeException">分类、行或格子编号超出可编码范围。Thrown when the category, row, or cell index is outside the encodable range.</exception>
    public static int From(int tab, int row, int index)
    {
        if (tab <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tab), tab, "Game category must be positive.");
        }

        if (row < 1 || row > 9)
        {
            throw new ArgumentOutOfRangeException(nameof(row), row, "Row must be in 1..9 so it cannot carry into another category.");
        }

        if (index < 1 || index > 99)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Cell index must be in 1..99 so it cannot carry into another row.");
        }

        long value = (long)tab * 1000 + row * 100 + index;
        if (value > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(tab), tab, "GridIndex exceeds the Int32 range.");
        }

        return (int)value;
    }
}
