namespace DSPCore;

/// <summary>选择增产修饰器如何影响曲线。 Selects how a proliferator modifier changes the curve.</summary>
public enum ProliferatorModifierKind
{
    /// <summary>为匹配的点数设置基础增幅。 Sets the base bonus at the matching levels.</summary>
    SetLevelBase,
    /// <summary>增加增幅，0.05 表示增加五个百分点。 Adds a bonus, where 0.05 means five percentage points.</summary>
    AddBonus,
    /// <summary>按倍率缩放聚合后的增幅。 Scales the aggregated bonus by a factor.</summary>
    Multiply
}
