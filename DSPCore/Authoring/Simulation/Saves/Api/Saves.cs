using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧存档入口。
/// Author-facing save entry point.
/// </summary>
public static class Saves
{
    /// <summary>取得当前读档的编号转换表，没有编号变化时为空。Gets the active load mapping or null when no IDs moved.</summary>
    public static ProtoIdRemapTable? CurrentProtoIdRemap => ProtoIdLoadContext.Current;

    /// <summary>
    /// 立即保存所有跨存档数据。
    /// Saves all global save data immediately.
    /// </summary>
    public static void SaveGlobal(this ModContext mod)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        GlobalSaveRuntime.Save();
    }

    /// <summary>
    /// 获取所有存档处理器注册。
    /// Gets all save handler registrations.
    /// </summary>
    public static IReadOnlyCollection<SaveRegistration> GetAll()
    {
        return DspCore.Saves.GetAll();
    }

    /// <summary>
    /// 获取所有跨存档存档处理器注册。
    /// Gets all global save handler registrations.
    /// </summary>
    public static IReadOnlyCollection<SaveRegistration> GetGlobalAll()
    {
        return DspCore.GlobalSaves.GetAll();
    }
}
