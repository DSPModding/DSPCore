using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

internal static class ProtoRegistrationRuntime
{
    private static readonly HashSet<CoreDataPhase> StartedPhases = new();
    private static readonly HashSet<CoreDataPhase> ClosedPhases = new();
    private static readonly HashSet<ProtoRegistrationEntry> AppliedEarly = new();

    internal static void CheckRegistrationPhase(CoreDataPhase phase, bool callback)
    {
        if (phase is < CoreDataPhase.Data or > CoreDataPhase.PostLoad) throw new ArgumentOutOfRangeException(nameof(phase));
        if ((callback ? StartedPhases : ClosedPhases).Contains(phase))
            throw new InvalidOperationException($"{phase} no longer accepts {(callback ? "callbacks" : "protos")}.");
    }

    // Some loaders require Select(id) to succeed before the normal phase callbacks begin.
    // Preflight the whole group so a rejected group can still run through its original writer.
    internal static bool TryApplyExternal<T>(ProtoSet<T> set, IReadOnlyList<ProtoRegistrationEntry> entries) where T : Proto
    {
        if (entries.Count == 0 || set?.dataArray == null) return false;
        lock (StableProtoIdRuntime.SyncRoot)
        {
            var first = entries[0];
            CheckRegistrationPhase(first.Phase, callback: true);
            var original = set.dataArray;
            var occupied = new HashSet<int>(original.Where(p => p != null).Select(p => p.ID));
            foreach (var entry in entries)
            {
                if (entry.Proto is not T proto || entry.ProtoType != typeof(T) || entry.Phase != first.Phase ||
                    entry.Kind != first.Kind || entry.StableId != null || !occupied.Add(proto.ID)) return false;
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
                DspCore.ProtoRegistration.Register(entry.ProtoType, entry.Proto, entry.OwnerModGuid, entry.Phase, entry.Kind, entry.Purpose);
            AppliedEarly.UnionWith(applied);
            return true;
        }
    }

    public static void ApplyPhase(CoreDataPhase phase)
    {
        lock (StableProtoIdRuntime.SyncRoot)
        {
            if (!StartedPhases.Add(phase)) return;
        }

        StableProtoIdRuntime.BeginBatch();
        try
        {
            try { ExecutePhaseActions(phase); }
            finally
            {
                lock (StableProtoIdRuntime.SyncRoot) ClosedPhases.Add(phase);
            }

            var registrations = DspCore.ProtoRegistration.GetByPhase(phase);
            if (registrations.Count == 0)
            {
                return;
            }

            var applied = new HashSet<ProtoRegistrationEntry>();
            foreach (var entry in registrations)
                if (AppliedEarly.Remove(entry) || (entry.Proto is Proto proto && ProtoBuilderResolutionRuntime.IsStaged(proto))) applied.Add(entry);
            var grouped = registrations
                .Where(item => item.Proto is Proto && !applied.Contains(item))
                .GroupBy(item => GetConcreteProtoType(item.ProtoType, item.Proto.GetType()));

            foreach (var group in grouped)
            {
                try
                {
                    AddProtoGroup(group.Key, group.ToList(), phase, applied);
                }
                catch (Exception ex)
                {
                    DspCore.Errors.ReportException("DSPCore.ProtoRegistrationRuntime", ex);
                    DspCore.Logger?.LogError($"Failed to apply {phase} proto group {group.Key.FullName}: {ex}");
                }
            }
            DspCore.ProtoRegistration.RetainApplied(phase, applied);
        }
        finally
        {
            StableProtoIdRuntime.EndBatch();
        }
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

    internal static void ExecuteExternalEdit(string owner, Action<ProtoPhaseContext> configure)
    {
        CheckRegistrationPhase(CoreDataPhase.DataFinalFixes, callback: true);
        auditor?.BeginPhase();
        ExecuteAction(new ProtoRegistryFacade.ProtoPhaseAction(owner, CoreDataPhase.DataFinalFixes, configure,
            0, null, 0, Array.Empty<string>(), Array.Empty<string>()), auditor);
    }

    private static void ExecuteAction(ProtoRegistryFacade.ProtoPhaseAction action, VanillaMutationAuditor? audit)
    {
        var phase = action.Phase;
        try
        {
            var context = new ProtoPhaseContext(action.OwnerModGuid, phase, DspCore.ProtoRegistration);
            action.Configure(context);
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
        MatrixRuntime.EnsureInitialized();
        var registered = new HashSet<object>();
        foreach (var entry in DspCore.ProtoRegistration.GetAll())
        {
            if (entry.Proto == null || !registered.Add(entry.Proto)) continue;
            if (entry.Proto is RecipeProto recipe) NormalizeRecipeForPreload(recipe);
            if (entry.Proto is TechProto tech) NormalizeTechForPreload(tech);
        }

        PreloadOptionalLdbSet("milestones", registered);
        PreloadOptionalLdbSet("journalPatterns", registered);
        PreloadOptionalLdbSet("veins", registered);

        var techs = LDB.techs?.dataArray;
        if (techs != null)
        {
            for (var i = 0; i < techs.Length; i++)
            {
                var tech = techs[i];
                if (tech != null && !registered.Contains(tech)) SafePreload(tech, "Preload");
            }
        }

        var items = LDB.items?.dataArray;
        if (items != null)
        {
            var recipesField = AccessTools.Field(typeof(ItemProto), "recipes");
            var rawMatsField = AccessTools.Field(typeof(ItemProto), "rawMats");
            for (var i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item == null) continue;
                recipesField?.SetValue(item, null);
                rawMatsField?.SetValue(item, null);
            }

            for (var i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item != null && !registered.Contains(item)) SafePreloadWithIndex(item, i);
            }
        }

        var recipes = LDB.recipes?.dataArray;
        if (recipes != null)
        {
            for (var i = 0; i < recipes.Length; i++)
            {
                var recipe = recipes[i];
                if (recipe != null && !registered.Contains(recipe)) SafePreloadWithIndex(recipe, i);
            }
        }

        if (techs != null)
        {
            for (var i = 0; i < techs.Length; i++)
            {
                var tech = techs[i];
                if (tech != null && !registered.Contains(tech)) SafePreload(tech, "Preload2");
            }
        }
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

    private static void PublishContent()
    {
        var entries = DspCore.ProtoRegistration.GetAll()
            .Where(e => e.Proto is Proto p && ProtoBuilderResolutionRuntime.IsStaged(p)).ToArray();
        if (entries.Length == 0) return;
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
            try { StableProtoIdRuntime.Validate(entry, proto.ID, exists, false); }
            catch (InvalidOperationException ex) { Reject(entry, ex.Message); continue; }
            staged.Add((entry.Kind, proto.ID), entry);
        }
        foreach (var entry in staged.Values)
        {
            var proto = (Proto)entry.Proto;
            if (ProtoBuilderResolutionRuntime.Failure(proto) is { } failure) { Reject(entry, failure); continue; }
            if (proto is RecipeProto recipe)
            {
                var error = CheckItems("input", recipe.Items, recipe.ItemCounts) ?? CheckItems("output", recipe.Results, recipe.ResultCounts);
                if (error != null) Reject(entry, error);
                else if (recipe.TimeSpend <= 0 || recipe.Type == ERecipeType.None || !Enum.IsDefined(typeof(ERecipeType), recipe.Type) ||
                    (recipe.Type == ERecipeType.Fractionate && (recipe.Items.Length != 1 || recipe.Results.Length != 1)))
                    Reject(entry, "Invalid recipe type, duration or fractionation arity.");
                continue;
            }
            var tech = (TechProto)proto;
            if (CheckItems("research item", tech.Items, tech.ItemPoints) is { } cost) Reject(entry, cost);
            if ((tech.AddItems?.Length > 0 || tech.AddItemCounts?.Length > 0) &&
                CheckItems("reward", tech.AddItems, tech.AddItemCounts) is { } reward) Reject(entry, reward);
            foreach (int id in tech.PreItem ?? Array.Empty<int>())
                if (!items.ContainsKey(id)) Reject(entry, $"Missing prerequisite item {id}.");
            foreach (int id in tech.UnlockRecipes ?? Array.Empty<int>()) Require(entry, ProtoKind.Recipe, id);
            foreach (int id in (tech.PreTechs ?? Array.Empty<int>()).Concat(tech.PreTechsImplicit ?? Array.Empty<int>()))
                Require(entry, ProtoKind.Tech, id);
        }
        foreach (var link in ProtoBuilderResolutionRuntime.Unlocks)
            if (staged.TryGetValue((ProtoKind.Recipe, link.Recipe.ID), out var entry) && entry.Proto == link.Recipe)
                Require(entry, ProtoKind.Tech, link.Tech.ID);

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
        var recipes = entries.Where(e => e.Proto is RecipeProto && !rejected.Contains(e)).ToArray();
        var techs = entries.Where(e => e.Proto is TechProto && !rejected.Contains(e)).ToArray();
        if (recipes.Length > 0) AddToSet(LDB.recipes, recipes, CoreDataPhase.Data, applied, false);
        if (techs.Length > 0) AddToSet(LDB.techs, techs, CoreDataPhase.Data, applied, false);
        foreach (var entry in entries) if (!applied.Contains(entry)) rejected.Add(entry);
        foreach (var link in ProtoBuilderResolutionRuntime.Unlocks)
            if (staged.TryGetValue((ProtoKind.Recipe, link.Recipe.ID), out var entry) && entry.Proto == link.Recipe && applied.Contains(entry))
                RecipeProtoBuilder.AppendUnlock(link.Tech, link.Recipe.ID);
        DspCore.GameEnums.RemoveRejectedRecipes(new HashSet<int>(rejected.Select(e => e.Proto).OfType<RecipeProto>().Select(r => r.ID)));
        DspCore.ProtoRegistration.DiscardStaged(rejected);
        ProtoBuilderResolutionRuntime.Finish();
    }

    public static void RebuildDerivedCaches()
    {
        ProtoBuilderResolutionRuntime.ResolvePendingReferences();
        PublishContent();
        StableProtoIdRuntime.FlushIfDirty();
        // GameMain.Awake creates both GPU instance sets. Finish model projection here without creating them again.
        RunCacheStep("Model descriptors", ModelRuntime.Apply);
        RunCacheStep("LDB data indices", RebuildAllDataIndices);
        RunCacheStep("Tech pages", TechPageRuntime.Rebuild);
        RunCacheStep("Research matrices", MatrixRuntime.RefreshDerivedCaches);
        RunCacheStep("Max model index", ModelProto.InitMaxModelIndex);
        RunCacheStep("Model indices", ModelProto.InitModelIndices);
        RunCacheStep("Model orders", ModelProto.InitModelOrders);
        RunCacheStep("Registered proto preload", PreloadRegisteredProtos);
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

    private static void PreloadRegisteredProtos()
    {
        var entries = DspCore.ProtoRegistration.GetAll();
        if (entries.Count == 0)
        {
            return;
        }

        var seen = new HashSet<Proto>();
        var items = new List<ItemProto>();
        var recipes = new List<RecipeProto>();
        var techs = new List<TechProto>();
        var models = new List<ModelProto>();

        foreach (var entry in entries)
        {
            if (entry.Proto is not Proto proto || !seen.Add(proto))
            {
                continue;
            }

            switch (proto)
            {
                case ModelProto model:
                    models.Add(model);
                    break;
                case ItemProto item:
                    items.Add(item);
                    break;
                case RecipeProto recipe:
                    recipes.Add(recipe);
                    break;
                case TechProto tech:
                    techs.Add(tech);
                    break;
            }
        }

        foreach (var model in models)
        {
            if (model.prefabDesc == null)
            {
                SafePreload(model, "Preload");
            }
            try { ModelRuntime.ConfigurePrefab(model); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.ModelRuntime", ex, new ErrorDiagnosticContext(ProtoId: model.ID));
                DspCore.Logger?.LogError($"Failed to configure model {model.ID}: {ex}");
            }
        }

        // ItemProto.FindRecipes and FindPreTech scan other protos before their own Preload runs.
        foreach (var recipe in recipes) NormalizeRecipeForPreload(recipe);
        foreach (var tech in techs) NormalizeTechForPreload(tech);

        var itemIndices = IndexById(LDB.items?.dataArray);
        var registeredItemIds = new HashSet<int>();
        foreach (var item in items)
        {
            NormalizeItemForPreload(item);
            registeredItemIds.Add(item.ID);
            itemIndices.TryGetValue(item.ID, out var index);
            SafePreloadWithIndex(item, index);
        }

        // 确保被原位修改过 IconPath 但未重新注册的原版物品在配方预载前已有图标。
        var allItems = LDB.items?.dataArray;
        if (allItems != null)
        {
            for (var i = 0; i < allItems.Length; i++)
            {
                var item = allItems[i];
                if (item != null && !seen.Contains(item) && GetProtoIconSprite(item) == null && !string.IsNullOrEmpty(item.IconPath))
                {
                    SafePreloadWithIndex(item, i);
                }
            }
        }

        var recipeIndices = IndexById(LDB.recipes?.dataArray);
        foreach (var recipe in recipes)
        {
            recipeIndices.TryGetValue(recipe.ID, out var index);
            SafePreloadWithIndex(recipe, index);
        }

        // 原版配方若在 DataFinalFixes 阶段先于注册物品完成 Preload，
        // 当其 IconPath 为空且产物指向新注册物品（或图标仍为空）时，此时补一次 Preload 同步产物图标。
        var allRecipes = LDB.recipes?.dataArray;
        if (allRecipes != null)
        {
            for (var i = 0; i < allRecipes.Length; i++)
            {
                var recipe = allRecipes[i];
                if (recipe == null || seen.Contains(recipe)) continue;
                var recipeSprite = GetProtoIconSprite(recipe);
                bool missingIcon = recipeSprite == null;
                bool staleResultIcon = false;
                if (string.IsNullOrEmpty(recipe.IconPath) && recipe.Results is { Length: > 0 })
                {
                    var resultId = recipe.Results[0];
                    if (registeredItemIds.Contains(resultId))
                    {
                        staleResultIcon = true;
                    }
                    else if (!missingIcon)
                    {
                        var resultItem = LDB.items?.Select(resultId);
                        var resultSprite = resultItem != null ? GetProtoIconSprite(resultItem) : null;
                        if (resultSprite != null && !ReferenceEquals(recipeSprite, resultSprite))
                        {
                            staleResultIcon = true;
                        }
                    }
                }

                if (missingIcon || staleResultIcon)
                {
                    SafePreloadWithIndex(recipe, i);
                }
            }
        }

        foreach (var tech in techs)
        {
            SafePreload(tech, "Preload");
        }

        var allTechs = LDB.techs?.dataArray;
        if (allTechs != null)
        {
            for (var i = 0; i < allTechs.Length; i++)
            {
                var tech = allTechs[i];
                if (tech != null && !seen.Contains(tech) && GetProtoIconSprite(tech) == null && !string.IsNullOrEmpty(tech.IconPath))
                {
                    SafePreload(tech, "Preload");
                }
            }
        }
    }

    private static readonly PropertyInfo? ItemIconSpriteProp = AccessTools.Property(typeof(ItemProto), "iconSprite");
    private static readonly PropertyInfo? RecipeIconSpriteProp = AccessTools.Property(typeof(RecipeProto), "iconSprite");
    private static readonly PropertyInfo? TechIconSpriteProp = AccessTools.Property(typeof(TechProto), "iconSprite");

    private static object? GetProtoIconSprite(Proto proto)
    {
        var prop = proto switch
        {
            ItemProto => ItemIconSpriteProp,
            RecipeProto => RecipeIconSpriteProp,
            TechProto => TechIconSpriteProp,
            _ => null
        };
        return prop?.GetValue(proto);
    }

    private static void PostPreloadRegisteredProtos()
    {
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
                case TechProto tech:
                    SafePreload(tech, "Preload2");
                    break;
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
            // Vanilla techs do not run Preload2 again after mods attach recipes.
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
                if (recipe == null || (int)recipe.Type != GameEnums.CustomRecipeTypeValue) continue;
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

            proto.name ??= proto.Name;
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
        StartedPhases.Clear();
        AppliedEarly.Clear();
        ClosedPhases.Clear();
        auditor = null;
    }
}

[HarmonyPatch(typeof(VFPreload), "InvokeOnLoadWorkEnded")]
[HarmonyAfter(LegacyPluginGuids.LdbTool, LegacyPluginGuids.CommonApi)]
internal static class ProtoRegistrationRuntimePatches
{
    private static void Prefix()
    {
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
    }

    private static void Postfix()
    {
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        BuildBarRuntime.Apply();
        Stacks.Refresh();
        Proliferators.Refresh();
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.PostLoad);
        BuildBarRuntime.CompleteLoading();
        DiagnosticRuntime.RunPostLoadChecks();
    }
}
