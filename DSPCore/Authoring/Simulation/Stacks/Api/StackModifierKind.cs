namespace DSPCore;

/// <summary>选择堆叠修饰器的计算方式。 Selects how a stack modifier changes capacity.</summary>
public enum StackModifierKind
{
    /// <summary>在基础数量上平加。 Adds a flat amount to the base capacity.</summary>
    FlatAdd,
    /// <summary>增加比例，1 表示增加 100%。 Adds a ratio, where 1 means an extra 100%.</summary>
    AddBonus,
    /// <summary>按倍率缩放数量。 Scales the capacity by a factor.</summary>
    Multiply
}
