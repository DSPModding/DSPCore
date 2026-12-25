namespace DSPCore;

public sealed partial class ProtoPhaseContext
{
    /// <summary>沿用现有编号在当前阶段注册教程。Registers a tutorial with its existing ID in this phase.</summary>
    public TutorialProto RegisterTutorial(TutorialProto proto, string? purpose = null)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.RegisterTutorial(proto, OwnerModGuid, Phase, purpose);
        return proto;
    }

    /// <summary>以本地稳定身份注册教程并立即分配编号。Registers a tutorial with a local stable identity and assigns its ID immediately.</summary>
    public TutorialProto RegisterTutorial(ProtoStableId stableId, TutorialProto proto, string? purpose = null)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        registryFacade.RegisterTutorial(proto, OwnerModGuid, stableId, Phase, purpose);
        return proto;
    }
}
