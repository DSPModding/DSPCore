using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class TechPageRuntime
{
    private static readonly Dictionary<TechProto, TechPage> Pages = new();
    private static readonly Dictionary<TechProto, Func<GameHistoryData, bool>> Predicates = new();
    private static readonly Dictionary<TechProto, Func<GameHistoryData, bool>> PrerequisiteOverrides = new();
    private static readonly Dictionary<TechProto, Subscriptions<Action<UITechNode>>> NodeRefreshByTech = new();
    private static readonly Subscriptions<Action<UITechNode>> GlobalNodeRefresh = new();
    internal static readonly Func<GameHistoryData, bool> NoRequirement = _ => true;
    private static readonly Subscriptions<Action<UITechNode, TechNodeUpdate>> Updates = new();
    private static readonly Subscriptions<Action<int, int, bool>> Unlocks = new();
    private static byte[] byId = Array.Empty<byte>();
    private static Action? installVisibility;
    private static Action? installPrerequisite;
    private static Action? installNodeRefresh;

    // Capture one immutable array per dispatch. Each handle identifies one registration, even for duplicate delegates.
    private sealed class Subscriptions<T>(Action<Subscriptions<T>>? onEmpty = null) where T : Delegate
    {
        internal volatile Entry[] Snapshot = Array.Empty<Entry>();

        internal IDisposable Add(T callback)
        {
            var entry = new Entry(this, callback);
            lock (this)
            {
                var next = new Entry[Snapshot.Length + 1];
                Array.Copy(Snapshot, next, Snapshot.Length);
                next[Snapshot.Length] = entry;
                Snapshot = next;
            }
            return entry;
        }

        private void NotifyEmpty() => onEmpty?.Invoke(this);

        internal void Clear() => Snapshot = Array.Empty<Entry>();

        internal sealed class Entry(Subscriptions<T> owner, T callback) : IDisposable
        {
            internal readonly T Callback = callback;

            public void Dispose()
            {
                lock (owner)
                {
                    var current = owner.Snapshot;
                    int index = Array.IndexOf(current, this);
                    if (index < 0) return;
                    var next = new Entry[current.Length - 1];
                    Array.Copy(current, next, index);
                    Array.Copy(current, index + 1, next, index, next.Length - index);
                    owner.Snapshot = next;
                    if (next.Length == 0) owner.NotifyEmpty();
                }
            }
        }
    }

    internal static TechPage DefaultPage(int id) => id >= 2000 ? TechPage.Upgrade : TechPage.Technology;

    internal static void SetPage(TechProto tech, TechPage page)
    {
        if (tech == null) throw new ArgumentNullException(nameof(tech));
        Pages[tech] = page;
        if (tech.ID > 0 && tech.ID < byId.Length && LDB.techs != null && LDB.techs.Select(tech.ID) == tech)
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
            if (id > 0 && id < pages.Length && LDB.techs != null && LDB.techs.Select(id) == entry.Key) pages[id] = (byte)entry.Value;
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

    internal static bool ConnectionVisible(TechProto target, bool vanilla) =>
        TryGetVisibility(target, out bool visible) ? visible : vanilla;

    internal static bool HasVisibility(TechProto tech) => Predicates.ContainsKey(tech);

    internal static bool TryGetVisibility(TechProto? tech, out bool visible)
    {
        visible = false;
        if (tech == null || !Predicates.TryGetValue(tech, out var predicate)) return false;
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
            if (Predicates.TryGetValue(tech, out var current) && ReferenceEquals(current, predicate))
                Predicates.Remove(tech);
            DspCore.Errors.ReportException("DSPCore.TechPageRuntime", ex, new ErrorDiagnosticContext(ProtoId: tech.ID));
            return false;
        }
    }

    internal static void ResetForTests()
    {
        Pages.Clear();
        Predicates.Clear();
        PrerequisiteOverrides.Clear();
        NodeRefreshByTech.Clear();
        GlobalNodeRefresh.Clear();
        Updates.Clear();
        Unlocks.Clear();
        byId = Array.Empty<byte>();
        installVisibility = null;
        installPrerequisite = null;
        installNodeRefresh = null;
    }

    internal static void OnFirstPrerequisiteOverride(Action install)
    {
        if (PrerequisiteOverrides.Count == 0) installPrerequisite = install;
        else install();
    }

    internal static void SetPrerequisiteOverride(TechProto tech, Func<GameHistoryData, bool> predicate)
    {
        installPrerequisite?.Invoke();
        installPrerequisite = null;
        PrerequisiteOverrides[tech] = predicate;
    }

    internal static bool HasPrerequisiteOverride(TechProto? tech) =>
        tech != null && GameMain.history != null && PrerequisiteOverrides.ContainsKey(tech);

    internal static bool RequiresCheck(TechProto? tech, bool vanilla) =>
        tech != null && GameMain.history != null && PrerequisiteOverrides.TryGetValue(tech, out var check)
            ? !ReferenceEquals(check, NoRequirement) : vanilla;

    internal static bool TryGetPrerequisiteSuffice(TechProto? tech, out bool suffices)
    {
        suffices = false;
        if (tech == null || !PrerequisiteOverrides.TryGetValue(tech, out var predicate)) return false;
        var history = GameMain.history;
        if (history == null) return false;
        try
        {
            suffices = predicate(history);
            return true;
        }
        catch (Exception ex)
        {
            if (PrerequisiteOverrides.TryGetValue(tech, out var current) && ReferenceEquals(current, predicate))
                PrerequisiteOverrides.Remove(tech);
            DspCore.Errors.ReportException("DSPCore.TechPageRuntime", ex, new ErrorDiagnosticContext(ProtoId: tech.ID));
            return false;
        }
    }

    internal static void OnFirstNodeRefresh(Action install)
    {
        if (NodeRefreshByTech.Count == 0 && GlobalNodeRefresh.Snapshot.Length == 0 && Updates.Snapshot.Length == 0 && Unlocks.Snapshot.Length == 0) installNodeRefresh = install;
        else install();
    }

    internal static IDisposable RegisterNodeRefresh(TechProto tech, Action<UITechNode> callback)
    {
        installNodeRefresh?.Invoke();
        installNodeRefresh = null;
        if (!NodeRefreshByTech.TryGetValue(tech, out var list))
        {
            list = new Subscriptions<Action<UITechNode>>(empty =>
            {
                if (NodeRefreshByTech.TryGetValue(tech, out var current) && ReferenceEquals(current, empty))
                    NodeRefreshByTech.Remove(tech);
            });
            NodeRefreshByTech[tech] = list;
        }
        return list.Add(callback);
    }

    internal static IDisposable RegisterGlobalNodeRefresh(Action<UITechNode> callback)
    {
        installNodeRefresh?.Invoke();
        installNodeRefresh = null;
        return GlobalNodeRefresh.Add(callback);
    }

    internal static IDisposable RegisterUpdate(Action<UITechNode, TechNodeUpdate> callback)
    {
        installNodeRefresh?.Invoke();
        installNodeRefresh = null;
        return Updates.Add(callback);
    }

    internal static IDisposable RegisterUnlock(Action<int, int, bool> callback)
    {
        installNodeRefresh?.Invoke();
        installNodeRefresh = null;
        return Unlocks.Add(callback);
    }

    internal static void NotifyUpdate(UITechNode node, TechNodeUpdate phase)
    {
        foreach (var entry in Updates.Snapshot)
        {
            try { entry.Callback(node, phase); }
            catch (Exception ex) { DspCore.Errors.ReportException("DSPCore.TechPageRuntime", ex); }
        }
    }

    internal static void NotifyUnlock(int techId, int level, bool direct)
    {
        foreach (var entry in Unlocks.Snapshot)
        {
            try { entry.Callback(techId, level, direct); }
            catch (Exception ex) { DspCore.Errors.ReportException("DSPCore.TechPageRuntime", ex); }
        }
    }

    internal static void NotifyNodeRefresh(UITechNode? node)
    {
        if (node == null) return;
        var tech = node.techProto;
        var global = GlobalNodeRefresh.Snapshot;
        if (tech != null && NodeRefreshByTech.TryGetValue(tech, out var list))
        {
            foreach (var entry in list.Snapshot)
            {
                try { entry.Callback(node); }
                catch (Exception ex) { DspCore.Errors.ReportException("DSPCore.TechPageRuntime", ex, new ErrorDiagnosticContext(ProtoId: tech.ID)); }
            }
        }

        foreach (var entry in global)
        {
            try { entry.Callback(node); }
            catch (Exception ex) { DspCore.Errors.ReportException("DSPCore.TechPageRuntime", ex); }
        }
    }
}
