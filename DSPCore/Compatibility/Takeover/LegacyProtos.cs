using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace DSPCore;

internal static class LegacyProtos
{
    private const string Guid = LegacyPluginGuids.LdbTool;
    private static FieldInfo? editField;
    [ThreadStatic] private static Action<Proto>? suspended;
    private static Hooks? hooks;
    private static bool preQueued, postQueued, editQueued;

    internal sealed record Hooks(FieldInfo Finished, FieldInfo Pre, FieldInfo Post, FieldInfo PreQueue,
        FieldInfo PostQueue, FieldInfo Edit, MethodInfo Add, MethodInfo BuildBar);

    internal static void AttachLifecycle(Hooks fields)
    {
        if (fields.PreQueue.GetValue(null) == null || fields.PostQueue.GetValue(null) == null ||
            fields.Finished.IsInitOnly || fields.Pre.IsInitOnly || fields.Post.IsInitOnly || fields.Edit.IsInitOnly)
            throw new InvalidOperationException("Unavailable LDBTool lifecycle fields");
        hooks = fields;
        Attach(fields.Edit);
    }

    internal static bool BeforePre() => Schedule(false);
    internal static bool BeforePost() => Schedule(true);

    private static bool Schedule(bool post)
    {
        if (hooks is not { } fields) return true;
        if (post ? postQueued : preQueued) return false;
        try
        {
            if (fields.Finished.GetValue(null) is true) return true;
            var queue = post ? fields.PostQueue : fields.PreQueue;
            if (queue.GetValue(null) is not List<List<Proto>>) throw new InvalidOperationException("Missing legacy queue");
            var tables = post ? ReadTables() : null;
            void Flush(ProtoPhaseContext context)
            {
                var action = post ? fields.Post : fields.Pre;
                if (action.GetValue(null) is Action callbacks)
                {
                    action.SetValue(null, null);
                    foreach (Action callback in callbacks.GetInvocationList())
                    {
                        try { callback(); }
                        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, context.Phase + " delegate: " + ex.Message, "protos"); }
                    }
                }
                fields.Add.Invoke(null, new[] { queue.GetValue(null) });
                if (tables != null && fields.Edit.GetValue(null) is Action<Proto> edit) DispatchEdits(tables, edit);
                TakeoverRegistry.Default.Routed(Guid, context.Phase + " queue and callbacks", "protos");
            }
            if (post)
            {
                ProtoRegistrationRuntime.ExecuteExternalEdit(Guid, Flush, () =>
                {
                    try
                    {
                        fields.BuildBar.Invoke(null, null);
                        fields.Finished.SetValue(null, true);
                    }
                    catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, "SetBuildBar: " + ex.Message, "protos"); }
                });
                postQueued = true;
            }
            else
            {
                DspCore.ProtoRegistration.Data(Guid, Flush, priority: int.MinValue, purpose: "Legacy pre-add");
                preQueued = true;
            }
            return false;
        }
        catch (Exception ex)
        {
            TakeoverRegistry.Default.Fallback(Guid, "Legacy phase unavailable: " + ex.Message, "protos");
            return true;
        }
    }

    internal static void Attach(FieldInfo edit) => editField = edit;

    // PreAddProto and PostAddProto own configuration binding, duplicate checks and TotalDict.
    // Change only the argument of this flush, never the queues retained by legacy callers.
    internal static void BeforeAdd(ref List<List<Proto>> __0, List<List<Proto>> ___PreToAdd,
        List<List<Proto>> ___PostToAdd, out bool __state)
    {
        __state = ReferenceEquals(__0, ___PostToAdd);
        if (!__state && !ReferenceEquals(__0, ___PreToAdd)) return;
        if (hooks != null && !(__state ? postQueued : preQueued)) return;
        var phase = __state ? CoreDataPhase.DataFinalFixes : CoreDataPhase.Data;
        var pending = new List<List<Proto>>(__0);
        for (int i = 0; i < pending.Count; i++)
        {
            var group = pending[i];
            if (group == null || group.Count == 0) continue;
            try
            {
                bool routed = group[0] switch
                {
                    ItemProto => Apply(LDB.items, group, ProtoKind.Item, phase),
                    RecipeProto => Apply(LDB.recipes, group, ProtoKind.Recipe, phase),
                    TechProto => Apply(LDB.techs, group, ProtoKind.Tech, phase),
                    TutorialProto => Apply(LDB.tutorial, group, ProtoKind.Tutorial, phase),
                    SignalProto => Apply(LDB.signals, group, ProtoKind.Signal, phase),
                    _ => false
                };
                if (!routed)
                {
                    TakeoverRegistry.Default.Fallback(Guid, $"AddProtos {phase}, group {i}: unsupported or occupied", "protos");
                    continue;
                }
                pending[i] = new List<Proto>();
                TakeoverRegistry.Default.Routed(Guid, $"AddProtos -> {phase} {group[0].GetType().Name} x{group.Count}", "protos");
            }
            catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, $"AddProtos {phase}: {ex.Message}", "protos"); }
        }
        __0 = pending;
    }

    private static bool Apply<T>(ProtoSet<T> set, List<Proto> group, ProtoKind kind, CoreDataPhase phase) where T : Proto
    {
        var entries = new List<ProtoRegistrationEntry>(group.Count);
        HashSet<object>? registered = null;
        var unlocks = new Dictionary<TechProto, List<RecipeProto>>();
        foreach (var proto in group)
        {
            if (proto == null || proto.GetType() != typeof(T) || proto.ID <= 0 || proto.ID > ProtoIdAllocationPolicy.Maximum(kind)) return false;
            if (ReferenceEquals(set.Select(proto.ID), proto))
            {
                if (registered == null)
                {
                    registered = new HashSet<object>();
                    foreach (var entry in DspCore.ProtoRegistration.GetAll()) registered.Add(entry.Proto);
                }
                if (!registered.Contains(proto)) return false;
                continue;
            }
            entries.Add(new ProtoRegistrationEntry(typeof(T), proto, Guid, phase, kind));
            if (proto is not RecipeProto recipe || recipe.preTech is not { } tech) continue;
            if (tech.UnlockRecipes == null || tech.unlockRecipeArray == null) return false;
            if (!unlocks.TryGetValue(tech, out var recipes)) unlocks.Add(tech, recipes = new List<RecipeProto>());
            recipes.Add(recipe);
        }
        if (entries.Count == 0) return true;
        if (!ProtoRegistrationRuntime.TryApplyExternal(set, entries)) return false;
        foreach (var pair in unlocks)
        {
            var ids = new List<int>(pair.Key.UnlockRecipes);
            var refs = new List<RecipeProto>(pair.Key.unlockRecipeArray);
            var knownIds = new HashSet<int>(ids);
            var knownRecipes = new HashSet<RecipeProto>(refs);
            foreach (var recipe in pair.Value)
            {
                if (knownIds.Add(recipe.ID)) ids.Add(recipe.ID);
                if (knownRecipes.Add(recipe)) refs.Add(recipe);
            }
            pair.Key.UnlockRecipes = ids.ToArray();
            pair.Key.unlockRecipeArray = refs.ToArray();
        }
        return true;
    }

    // Validate table shapes before suppressing the original writer. Fetch the arrays only
    // at dispatch, after the post queue may have replaced every dataArray.
    private static List<(PropertyInfo Set, FieldInfo Rows)> ReadTables()
    {
        var tables = new List<(PropertyInfo, FieldInfo)>();
        foreach (var property in typeof(LDB).GetProperties(BindingFlags.Static | BindingFlags.Public))
        {
            var set = property.GetValue(null);
            var rows = set == null ? null : AccessTools.Field(set.GetType(), "dataArray");
            if (rows == null || rows.GetValue(set) is not Proto[])
                throw new InvalidOperationException("Unavailable LDB table " + property.Name);
            tables.Add((property, rows));
        }
        if (tables.Count == 0) throw new InvalidOperationException("No LDB tables");
        return tables;
    }

    private static void DispatchEdits(List<(PropertyInfo Set, FieldInfo Rows)> tables, Action<Proto> edit)
    {
        foreach (var table in tables)
        {
            if (table.Rows.GetValue(table.Set.GetValue(null)) is not Proto[] rows) continue;
            foreach (var proto in rows)
            {
                if (proto == null) continue;
                try
                {
                    var current = editField == null ? edit : (Action<Proto>?)editField.GetValue(null);
                    current?.Invoke(proto);
                }
                catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, $"EditDataAction {proto.ID}: {ex.Message}", "protos"); }
            }
        }
        TakeoverRegistry.Default.Routed(Guid, "EditDataAction -> DataFinalFixes", "protos");
    }

    internal static void AfterAdd(bool __state, ref Action<Proto>? ___EditDataAction)
    {
        if (!__state || ___EditDataAction == null || hooks != null || editQueued) return;
        var edit = ___EditDataAction;
        try
        {
            var tables = ReadTables();
            ProtoRegistrationRuntime.ExecuteExternalEdit(Guid, _ => DispatchEdits(tables, edit));
            editQueued = true;
            suspended = edit;
            ___EditDataAction = null;
        }
        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, "EditDataAction: " + ex.Message, "protos"); }
    }

    internal static void AfterPost()
    {
        if (suspended == null) return;
        if (editField != null && editField.GetValue(null) == null) editField.SetValue(null, suspended);
        suspended = null;
    }

    internal static void Detach()
    {
        AfterPost();
        editField = null;
        hooks = null;
        preQueued = postQueued = editQueued = false;
    }
}
