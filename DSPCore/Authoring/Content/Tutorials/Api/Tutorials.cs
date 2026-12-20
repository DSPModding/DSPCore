using System;

namespace DSPCore;

/// <summary>使用绑定的模组身份登记教程。Registers tutorials for the bound mod.</summary>
public static class ModTutorialExtensions
{
    /// <summary>登记教程并返回原对象。Registers the tutorial and returns the original object.</summary>
    public static TutorialProto RegisterTutorial(this ModContext mod, TutorialProto proto,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.RegisterTutorial(proto, mod.Guid, phase, purpose);
        return proto;
    }

    /// <summary>登记带稳定键的教程并返回原对象。Registers the tutorial with a stable key and returns the original object.</summary>
    public static TutorialProto RegisterTutorial(this ModContext mod, TutorialProto proto, ProtoStableId stableId,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.RegisterTutorial(proto, mod.Guid, stableId, phase, purpose);
        return proto;
    }
}
