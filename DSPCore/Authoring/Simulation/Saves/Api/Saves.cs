using System.Collections.Generic;

namespace DSPCore;

public static partial class ProtoIds
{
    /// <summary>取得当前读档的编号转换表，没有编号变化时为空。Gets the active load mapping or null when no IDs moved.</summary>
    public static ProtoIdRemapTable? CurrentRemap => ProtoIdLoadContext.Current;
}

public static partial class DspCore
{
    /// <summary>
    /// 请求写入所有模组的跨存档数据，导入时延后至导入结束。
    /// Requests a write of all global save data, deferred until any active import finishes.
    /// </summary>
    public static void SaveGlobal() => GlobalSaveRuntime.Save();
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
