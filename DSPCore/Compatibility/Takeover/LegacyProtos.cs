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
    [ThreadStatic] private static bool editing;

    internal static void Attach(FieldInfo edit) => editField = edit;

    // PreAddProto and PostAddProto own configuration binding, duplicate checks and TotalDict.
    // Change only the argument of this flush, never the queues retained by legacy callers.
    internal static void BeforeAdd(ref List<List<Proto>> __0, List<List<Proto>> ___PreToAdd,
        List<List<Proto>> ___PostToAdd, out bool __state)
    {
        __state = ReferenceEquals(__0, ___PostToAdd);
        if (!__state && !ReferenceEquals(__0, ___PreToAdd)) return;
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
                    TakeoverRegistry.Default.Fallback(Guid, $"AddProtos {phase}, group {i}: unsupported or occupied");
                    continue;
                }
                pending[i] = new List<Proto>();
                TakeoverRegistry.Default.Routed(Guid, $"AddProtos -> {phase} {group[0].GetType().Name} x{group.Count}");
            }
            catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, $"AddProtos {phase}: {ex.Message}"); }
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

    // LDBTool runs its edit loop directly after the post queue and before its cache and build-bar work.
    // Resolve every table first. Once a callback has run the old loop must never repeat that work.
    internal static void AfterAdd(bool __state, ref Action<Proto>? ___EditDataAction)
    {
        if (!__state || ___EditDataAction == null || editing) return;
        var edit = ___EditDataAction;
        bool dispatched = false;
        try
        {
            var tables = new List<Proto[]>();
            foreach (var property in typeof(LDB).GetProperties(BindingFlags.Static | BindingFlags.Public))
            {
                var set = property.GetValue(null);
                if (set == null || AccessTools.Field(set.GetType(), "dataArray")?.GetValue(set) is not Proto[] rows)
                    throw new InvalidOperationException("Unavailable LDB table " + property.Name);
                tables.Add(rows);
            }
            editing = true;
            ProtoRegistrationRuntime.ExecuteExternalEdit(Guid, _ =>
            {
                foreach (var rows in tables)
                foreach (var proto in rows)
                {
                    if (proto == null) continue;
                    dispatched = true;
                    try
                    {
                        // A subscriber may unsubscribe or replace the delegate for subsequent protos.
                        var current = editField == null ? edit : (Action<Proto>?)editField.GetValue(null);
                        current?.Invoke(proto);
                    }
                    catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, $"EditDataAction {proto.ID}: {ex.Message}"); }
                }
            });
        }
        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, "EditDataAction: " + ex.Message); }
        finally
        {
            editing = false;
            if (dispatched)
            {
                suspended = ___EditDataAction;
                ___EditDataAction = null;
                TakeoverRegistry.Default.Routed(Guid, "EditDataAction -> DataFinalFixes");
            }
        }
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
    }
}
