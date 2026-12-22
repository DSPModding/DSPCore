using System.Collections.Generic;

namespace DSPCore;

public static partial class ProtoIds
{
    /// <summary>取得当前读档的编号转换表，没有编号变化时为空。Gets the active load mapping or null when no IDs moved.</summary>
    public static ProtoIdRemapTable? CurrentRemap => ProtoIdLoadContext.Current;
}

public static partial class ModExtensions
{
    /// <summary>
    /// 立即保存所有跨存档数据。
    /// Saves all global save data immediately.
    /// </summary>
    public static void SaveGlobal(this ModContext mod)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        GlobalSaveRuntime.Save();
    }
}

internal static class Saves
{
    /// <summary>
    /// 获取所有存档处理器注册。
    /// Gets all save handler registrations.
    /// </summary>
    internal static IReadOnlyCollection<SaveRegistration> GetAll()
    {
        return DspCore.Saves.GetAll();
    }

    /// <summary>
    /// 获取所有跨存档存档处理器注册。
    /// Gets all global save handler registrations.
    /// </summary>
    internal static IReadOnlyCollection<SaveRegistration> GetGlobalAll()
    {
        return DspCore.GlobalSaves.GetAll();
    }
}
