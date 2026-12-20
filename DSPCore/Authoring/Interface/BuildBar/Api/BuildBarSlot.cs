namespace DSPCore;

/// <summary>
/// 描述一个建造栏槽位。
/// Describes a build bar slot.
/// </summary>
/// <param name="Category">建造栏分类，从 1 开始。Build bar category, starting from 1.</param>
/// <param name="Row">建造栏行号，从 1 开始。Build bar row, starting from 1.</param>
/// <param name="Index">按钮索引。Button index.</param>
public sealed record BuildBarSlot(int Category, int Row, int Index);
