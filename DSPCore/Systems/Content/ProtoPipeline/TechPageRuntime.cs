using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class TechPageRuntime
{
    private static readonly Dictionary<TechProto, TechPage> Pages = new();
    private static readonly Dictionary<TechProto, Func<GameHistoryData, bool>> Predicates = new();
    private static byte[] byId = Array.Empty<byte>();
    private static Action? installVisibility;

    internal static TechPage DefaultPage(int id) => id >= 2000 ? TechPage.Upgrade : TechPage.Technology;

    internal static void SetPage(TechProto tech, TechPage page)
    {
        Pages[tech] = page;
        if (tech.ID > 0 && tech.ID < byId.Length && LDB.techs.Select(tech.ID) == tech)
            byId[tech.ID] = (byte)page;
    }

    // 只投射最终写入 LDB 的对象，避免冲突被拒或换号后旧槽位继承页码。
    internal static void Rebuild()
    {
        var pages = new byte[StableProtoIdRuntime.MaxVanillaProtoId + 1];
        for (int i = 0; i < pages.Length; i++) pages[i] = (byte)DefaultPage(i);
        foreach (var entry in Pages)
        {
            int id = entry.Key.ID;
            if (id > 0 && id < pages.Length && LDB.techs.Select(id) == entry.Key) pages[id] = (byte)entry.Value;
        }
        byId = pages;
    }

    internal static int PageForId(int id) => (uint)id < (uint)byId.Length ? byId[id] : (int)DefaultPage(id);

    internal static int PageForProto(TechProto tech) =>
        (int)(Pages.TryGetValue(tech, out var page) ? page : DefaultPage(tech.ID));

    // 没有注册谓词时让 DetermineTechVisible 保持原样，兼容先于插件 Awake 的注册。
    internal static void OnFirstPredicate(Action install)
    {
        if (Predicates.Count == 0) installVisibility = install;
        else install();
    }

    internal static void SetVisibility(TechProto tech, Func<GameHistoryData, bool> predicate)
    {
        installVisibility?.Invoke();
        installVisibility = null;
        Predicates[tech] = predicate;
    }

    internal static bool TryGetVisibility(TechProto tech, out bool visible)
    {
        visible = false;
        if (!Predicates.TryGetValue(tech, out var predicate)) return false;
        var history = GameMain.history;
        if (history == null) return false;
        try
        {
            visible = predicate(history);
            return true;
        }
        catch (Exception ex)
        {
            // 避免故障谓词在每帧重复抛错，恢复该节点的原版判断。
            Predicates.Remove(tech);
            DspCore.Errors.ReportException("DSPCore.TechPageRuntime", ex, new ErrorDiagnosticContext(ProtoId: tech.ID));
            return false;
        }
    }

    internal static void ResetForTests()
    {
        Pages.Clear();
        Predicates.Clear();
        byId = Array.Empty<byte>();
        installVisibility = null;
    }
}
