using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>指定计算器可显示的参数控件。 Specifies the kind of control a calculator can display.</summary>
public enum ProductionParameterKind
{
    /// <summary>关闭为 0，开启为 1。 Uses 0 for off and 1 for on.</summary>
    Bool,
    /// <summary>有上下限的整数。 Selects an integer in an inclusive range.</summary>
    IntRange,
    /// <summary>从列出的值中选择。 Selects one of the listed values.</summary>
    Enum
}

/// <summary>把枚举值与显示名称键配对。 Pairs an enum value with its localization key.</summary>
public sealed record ProductionEnumOption(int Value, string DisplayNameKey);

/// <summary>描述可覆盖的整数参数及其取值规则。 Describes an optional integer parameter and its resolution rules.</summary>
public sealed class ProductionParameterSpec
{
    /// <summary>创建参数并校验取值范围和枚举选项。 Creates a parameter and validates its range and choices.</summary>
    public ProductionParameterSpec(string Key, string DisplayNameKey, ProductionParameterKind Kind, int DefaultValue,
        int Min = 0, int Max = 1, IReadOnlyList<ProductionEnumOption>? Options = null, Func<GameHistoryData?, int>? GetCurrentValue = null)
    {
        if (string.IsNullOrWhiteSpace(Key)) throw new ArgumentException("Parameter key is required.", nameof(Key));
        if (string.IsNullOrWhiteSpace(DisplayNameKey)) throw new ArgumentException("Display name key is required.", nameof(DisplayNameKey));
        this.Key = Key;
        this.DisplayNameKey = DisplayNameKey;
        this.Kind = Kind;
        this.GetCurrentValue = GetCurrentValue;
        switch (Kind)
        {
            case ProductionParameterKind.Bool:
                this.Min = 0;
                this.Max = 1;
                break;
            case ProductionParameterKind.IntRange:
                if (Max < Min) throw new ArgumentOutOfRangeException(nameof(Max), "Max must be at least Min.");
                this.Min = Min;
                this.Max = Max;
                break;
            case ProductionParameterKind.Enum:
                var values = new HashSet<int>();
                if (Options == null || Options.Count == 0 || Options.Any(option => option == null ||
                    string.IsNullOrWhiteSpace(option.DisplayNameKey) || !values.Add(option.Value)))
                    throw new ArgumentException("Enum options require unique values and nonempty labels.", nameof(Options));
                if (!values.Contains(DefaultValue)) throw new ArgumentOutOfRangeException(nameof(DefaultValue), "Choose a listed value.");
                this.Options = Array.AsReadOnly(Options.ToArray());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(Kind));
        }

        if (Kind != ProductionParameterKind.Enum && (DefaultValue < this.Min || DefaultValue > this.Max))
            throw new ArgumentOutOfRangeException(nameof(DefaultValue), "Default value is outside the parameter range.");
        this.DefaultValue = DefaultValue;
    }

    /// <summary>过程内唯一的参数键。 Identifies this parameter within the process.</summary>
    public string Key { get; }
    /// <summary>参数的本地化键。 Gives the parameter's localization key.</summary>
    public string DisplayNameKey { get; }
    /// <summary>参数类型。 Specifies the control kind.</summary>
    public ProductionParameterKind Kind { get; }
    /// <summary>没有覆盖值或读取器时的值。 Supplies the value when no override or reader exists.</summary>
    public int DefaultValue { get; }
    /// <summary>数值下限，含端点。 Gives the inclusive numeric minimum.</summary>
    public int Min { get; }
    /// <summary>数值上限，含端点。 Gives the inclusive numeric maximum.</summary>
    public int Max { get; }
    /// <summary>枚举的可选值。 Lists the choices for an enum.</summary>
    public IReadOnlyList<ProductionEnumOption>? Options { get; }
    /// <summary>从可空存档或模组配置读取当前值。 Reads the current value from optional history or mod settings.</summary>
    public Func<GameHistoryData?, int>? GetCurrentValue { get; }

    /// <summary>依次尝试覆盖值、当前值和默认值，再约束取值。 Resolves override, current value or default in order and enforces the domain.</summary>
    public int Resolve(in ProductionEvalContext context)
    {
        if (context.Parameters == null || !context.Parameters.TryGetValue(Key, out var value))
            value = GetCurrentValue?.Invoke(context.History) ?? DefaultValue;
        if (Options == null) return Math.Max(Min, Math.Min(Max, value));
        for (var i = 0; i < Options.Count; i++)
            if (Options[i].Value == value) return value;
        return DefaultValue;
    }
}
