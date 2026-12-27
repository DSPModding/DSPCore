using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

internal static class ProtoRegistrationRuntime
{
    private static readonly HashSet<ProtoRegistrationEntry> AppliedEarly = new();
    private static volatile CoreDataPhase started;
    private static bool dispatching;
    private static Action? afterRebuild;
    internal static bool Started => started != 0;
    [ThreadStatic] private static ProtoPhaseContext? current;

    internal static ProtoPhaseContext? Current => current;

    internal static void CheckBuilder(ProtoPhaseContext? origin, string owner)
    {
        if (origin == null ? started == 0 : ReferenceEquals(origin, current) && origin.Phase == CoreDataPhase.Data) return;
        throw InvalidPhase(owner, "configure", "builder", "the original CreateProtos callback");
    }

    internal static bool CanMutate(ProtoAccessView view) => ReferenceEquals(current?.Access, view) &&
        view.Phase is CoreDataPhase.DataUpdates or CoreDataPhase.DataFinalFixes;

    internal static void CheckContext(ProtoPhaseContext context)
    {
        if ((started == 0 && context.Phase == CoreDataPhase.Data) ||
            (ReferenceEquals(context, current) && context.Phase != CoreDataPhase.PostLoad)) return;
        throw InvalidPhase(context.OwnerModGuid, "use retained context", context.Phase.ToString(), "current writable callback");
    }

    internal static void CheckDeferredMutation() => CheckMutation(current?.Phase ?? CoreDataPhase.Data);

    internal static void CheckMutation(CoreDataPhase phase)
    {
        if ((started == 0 && phase == CoreDataPhase.Data) ||
            (phase != CoreDataPhase.PostLoad && current?.Phase == phase)) return;
        throw InvalidPhase(current?.OwnerModGuid, "mutate", phase.ToString(), "CreateProtos, ModifyProtos or FinalizeProtos in the current callback");
    }

    private static InvalidOperationException InvalidPhase(string? owner, string operation, string target, string allowed)
    {
        string actual = current?.Phase.ToString() ?? (started == 0 ? "startup" : $"outside callback ({started})");
        return new InvalidOperationException($"{owner ?? DSPCorePlugin.PluginGuid}: cannot {operation} {target} during {actual}. Allowed: {allowed}.");
    }

    internal static void CheckRegistrationPhase(CoreDataPhase phase, bool callback, string? owner = null, string target = "proto")
    {
        if (phase is < CoreDataPhase.Data or > CoreDataPhase.PostLoad) throw new ArgumentOutOfRangeException(nameof(phase));
        if (callback)
        {
            if (phase <= started) throw InvalidPhase(owner, "schedule", phase.ToString(), "before the phase starts");
            return;
        }
        if (phase != CoreDataPhase.Data || started != 0 && (current?.Phase != phase || owner != null && current.OwnerModGuid != owner))
            throw InvalidPhase(owner ?? current?.OwnerModGuid, "register", target, "startup or the owner's CreateProtos callback");
    }

    // Some loaders require Select(id) to succeed before the normal phase callbacks begin.
    // Preflight the whole group so a rejected group can still run through its original writer.
    internal static bool TryApplyExternal<T>(ProtoSet<T> set, IReadOnlyList<ProtoRegistrationEntry> entries) where T : Proto
    {
        if (entries.Count == 0 || set?.dataArray == null) return false;
        lock (StableProtoIdRuntime.SyncRoot)
        {
            var first = entries[0];
            if (started >= first.Phase && (current?.Phase != first.Phase || current.OwnerModGuid != first.OwnerModGuid)) return false;
            var original = set.dataArray;
            var occupied = new HashSet<int>(original.Where(p => p != null).Select(p => p.ID));
            foreach (var entry in entries)
            {
                if (entry.Proto is not T proto || entry.ProtoType != typeof(T) || entry.Phase != first.Phase ||
                    entry.Kind != first.Kind || entry.StableId != null || !occupied.Add(proto.ID) ||
                    DspCore.ProtoRegistration.HasRegisteredId(entry.Kind, proto.ID)) return false;
                StableProtoIdRuntime.ValidateOwner(entry.OwnerModGuid);
                StableProtoIdRuntime.Validate(entry, proto.ID, exists: false, variant: false);
            }
            var applied = new HashSet<ProtoRegistrationEntry>();
            try
            {
                AddToSet(set, entries, first.Phase, applied, verifyGroup: true);
            }
            catch
            {
                set.dataArray = original;
                RebuildDataIndices(set);
                throw;
            }
            foreach (var entry in entries)
                DspCore.ProtoRegistration.RecordExternal(entry);
            AppliedEarly.UnionWith(applied);
            return true;
        }
    }

    public static void ApplyPhase(CoreDataPhase phase)
    {
        if (phase is < CoreDataPhase.Data or > CoreDataPhase.PostLoad) throw new ArgumentOutOfRangeException(nameof(phase));
        lock (StableProtoIdRuntime.SyncRoot)
        {
            if (dispatching || started >= phase) return;
            dispatching = true;
        }
        try
        {
            while (started < phase)
            {
                CoreDataPhase next;
                lock (StableProtoIdRuntime.SyncRoot) next = ++started;
                StableProtoIdRuntime.BeginBatch();
                try
                {
                    ExecutePhaseActions(next);
                    if (next == CoreDataPhase.PostLoad) continue;
                    CommitRegistrations(next);
                    if (next == CoreDataPhase.Data) InitializeContent();
                    if (next == CoreDataPhase.DataFinalFixes)
                    {
                        RebuildDerivedCaches();
                        var complete = afterRebuild;
                        afterRebuild = null;
                        complete?.Invoke();
                    }
                }
                finally { StableProtoIdRuntime.EndBatch(); }
            }
        }
        finally { lock (StableProtoIdRuntime.SyncRoot) dispatching = false; }
    }

    private static void CommitRegistrations(CoreDataPhase phase)
    {
        var registrations = DspCore.ProtoRegistration.GetByPhase(phase);
        if (registrations.Count == 0) return;
        var applied = new HashSet<ProtoRegistrationEntry>();
        foreach (var entry in registrations)
        {
            if (AppliedEarly.Remove(entry)) { applied.Add(entry); continue; }
            if (entry.Proto is not Proto proto) continue;
            // Prepared technologies can refer to recipe builders whose inputs are still pending.
            if (ProtoBuilderResolutionRuntime.IsStaged(proto) || proto is TechProto { UnlockRecipes.Length: > 0 }) applied.Add(entry);
        }
        var grouped = registrations.Where(item => item.Proto is Proto && !applied.Contains(item))
            .GroupBy(item => GetConcreteProtoType(item.ProtoType, item.Proto.GetType()));
        foreach (var group in grouped)
        {
            try { AddProtoGroup(group.Key, group.ToList(), phase, applied); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.ProtoRegistrationRuntime", ex);
                DspCore.Logger?.LogError($"Failed to apply {phase} proto group {group.Key.FullName}: {ex}");
            }
        }
        DspCore.ProtoRegistration.RetainApplied(phase, applied);
    }

    private static VanillaMutationAuditor? auditor;
    internal static IReadOnlyDictionary<(ProtoKind Kind, int Id), HashSet<string>>? ModifiedBy { get; private set; }

    private static void ExecutePhaseActions(CoreDataPhase phase)
    {
        var actions = DspCore.ProtoRegistration.GetActionsByPhase(phase);
        if (phase != CoreDataPhase.PostLoad)
        {
            auditor ??= new VanillaMutationAuditor(DspCore.Diagnostics, LDB.items?.dataArray ?? Array.Empty<ItemProto>(),
                LDB.recipes?.dataArray ?? Array.Empty<RecipeProto>(), LDB.techs?.dataArray ?? Array.Empty<TechProto>(),
                DspCore.ProtoRegistration.GetAll());
        }

        var audit = auditor;
        if (actions.Count > 0) audit?.BeginPhase();
        foreach (var action in actions) ExecuteAction(action, audit);
        if (phase == CoreDataPhase.DataFinalFixes)
        {
            ModifiedBy = auditor?.ModifiedBy;
            auditor = null;
        }
    }

    internal static void ExecuteExternalEdit(string owner, Action<ProtoPhaseContext> configure, Action? complete = null)
    {
        lock (StableProtoIdRuntime.SyncRoot)
        {
            DspCore.ProtoRegistration.DataFinalFixes(owner, configure, priority: int.MinValue, purpose: "Legacy proto edits");
            afterRebuild += complete;
        }
    }

    private static void ExecuteAction(ProtoRegistryFacade.ProtoPhaseAction action, VanillaMutationAuditor? audit)
    {
        var phase = action.Phase;
        try
        {
            current = new ProtoPhaseContext(action.OwnerModGuid, phase, DspCore.ProtoRegistration);
            try { action.Configure(current); }
            finally { current = null; }
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(action.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"Failed to execute {phase} proto phase action from {action.OwnerModGuid}: {ex}");
        }
        audit?.AfterCallback(action);
    }

    internal static void RefreshVanillaProtos()
    {
        if (current?.Phase is not (CoreDataPhase.DataUpdates or CoreDataPhase.DataFinalFixes))
            throw InvalidPhase(current?.OwnerModGuid, "refresh", "LDB", "ModifyProtos or FinalizeProtos");
        MatrixRuntime.EnsureInitialized();
        var registered = new HashSet<object>(DspCore.ProtoRegistration.GetAll().Select(e => e.Proto));
        PreloadOptionalLdbSet("milestones", registered);
        PreloadOptionalLdbSet("journalPatterns", registered);
        PreloadOptionalLdbSet("veins", registered);
        PreloadRelationships();
        RecipeProto.InitRecipeItems();
        PostPreloadRegisteredProtos();
        RebuildTechDependencies();
    }

    // FindRecipes stops at a populated list. Invalidate the whole graph before the first
    // recursive lookup, then let the game rebuild both registered and original items.
    private static void PreloadRelationships()
    {
        var items = LDB.items?.dataArray ?? Array.Empty<ItemProto>();
        var recipes = LDB.recipes?.dataArray ?? Array.Empty<RecipeProto>();
        var techs = LDB.techs?.dataArray ?? Array.Empty<TechProto>();
        foreach (var recipe in recipes)
            if (recipe != null) NormalizeRecipeForPreload(recipe);
        foreach (var tech in techs)
            if (tech != null) NormalizeTechForPreload(tech);
        var recipesField = AccessTools.Field(typeof(ItemProto), "recipes");
        var rawMatsField = AccessTools.Field(typeof(ItemProto), "rawMats");
        foreach (var item in items)
        {
            if (item == null) continue;
            NormalizeItemForPreload(item);
            recipesField?.SetValue(item, null);
            rawMatsField?.SetValue(item, null);
        }
        foreach (var tech in techs)
            if (tech != null) SafePreload(tech, "Preload");
        for (int i = 0; i < items.Length; i++)
            if (items[i] != null) SafePreloadWithIndex(items[i], i);
        for (int i = 0; i < recipes.Length; i++)
            if (recipes[i] != null) SafePreloadWithIndex(recipes[i], i);
    }

    private static void PreloadOptionalLdbSet(string memberName, HashSet<object> registered)
    {
        var property = AccessTools.Property(typeof(LDB), memberName);
        var set = property != null ? property.GetValue(null) : AccessTools.Field(typeof(LDB), memberName)?.GetValue(null);
        if (set == null) return;
        var dataArray = AccessTools.Field(set.GetType(), "dataArray")?.GetValue(set) as Array;
        if (dataArray == null) return;
        for (var i = 0; i < dataArray.Length; i++)
        {
            if (dataArray.GetValue(i) is Proto proto && !registered.Contains(proto))
            {
                SafePreload(proto, "Preload");
            }
        }
    }

    private static void PublishContent(bool includePrepared)
    {
        var entries = DspCore.ProtoRegistration.GetAll()
            .Where(e => e.Proto is Proto p && (ProtoBuilderResolutionRuntime.IsStaged(p) ||
                includePrepared && p is TechProto { UnlockRecipes.Length: > 0 } && !ReferenceEquals(p, LDB.techs.Select(p.ID)))).ToArray();
        if (entries.Length == 0) { ProtoBuilderResolutionRuntime.Finish(); return; }
        var rejected = new HashSet<ProtoRegistrationEntry>();
        var applied = new HashSet<ProtoRegistrationEntry>();
        var items = IndexById(LDB.items.dataArray);
        var staged = new Dictionary<(ProtoKind, int), ProtoRegistrationEntry>();
        var dependents = new Dictionary<ProtoRegistrationEntry, List<ProtoRegistrationEntry>>();
        var invalid = new Queue<ProtoRegistrationEntry>();
        var existingRecipes = IndexById(LDB.recipes.dataArray);
        var existingTechs = IndexById(LDB.techs.dataArray);

        void Reject(ProtoRegistrationEntry entry, string reason)
        {
            if (!rejected.Add(entry)) return;
            invalid.Enqueue(entry);
            DspCore.Diagnostics.Error(entry.OwnerModGuid, "content.invalid", reason, DescribeEntry(entry));
            DspCore.Logger?.LogError($"Rejected {DescribeEntry(entry)}: {reason}");
        }

        string? CheckItems(string field, int[]? ids, int[]? counts)
        {
            if (ids == null || ids.Length == 0 || counts == null || ids.Length != counts.Length)
                return $"Empty or mismatched {field} list.";
            for (int i = 0; i < ids.Length; i++)
            {
                if (!items.ContainsKey(ids[i])) return $"Unknown {field} #{i + 1}: {ids[i]}.";
                if (counts[i] <= 0) return $"Invalid count for {field} #{i + 1}: {counts[i]}.";
            }
            return null;
        }

        void Require(ProtoRegistrationEntry entry, ProtoKind kind, int id)
        {
            if (id <= 0 || id > StableProtoIdRuntime.GetMaxSafeId(kind))
            {
                Reject(entry, $"Invalid {kind} reference {id}.");
                return;
            }
            if (kind == ProtoKind.Tech ? existingTechs.ContainsKey(id) : existingRecipes.ContainsKey(id)) return;
            if (!staged.TryGetValue((kind, id), out var target) || target == entry)
            {
                Reject(entry, $"Invalid {kind} reference {id}.");
                return;
            }
            if (!dependents.TryGetValue(target, out var list)) dependents[target] = list = new();
            list.Add(entry);
        }

        foreach (var entry in entries)
        {
            var proto = (Proto)entry.Proto;
            bool exists = proto is RecipeProto ? existingRecipes.ContainsKey(proto.ID) : existingTechs.ContainsKey(proto.ID);
            if (exists) { Reject(entry, $"Duplicate {entry.Kind} ID {proto.ID} already present in LDB."); continue; }
            try { StableProtoIdRuntime.Validate(entry, proto.ID, exists, false); }
            catch (InvalidOperationException ex) { Reject(entry, ex.Message); continue; }
            if (staged.TryGetValue((entry.Kind, proto.ID), out var previous))
            {
                Reject(entry, $"Duplicate {entry.Kind} ID {proto.ID} already declared by {previous.OwnerModGuid}.");
                continue;
            }
            staged.Add((entry.Kind, proto.ID), entry);
        }
        foreach (var entry in staged.Values)
        {
            var proto = (Proto)entry.Proto;
            if (ProtoBuilderResolutionRuntime.IsStaged(proto) && ProtoBuilderResolutionRuntime.Failure(proto) is { } failure) { Reject(entry, failure); continue; }
            if (proto is RecipeProto recipe)
            {
                var error = CheckItems("input", recipe.Items, recipe.ItemCounts) ?? CheckItems("output", recipe.Results, recipe.ResultCounts);
                if (error != null) Reject(entry, error);
                else if (recipe.TimeSpend <= 0 || recipe.TimeSpend > int.MaxValue / 100000 || recipe.Type == ERecipeType.None ||
                    (recipe.Type == ERecipeType.Fractionate && (recipe.Items.Length != 1 || recipe.Results.Length != 1)))
                    Reject(entry, "Invalid recipe type, duration or fractionation arity.");
                continue;
            }
            var tech = (TechProto)proto;
            if ((ProtoBuilderResolutionRuntime.IsStaged(tech) || tech.Items?.Length > 0 || tech.ItemPoints?.Length > 0) &&
                CheckItems("research item", tech.Items, tech.ItemPoints) is { } cost) Reject(entry, cost);
            if ((tech.AddItems?.Length > 0 || tech.AddItemCounts?.Length > 0) &&
                CheckItems("reward", tech.AddItems, tech.AddItemCounts) is { } reward) Reject(entry, reward);
            foreach (int id in tech.PreItem ?? Array.Empty<int>())
                if (!items.ContainsKey(id)) Reject(entry, $"Missing prerequisite item {id}.");
            var unlocked = new HashSet<int>();
            foreach (int id in tech.UnlockRecipes ?? Array.Empty<int>())
            {
                if (!unlocked.Add(id)) Reject(entry, $"Duplicate recipe unlock {id}.");
                Require(entry, ProtoKind.Recipe, id);
            }
            foreach (int id in (tech.PreTechs ?? Array.Empty<int>()).Concat(tech.PreTechsImplicit ?? Array.Empty<int>()))
                Require(entry, ProtoKind.Tech, id);
        }
        foreach (var link in ProtoBuilderResolutionRuntime.Unlocks)
            if (staged.TryGetValue((ProtoKind.Recipe, link.Recipe.ID), out var entry) && entry.Proto == link.Recipe)
            {
                Require(entry, ProtoKind.Tech, link.Tech.ID);
                if (!ReferenceEquals(link.Tech, LDB.techs.Select(link.Tech.ID)) &&
                    (!staged.TryGetValue((ProtoKind.Tech, link.Tech.ID), out var tech) || !ReferenceEquals(link.Tech, tech.Proto)))
                    Reject(entry, $"Unlock technology {link.Tech.ID} no longer identifies the declared target.");
            }

        // Check both directions before modifying any vanilla unlock list.
        void RejectDependents()
        {
            while (invalid.Count > 0)
            {
                var target = invalid.Dequeue();
                if (dependents.TryGetValue(target, out var list))
                    foreach (var entry in list) Reject(entry, $"Rejected prerequisite {DescribeEntry(target)}.");
            }
        }
        RejectDependents();
        foreach (var binding in ProtoBuilderResolutionRuntime.TypeBindings)
        {
            if (!staged.TryGetValue((ProtoKind.Recipe, binding.Recipe.ID), out var entry) ||
                entry.Proto != binding.Recipe || rejected.Contains(entry)) continue;
            try { binding.Apply(); }
            catch (Exception ex) { Reject(entry, ex.Message); }
            if (ProtoBuilderResolutionRuntime.Failure(binding.Recipe) is { } reason) Reject(entry, reason);
            RejectDependents();
        }
        var boundRecipes = new HashSet<int>(DspCore.GameEnums.GetRecipeTypes().SelectMany(t => t.RecipeIds ?? Array.Empty<int>()));
        foreach (var entry in staged.Values)
        {
            if (entry.Proto is not RecipeProto recipe || rejected.Contains(entry)) continue;
            if (((int)recipe.Type == GameEnums.CustomRecipeTypeValue || !Enum.IsDefined(typeof(ERecipeType), recipe.Type)) &&
                !boundRecipes.Contains(recipe.ID)) Reject(entry, $"Unbound recipe type {(int)recipe.Type}.");
        }
        RejectDependents();
        var recipes = entries.Where(e => e.Proto is RecipeProto && !rejected.Contains(e)).ToArray();
        var techs = entries.Where(e => e.Proto is TechProto && !rejected.Contains(e)).ToArray();
        if (recipes.Length > 0) AddToSet(LDB.recipes, recipes, CoreDataPhase.Data, applied, false);
        if (techs.Length > 0) AddToSet(LDB.techs, techs, CoreDataPhase.Data, applied, false);
        foreach (var entry in entries) if (!applied.Contains(entry)) rejected.Add(entry);
        foreach (var link in ProtoBuilderResolutionRuntime.Unlocks)
            if (staged.TryGetValue((ProtoKind.Recipe, link.Recipe.ID), out var entry) && entry.Proto == link.Recipe && applied.Contains(entry)
                && ReferenceEquals(LDB.techs.Select(link.Tech.ID), link.Tech))
                RecipeProtoBuilder.AppendUnlock(link.Tech, link.Recipe.ID);
        DspCore.GameEnums.RemoveRejectedRecipes(new HashSet<int>(rejected.Select(e => e.Proto).OfType<RecipeProto>()
            .Where(r => LDB.recipes.Select(r.ID) == null).Select(r => r.ID)));
        DspCore.ProtoRegistration.DiscardStaged(rejected);
        ProtoBuilderResolutionRuntime.Finish();
    }

    private static void ResolveContent(bool includePrepared = false)
    {
        ProtoBuilderResolutionRuntime.ResolvePendingReferences();
        PublishContent(includePrepared);
    }

    private static void InitializeContent()
    {
        ResolveContent(includePrepared: true);
        if (DspCore.ProtoRegistration.GetAll().Count == 0) return;
        RunCacheStep("Research matrices", MatrixRuntime.EnsureInitialized);
        RunCacheStep("LDB data indices", RebuildAllDataIndices);
        RunCacheStep("Registered models", PreloadRegisteredModels);
        RunCacheStep("Initial proto relationships", PreloadRelationships);
        RunCacheStep("Recipe items", RecipeProto.InitRecipeItems);
        RunCacheStep("Recipe extensions", RecipeProjectionRuntime.Rebuild);
        RunCacheStep("Custom recipe types", RecipeTypeRuntime.Apply);
        RunCacheStep("Initial proto post-preload", PostPreloadRegisteredProtos);
        RunCacheStep("Tech dependencies", RebuildTechDependencies);
    }

    public static void RebuildDerivedCaches()
    {
        ResolveContent();
        StableProtoIdRuntime.FlushIfDirty();
        // GameMain.Awake creates both GPU instance sets. Finish model projection here without creating them again.
        RunCacheStep("Model descriptors", ModelRuntime.Apply);
        RunCacheStep("LDB data indices", RebuildAllDataIndices);
        RunCacheStep("Tech pages", TechPageRuntime.Rebuild);
        RunCacheStep("Research matrices", MatrixRuntime.RefreshDerivedCaches);
        RunCacheStep("Max model index", ModelProto.InitMaxModelIndex);
        RunCacheStep("Model indices", ModelProto.InitModelIndices);
        RunCacheStep("Model orders", ModelProto.InitModelOrders);
        RunCacheStep("Registered models", PreloadRegisteredModels);
        RunCacheStep("Final proto relationships", PreloadRelationships);
        RunCacheStep("PrefabDesc array", ModelRuntime.RebuildPrefabDescArray);
        RunCacheStep("Model colliders", RaycastLogic.LoadStatic);
        RunCacheStep("Item fuel needs", ItemProto.InitFuelNeeds);
        RunOptionalStaticStep("Item catalyst needs", typeof(ItemProto), "InitCatalystNeeds");
        RunOptionalStaticStep("Item catalyst ability", typeof(ItemProto), "InitCatalystAbilityById");
        RunCacheStep("Item turret needs", ItemProto.InitTurretNeeds);
        RunCacheStep("Item fluids", ItemProto.InitFluids);
        RunCacheStep("Item turrets", ItemProto.InitTurrets);
        RunCacheStep("Item enemy drop tables", ItemProto.InitEnemyDropTables);
        RunCacheStep("Item constructable items", ItemProto.InitConstructableItems);
        RunCacheStep("Item IDs", ItemProto.InitItemIds);
        RunCacheStep("Item indices", ItemProto.InitItemIndices);
        RunCacheStep("Mecha materials", ItemProto.InitMechaMaterials);
        RunItemPrefabCacheStep("Fighter indices", ItemProto.InitFighterIndices);
        RunItemPrefabCacheStep("Power facility indices", ItemProto.InitPowerFacilityIndices);
        RunCacheStep("Recipe items", RecipeProto.InitRecipeItems);
        RunCacheStep("Fractionator needs", RecipeProto.InitFractionatorNeeds);
        RunCacheStep("Custom item types", ItemTypeRuntime.Apply);
        RunCacheStep("Recipe extensions", RecipeProjectionRuntime.Rebuild);
        RunCacheStep("Custom recipe types", RecipeTypeRuntime.Apply);
        RunCacheStep("Custom veins", VeinRuntime.Apply);
        RunCacheStep("Vein miner color textures", VeinRuntime.ApplyMinerColorTextures);
        RunCacheStep("Planet theme modifiers", PlanetThemeRuntime.Apply);
        RunItemPrefabCacheStep("Production mask", RebuildProductionMasks);
        RunCacheStep("Signal key-id pairs", SignalProtoSet.InitSignalKeyIdPairs);
        RunCacheStep("Registered proto post-preload", PostPreloadRegisteredProtos);
        // StorageComponent constructors own LoadStatic. Only refresh registered entries if the tables already exist.
        RunCacheStep("Storage item tables", StackRuntime.RefreshItemTables);
        RunCacheStep("Tech dependencies", RebuildTechDependencies);
        RunCacheStep("Icon bindings", IconRuntime.ApplyIcons);
        RunCacheStep("Game icon set", RebuildGameIconSet);
        Production.NotifyChanged();
    }

    private static void PreloadRegisteredModels()
    {
        foreach (var entry in DspCore.ProtoRegistration.GetAll())
        {
            if (entry.Proto is not ModelProto model) continue;
            if (ModelRuntime.NeedsPreload(model)) SafePreload(model, "Preload");
            try { ModelRuntime.ConfigurePrefab(model); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.ModelRuntime", ex, new ErrorDiagnosticContext(ProtoId: model.ID));
                DspCore.Logger?.LogError($"Failed to configure model {model.ID}: {ex}");
            }
        }
    }

    private static void PostPreloadRegisteredProtos()
    {
        foreach (var tech in LDB.techs?.dataArray ?? Array.Empty<TechProto>())
            if (tech != null) SafePreload(tech, "Preload2");
        var entries = DspCore.ProtoRegistration.GetAll();
        if (entries.Count == 0)
        {
            return;
        }

        var seen = new HashSet<Proto>();
        foreach (var entry in entries)
        {
            if (entry.Proto is not Proto proto || !seen.Add(proto))
            {
                continue;
            }

            switch (proto)
            {
                case SignalProto signal:
                    NormalizeBasicStrings(signal, "IconPath", "IconTag");
                    SafePreload(signal, "Preload");
                    break;
                case TutorialProto tutorial:
                    SafePreload(tutorial, "Preload");
                    break;
            }
        }
    }

    // Preload2 会重载图标并对每个父节点全表扫描。按 LDB 顺序一次构建双向连线，隐式前置只参与消耗计算。
    private static void RebuildTechDependencies()
    {
        var set = LDB.techs;
        if (set == null || set.dataArray == null || set.dataArray.Length == 0) return;
        var techs = set.dataArray;

        var children = new Dictionary<TechProto, List<TechProto>>();
        var parents = new List<TechProto>();
        var unlocks = new List<RecipeProto>();
        foreach (var tech in techs)
        {
            if (tech == null) continue;
            unlocks.Clear();
            foreach (int id in tech.UnlockRecipes ?? Array.Empty<int>())
            {
                if (LDB.recipes?.Select(id) is { } recipe) unlocks.Add(recipe);
            }
            if (tech.unlockRecipeArray == null || !unlocks.SequenceEqual(tech.unlockRecipeArray)) tech.unlockRecipeArray = unlocks.ToArray();

            parents.Clear();
            foreach (int id in tech.PreTechs ?? Array.Empty<int>())
            {
                var parent = set.Select(id);
                if (parent == null) continue;
                parents.Add(parent);
                if (!children.TryGetValue(parent, out var list)) children.Add(parent, list = new List<TechProto>());
                list.Add(tech);
            }
            if (tech.preTechArray == null || !parents.SequenceEqual(tech.preTechArray)) tech.preTechArray = parents.ToArray();
        }
        foreach (var tech in techs)
        {
            if (tech == null) continue;
            if (children.TryGetValue(tech, out var list))
            {
                if (tech.postTechArray == null || !list.SequenceEqual(tech.postTechArray)) tech.postTechArray = list.ToArray();
            }
            else if (tech.postTechArray == null || tech.postTechArray.Length != 0)
            {
                tech.postTechArray = Array.Empty<TechProto>();
            }
        }

        // 原版递归会遍历显式和隐式前置。复用工作数组，只刷新依赖消耗，保留已有图标和属性覆盖。
        var method = AccessTools.Method(typeof(TechProto), "RescurCalcUnlockNeedItems")
            ?? throw new MissingMethodException(nameof(TechProto), "RescurCalcUnlockNeedItems");
        var calculate = (Action<TechProto, TechProto, int[], int[]>)method.CreateDelegate(typeof(Action<TechProto, TechProto, int[], int[]>));
        var visited = new int[StableProtoIdRuntime.MaxVanillaProtoId + 1];
        var totals = new int[visited.Length];
        foreach (var tech in techs)
        {
            if (tech == null) continue;
            Array.Clear(visited, 0, visited.Length);
            Array.Clear(totals, 0, totals.Length);
            try { calculate(tech, tech, visited, totals); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.ProtoRegistrationRuntime", ex, new ErrorDiagnosticContext(ProtoId: tech.ID));
            }
        }
    }

    internal static Dictionary<int, int> IndexById<T>(IReadOnlyList<T>? protos) where T : Proto
    {
        var indices = new Dictionary<int, int>(protos?.Count ?? 0);
        if (protos == null) return indices;
        for (var i = 0; i < protos.Count; i++)
        {
            var proto = protos[i];
            if (proto != null && !indices.ContainsKey(proto.ID)) indices.Add(proto.ID, i);
        }

        return indices;
    }

    private static void SafePreload(Proto proto, string methodName)
    {
        var method = AccessTools.Method(proto.GetType(), methodName, Type.EmptyTypes);
        if (method == null)
        {
            return;
        }

        try
        {
            method.Invoke(proto, null);
        }
        catch (Exception ex)
        {
            var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            DspCore.Errors.ReportException(
                "DSPCore.ProtoRegistrationRuntime",
                inner,
                new ErrorDiagnosticContext(ProtoId: proto.ID, Note: $"{proto.GetType().Name}.{methodName} failed"));
            DspCore.Logger?.LogWarning($"Failed to run {proto.GetType().Name}.{methodName} for proto {proto.ID} ({proto.Name}): {inner.Message}");
        }
    }

    private static void SafePreloadWithIndex(Proto proto, int index)
    {
        var method = AccessTools.Method(proto.GetType(), "Preload", new[] { typeof(int) });
        if (method == null)
        {
            return;
        }

        try
        {
            method.Invoke(proto, new object[] { index });
        }
        catch (Exception ex)
        {
            var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            DspCore.Errors.ReportException(
                "DSPCore.ProtoRegistrationRuntime",
                inner,
                new ErrorDiagnosticContext(ProtoId: proto.ID, Note: $"{proto.GetType().Name}.Preload({index}) failed"));
            DspCore.Logger?.LogWarning($"Failed to run {proto.GetType().Name}.Preload({index}) for proto {proto.ID} ({proto.Name}): {inner.Message}");
        }
    }

    private static void NormalizeItemForPreload(ItemProto item)
    {
        item.Name ??= string.Empty;
        NormalizeBasicStrings(item, "Description", "MiningFrom", "ProduceFrom", "IconPath", "IconTag");
    }

    private static void NormalizeRecipeForPreload(RecipeProto recipe)
    {
        recipe.Name ??= string.Empty;
        recipe.Items ??= Array.Empty<int>();
        recipe.ItemCounts ??= Array.Empty<int>();
        recipe.Results ??= Array.Empty<int>();
        recipe.ResultCounts ??= Array.Empty<int>();
        NormalizeBasicStrings(recipe, "Description", "IconPath", "IconTag");
    }

    private static void NormalizeTechForPreload(TechProto tech)
    {
        tech.Name ??= string.Empty;
        NormalizeBasicStrings(tech, "Desc", "Conclusion", "IconPath", "IconTag");
        NormalizeArrayField<int>(tech, "Items");
        NormalizeArrayField<int>(tech, "ItemPoints");
        NormalizeArrayField<int>(tech, "PreItem");
        NormalizeArrayField<int>(tech, "PreTechs");
        NormalizeArrayField<int>(tech, "PreTechsImplicit");
        NormalizeArrayField<int>(tech, "UnlockRecipes");
        NormalizeArrayField<int>(tech, "UnlockFunctions");
        NormalizeArrayField<double>(tech, "UnlockValues");
        NormalizeArrayField<int>(tech, "AddItems");
        NormalizeArrayField<int>(tech, "AddItemCounts");
        NormalizeArrayField<int>(tech, "PropertyOverrideItems");
        NormalizeArrayField<int>(tech, "PropertyItemCounts");
    }

    private static void NormalizeBasicStrings(object target, params string[] fieldNames)
    {
        var type = target.GetType();
        foreach (var fieldName in fieldNames)
        {
            var field = AccessTools.Field(type, fieldName);
            if (field != null && field.FieldType == typeof(string) && field.GetValue(target) == null)
            {
                field.SetValue(target, string.Empty);
            }
        }
    }

    private static void NormalizeArrayField<TElement>(object target, string fieldName)
    {
        var field = AccessTools.Field(target.GetType(), fieldName);
        if (field != null && field.FieldType == typeof(TElement[]) && field.GetValue(target) == null)
        {
            field.SetValue(target, Array.Empty<TElement>());
        }
    }

    private static void RunOptionalStaticStep(string name, Type type, string methodName)
    {
        var method = AccessTools.Method(type, methodName, Type.EmptyTypes);
        if (method == null || !method.IsStatic)
        {
            return;
        }

        RunCacheStep(name, () => method.Invoke(null, null));
    }

    private static void RunCacheStep(string name, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            DspCore.Errors.ReportException(
                "DSPCore.ProtoRegistrationRuntime",
                inner,
                new ErrorDiagnosticContext(Note: $"Proto cache rebuild step failed: {name}"));
            DspCore.Logger?.LogWarning($"Failed to rebuild DSP proto cache step {name}; continuing with remaining steps: {inner}");
        }
    }

    private static void RunItemPrefabCacheStep(string name, Action action)
    {
        RunCacheStep(name, () =>
        {
            var items = LDB.items?.dataArray;
            if (items == null)
            {
                action();
                return;
            }

            List<ItemProto>? patchedItems = null;
            foreach (var item in items)
            {
                if (item != null && item.prefabDesc == null)
                {
                    patchedItems ??= new List<ItemProto>();
                    patchedItems.Add(item);
                    item.prefabDesc = PrefabDesc.none;
                }
            }

            if (patchedItems == null)
            {
                action();
                return;
            }

            try
            {
                action();
            }
            finally
            {
                foreach (var item in patchedItems)
                {
                    item.prefabDesc = null;
                }
            }
        });
    }

    private const int VanillaProductionMaskBits = 1 | 2 | 4 | 8 | 64 | 128;
    private const int VanillaConsumptionMaskBits = 1 | 2 | 8 | 16 | 32 | 64 | 256;

    private static void RebuildProductionMasks()
    {
        var items = LDB.items?.dataArray;
        if (items != null)
        {
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item == null) continue;
                // 原版 InitProductionMask 只做 OR，先清除已知来源位，避免替换产物、矿脉或主题资源后残留旧位。
                // Vanilla InitProductionMask only ORs; clear known source bits so replaced sources leave no stale bits.
                item.productionMask &= ~VanillaProductionMaskBits;
                item.consumptionMask &= ~VanillaConsumptionMaskBits;
            }
        }
        // 原版只认识基础配方类型。仅在重算期间还原，异常时也恢复自定义投影。
        List<(RecipeProto Recipe, ERecipeType Type)>? projected = null;
        try
        {
            foreach (var recipe in LDB.recipes.dataArray)
            {
                if (recipe == null || (int)recipe.Type != GameEnums.CustomRecipeTypeValue && !RecipeTypeRuntime.IsCustomRecipe(recipe.ID)) continue;
                var basis = RecipeProjectionRuntime.GetEffectiveRecipeType(recipe.ID, recipe.Type);
                if (basis == recipe.Type) continue;
                (projected ??= new()).Add((recipe, recipe.Type));
                recipe.Type = basis;
            }
            ItemProto.InitProductionMask();
        }
        finally
        {
            if (projected != null)
                foreach (var entry in projected) entry.Recipe.Type = entry.Type;
        }
    }

    private static void RebuildGameIconSet()
    {
        if (GameMain.iconSet == null)
        {
            return;
        }

        if (GameMain.iconSet.loaded) GameMain.iconSet.Destroy();
        GameMain.iconSet.Create();
    }

    public static void RebuildAllDataIndices()
    {
        foreach (var property in typeof(LDB).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            var propertyType = property.PropertyType;
            var protoType = GetProtoSetElementType(propertyType);
            if (protoType == null)
            {
                continue;
            }

            var protoSet = property.GetValue(null);
            if (protoSet == null)
            {
                continue;
            }

            var method = typeof(ProtoRegistrationRuntime).GetMethod(nameof(RebuildDataIndices), BindingFlags.NonPublic | BindingFlags.Static);
            method!.MakeGenericMethod(protoType).Invoke(null, new[] { protoSet });
        }
    }

    private static Type GetConcreteProtoType(Type declaredType, Type runtimeType)
    {
        return typeof(Proto).IsAssignableFrom(declaredType) && !declaredType.IsAbstract ? declaredType : runtimeType;
    }

    private static void AddProtoGroup(Type protoType, IReadOnlyList<ProtoRegistrationEntry> protos, CoreDataPhase phase,
        HashSet<ProtoRegistrationEntry> applied)
    {
        var property = FindLdbProtoSetProperty(protoType);
        if (property == null)
        {
            DspCore.Logger?.LogWarning($"No LDB ProtoSet found for {protoType.FullName}; skipped {protos.Count} {phase} registrations.");
            return;
        }

        var protoSet = property.GetValue(null);
        if (protoSet == null)
        {
            DspCore.Logger?.LogWarning($"LDB ProtoSet {property.Name} is null; skipped {protos.Count} {phase} registrations.");
            return;
        }

        var method = typeof(ProtoRegistrationRuntime).GetMethod(nameof(AddToSet), BindingFlags.NonPublic | BindingFlags.Static);
        method!.MakeGenericMethod(protoType).Invoke(null, new object[] { protoSet, protos, phase, applied, false });
    }

    private static PropertyInfo? FindLdbProtoSetProperty(Type protoType)
    {
        var targetType = typeof(ProtoSet<>).MakeGenericType(protoType);
        return typeof(LDB).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(property => targetType.IsAssignableFrom(property.PropertyType));
    }

    private static Type? GetProtoSetElementType(Type type)
    {
        Type? current = type;
        while (current != null)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(ProtoSet<>))
            {
                return current.GetGenericArguments()[0];
            }

            current = current.BaseType;
        }

        return null;
    }

    private static void AddToSet<T>(ProtoSet<T> protoSet, IReadOnlyList<ProtoRegistrationEntry> entries, CoreDataPhase phase,
        HashSet<ProtoRegistrationEntry> applied, bool verifyGroup) where T : Proto
    {
        var list = (protoSet.dataArray ?? Array.Empty<T>()).ToList();
        var indices = IndexById(list);
        var seen = new Dictionary<int, ProtoRegistrationEntry>();
        var added = new List<ProtoRegistrationEntry>();
        for (int start = 0, end; start < entries.Count; start = end)
        {
            var first = entries[start];
            int length = first.StableId?.RangeLength ?? 1;
            end = start + 1;
            // CloneModels queues the complete range together. Never consume a neighboring primary.
            while (end - start < length && end < entries.Count && entries[end].StableId == null &&
                   entries[end].OwnerModGuid == first.OwnerModGuid) end++;
            try
            {
                if (end - start != length) throw new InvalidOperationException($"Incomplete model range for {DescribeEntry(first)}.");
                for (int i = start; i < end; i++)
                {
                    var entry = entries[i];
                    var proto = (T)entry.Proto;
                    bool exists = indices.ContainsKey(proto.ID);
                    if (proto.ID <= 0) throw new InvalidOperationException($"Registered {DescribeEntry(entry)} has no positive ID.");
                    if (seen.TryGetValue(proto.ID, out var previous))
                        throw new InvalidOperationException($"Duplicate {typeof(T).Name} ID {proto.ID} in {phase}: {DescribeEntry(previous)} and {DescribeEntry(entry)}.");
                    if (i != start && (exists || proto.ID != ((T)first.Proto).ID + (i - start)))
                        throw new InvalidOperationException($"Invalid variant {DescribeEntry(entry)} for {DescribeEntry(first)}.");
                    StableProtoIdRuntime.Validate(entry, proto.ID, exists, variant: i != start);
                    if (phase == CoreDataPhase.Data && exists)
                        throw new InvalidOperationException($"Registered {DescribeEntry(entry)} conflicts with existing LDB data.");
                    if (proto is ModelProto model) ProtoIdSnapshot.CheckBinding(model.PrefabPath ?? string.Empty);
                }
            }
            catch (Exception ex)
            {
                for (int i = start; i < end; i++)
                    if (entries[i].Proto is ModelProto rejected &&
                        (!indices.TryGetValue(rejected.ID, out var acceptedIndex) || !ReferenceEquals(list[acceptedIndex], rejected)))
                        ModelRuntime.DiscardPrefabConfiguration(rejected);
                DspCore.Errors.ReportException(first.OwnerModGuid, ex);
                DspCore.Logger?.LogError($"Rejected {phase} proto {DescribeEntry(first)}: {ex}");
                continue;
            }

            for (int i = start; i < end; i++)
            {
                var entry = entries[i];
                var proto = (T)entry.Proto;
                seen.Add(proto.ID, entry);
                if (indices.TryGetValue(proto.ID, out int index)) list[index] = proto;
                else
                {
                    index = list.Count;
                    list.Add(proto);
                    added.Add(entry);
                }
                if (proto is ItemProto || proto is RecipeProto) SetIndex(proto, index);
                DspCore.Logger?.LogInfo($"Applied {phase} proto {proto.ID} {proto.Name} to {typeof(T).Name} at index {index}.");
            }
        }

        if (verifyGroup && added.Count != entries.Count) throw new InvalidOperationException("Incomplete external proto group.");
        if (seen.Count == 0) return;
        protoSet.dataArray = list.ToArray();
        RebuildDataIndices(protoSet);
        if (protoSet is ModelProtoSet models) models.OnAfterDeserialize();
        if (verifyGroup && entries.Any(e => !ReferenceEquals(protoSet.Select(((T)e.Proto).ID), e.Proto)))
            throw new InvalidOperationException("Incomplete external proto projection.");
        foreach (var entry in added)
        {
            var proto = (T)entry.Proto;
            string binding = proto is ModelProto model ? model.PrefabPath ?? string.Empty : string.Empty;
            StableProtoIdRuntime.Activate(entry.Kind, proto.ID, entry.OwnerModGuid, binding);
        }
        applied.UnionWith(seen.Values);
    }

    private static string DescribeEntry(ProtoRegistrationEntry entry)
    {
        return $"{entry.OwnerModGuid}/{entry.Kind}/{(entry.Proto is Proto proto ? proto.ID.ToString() + ":" + proto.Name : entry.Proto.GetType().Name)}";
    }

    private static void RebuildDataIndices<T>(ProtoSet<T> protoSet)
        where T : Proto
    {
        var indices = new Dictionary<int, int>();
        var dataArray = protoSet.dataArray ?? Array.Empty<T>();
        for (var i = 0; i < dataArray.Length; i++)
        {
            var proto = dataArray[i];
            if (proto == null)
            {
                continue;
            }

            proto.sid ??= proto.SID;
            indices[proto.ID] = i;
        }

        var indicesField = AccessTools.Field(typeof(ProtoSet<T>), "dataIndices");
        if (indicesField != null)
        {
            indicesField.SetValue(protoSet, indices);
        }
        else
        {
            DspCore.Logger?.LogWarning($"ProtoSet<{typeof(T).Name}>.dataIndices is not accessible; Select(id) may not see new protos.");
        }
    }

    private static void SetIndex(object proto, int index)
    {
        var type = proto.GetType();
        var property = AccessTools.Property(type, "index");
        if (property?.CanWrite == true)
        {
            property.SetValue(proto, index);
            return;
        }

        var field = AccessTools.Field(type, "index");
        field?.SetValue(proto, index);
    }

    internal static void ResetForTests()
    {
        started = 0;
        dispatching = false;
        current = null;
        ModifiedBy = null;
        afterRebuild = null;
        AppliedEarly.Clear();
        auditor = null;
    }
}

[HarmonyPatch(typeof(VFPreload), "InvokeOnLoadWorkEnded")]
[HarmonyAfter(LegacyPluginGuids.LdbTool, LegacyPluginGuids.CommonApi)]
internal static class ProtoRegistrationRuntimePatches
{
    private static void Prefix(out bool __state)
    {
        __state = !ProtoRegistrationRuntime.Started;
        if (!__state) return;
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
    }

    private static void Postfix(bool __state)
    {
        if (!__state) return;
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        BuildBarRuntime.Apply();
        Stacks.Refresh();
        Proliferators.Refresh();
        BuildBarRuntime.CompleteLoading();
        DiagnosticRuntime.RunPostLoadChecks();
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.PostLoad);
    }
}
