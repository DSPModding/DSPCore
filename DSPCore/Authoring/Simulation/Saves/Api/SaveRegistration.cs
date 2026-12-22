namespace DSPCore;

/// <summary>
/// 描述一个存档处理器注册。
/// Describes a save handler registration.
/// </summary>
internal sealed record SaveRegistration
{
    internal SaveRegistration(string modGuid, ICoreSaveHandler handler, CoreLoadOrder loadOrder,
        DspModSaveImport? legacyDspModSaveImport = null)
    {
        ModGuid = modGuid;
        Handler = handler;
        LoadOrder = loadOrder;
        LegacyDspModSaveImport = legacyDspModSaveImport;
    }

    /// <summary>注册模组的 GUID。Identifies the registering mod.</summary>
    public string ModGuid { get; }

    /// <summary>读取和写入状态的处理器。Gets the handler that reads and writes state.</summary>
    public ICoreSaveHandler Handler { get; }

    /// <summary>指定导入阶段。Specifies the import phase.</summary>
    public CoreLoadOrder LoadOrder { get; }

    /// <summary>读取缺失块时可选的旧存档导入设置。Gets optional legacy import settings for missing blocks.</summary>
    public DspModSaveImport? LegacyDspModSaveImport { get; }
}
