using System;

namespace DSPCore;

/// <summary>
/// 标记可由 DSPCore 自动 schema 存档读写的字段或属性。
/// Marks a field or property for DSPCore automatic schema save I/O.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
internal sealed class CoreSaveFieldAttribute : Attribute
{
    /// <summary>
    /// 创建一个自动存档字段标记。
    /// Creates an automatic save field marker.
    /// </summary>
    /// <param name="tag">稳定字段 tag。Stable field tag.</param>
    /// <param name="order">写出顺序。Write order.</param>
    public CoreSaveFieldAttribute(string tag, int order = 0)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            throw new ArgumentException("Save field tag cannot be empty.", nameof(tag));
        }

        Tag = tag;
        Order = order;
    }

    /// <summary>
    /// 稳定字段 tag。
    /// Stable field tag.
    /// </summary>
    public string Tag { get; }

    /// <summary>
    /// 写出顺序。
    /// Write order.
    /// </summary>
    public int Order { get; }
}

/// <summary>标记自动存档中的原型编号或编号集合。Marks a proto ID or collection of IDs in an automatic save.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
internal sealed class CoreSaveProtoIdAttribute : Attribute
{
    /// <summary>指定标量或集合元素的原型类别。Specifies the proto kind of the scalar or collection elements.</summary>
    public CoreSaveProtoIdAttribute(ProtoKind kind) => Kind = kind;

    /// <summary>获取原型类别。Gets the proto kind.</summary>
    public ProtoKind Kind { get; }
}

/// <summary>标记自动存档字典键中的原型编号。Marks proto IDs in automatic save dictionary keys.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
internal sealed class CoreSaveProtoKeyAttribute : Attribute
{
    /// <summary>指定字典键的原型类别。Specifies the proto kind of dictionary keys.</summary>
    public CoreSaveProtoKeyAttribute(ProtoKind kind) => Kind = kind;

    /// <summary>获取原型类别。Gets the proto kind.</summary>
    public ProtoKind Kind { get; }
}

/// <summary>标记自动存档字典值中的原型编号。Marks proto IDs in automatic save dictionary values.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
internal sealed class CoreSaveProtoValueAttribute : Attribute
{
    /// <summary>指定字典值的原型类别。Specifies the proto kind of dictionary values.</summary>
    public CoreSaveProtoValueAttribute(ProtoKind kind) => Kind = kind;

    /// <summary>获取原型类别。Gets the proto kind.</summary>
    public ProtoKind Kind { get; }
}
