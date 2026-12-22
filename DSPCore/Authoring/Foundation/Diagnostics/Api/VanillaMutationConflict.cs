namespace DSPCore;

/// <summary>记录两个模组对同一原版原型字段的修改。Records changes by two mods to the same vanilla proto field.</summary>
internal sealed class VanillaMutationConflict
{
    internal VanillaMutationConflict(ProtoKind kind, int id, string field, string first, CoreDataPhase firstPhase,
        string second, CoreDataPhase secondPhase)
    {
        ProtoKind = kind;
        ProtoId = id;
        FieldName = field;
        FirstModGuid = first;
        FirstPhase = firstPhase;
        SecondModGuid = second;
        SecondPhase = secondPhase;
    }

    /// <summary>原型种类。The proto kind.</summary>
    public ProtoKind ProtoKind { get; }
    /// <summary>原型编号。The proto ID.</summary>
    public int ProtoId { get; }
    /// <summary>发生冲突的字段。The conflicting field.</summary>
    public string FieldName { get; }
    /// <summary>先修改字段的模组 GUID。The earlier writer's mod GUID.</summary>
    public string FirstModGuid { get; }
    /// <summary>先前写入发生的数据阶段。The phase of the earlier write.</summary>
    public CoreDataPhase FirstPhase { get; }
    /// <summary>后修改字段的模组 GUID。The later writer's mod GUID.</summary>
    public string SecondModGuid { get; }
    /// <summary>后续写入发生的数据阶段。The phase of the later write.</summary>
    public CoreDataPhase SecondPhase { get; }
}
