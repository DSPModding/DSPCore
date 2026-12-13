namespace DSPCore;

/// <summary>
/// 描述一个存档处理器注册。
/// Describes a save handler registration.
/// </summary>
/// <param name="ModGuid">模组 GUID。Mod GUID.</param>
/// <param name="Handler">存档处理器。Save handler.</param>
/// <param name="LoadOrder">加载顺序。Load order.</param>
/// <param name="LegacyDspModSaveImport">旧 DSPModSave 兜底导入选项；为 null 时不做兜底。Legacy DSPModSave fallback import option; null disables the fallback.</param>
public sealed record SaveRegistration(
    string ModGuid,
    ICoreSaveHandler Handler,
    CoreLoadOrder LoadOrder,
    DspModSaveImport? LegacyDspModSaveImport = null);
