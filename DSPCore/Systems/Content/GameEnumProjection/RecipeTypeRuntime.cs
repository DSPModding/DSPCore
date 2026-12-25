using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class RecipeTypeRuntime
{
    private const ERecipeType Marker = (ERecipeType)GameEnums.CustomRecipeTypeValue;
    private static readonly Dictionary<int, RecipeTypeDescriptor> RecipeTypes = new();
    private static readonly Dictionary<int, HashSet<int>> LegacyMachines = new();
    private static readonly Dictionary<int, ItemProto> ProjectedMachines = new();
    private static readonly Dictionary<int, HashSet<RecipeType>> MachineTypes = new();
    private static readonly Dictionary<int, IReadOnlyList<RecipeType>> MachineLists = new();
    private static readonly Dictionary<int, RecipeType> DedicatedTypes = new();
    private static readonly Dictionary<RecipeProto, ERecipeType> OriginalTypes = new();
    [ThreadStatic] private static bool approvedRecipe;
    private static int currentAssemblerEntityId;
    private static PlanetFactory? currentAssemblerFactory;
    [ThreadStatic]
    private static PlanetFactory? scopedFactory;

    public static void Apply()
    {
        foreach (var pair in OriginalTypes)
        {
            var recipe = pair.Key;
            if (RecipeTypes.TryGetValue(recipe.ID, out var descriptor) &&
                (int)recipe.Type == (descriptor.CustomEnumValue ?? GameEnums.CustomRecipeTypeValue))
                recipe.Type = pair.Value;
        }
        OriginalTypes.Clear();
        RecipeTypes.Clear();
        LegacyMachines.Clear();
        ProjectedMachines.Clear();
        MachineTypes.Clear();
        MachineLists.Clear();
        DedicatedTypes.Clear();
        foreach (var descriptor in DspCore.GameEnums.GetRecipeTypes())
        {
            DspCore.GameEnums.GetOrAssignRecipeTypeRuntimeId(descriptor.Id);
            var type = new RecipeType(descriptor.Id);
            var projection = (ERecipeType)(descriptor.CustomEnumValue ?? GameEnums.CustomRecipeTypeValue);
            if (projection != Marker) DedicatedTypes[(int)projection] = type;
            if (descriptor.AssemblerItemIds != null)
                foreach (var id in descriptor.AssemblerItemIds)
                    if (id is > 0 and < 12000) AddMachineType(id, type);
            if (descriptor.RecipeIds == null) continue;
            foreach (var recipeId in descriptor.RecipeIds)
            {
                var recipe = recipeId is > 0 and < 12000 ? LDB.recipes.Select(recipeId) : null;
                if (recipe == null)
                {
                    DspCore.Logger?.LogWarning($"Recipe type {descriptor.Id} references missing recipe {recipeId}.");
                    continue;
                }
                if (!OriginalTypes.ContainsKey(recipe))
                {
                    OriginalTypes.Add(recipe, recipe.Type);
                    RecipeProjectionRuntime.RecordBaseRecipeType(recipe, recipe.Type);
                }
                // Old declarations could name the same recipe in multiple explicit machine lists.
                if (RecipeTypes.TryGetValue(recipeId, out var previous) && previous.AssemblerItemIds is { Count: > 0 } ids)
                {
                    if (!LegacyMachines.TryGetValue(recipeId, out var allowed)) LegacyMachines.Add(recipeId, allowed = new());
                    allowed.UnionWith(ids);
                }
                RecipeTypes[recipeId] = descriptor;
                recipe.Type = projection;
            }
        }
        foreach (var item in LDB.items?.dataArray ?? Array.Empty<ItemProto>())
        {
            if (item == null || item.ID is <= 0 or >= 12000) continue;
            ProjectedMachines[item.ID] = item;
            if (DspCore.GameEnums.GetAssemblerTypes(item) is { } explicitTypes)
            {
                MachineTypes[item.ID] = new HashSet<RecipeType>(explicitTypes);
                MachineLists[item.ID] = Array.AsReadOnly(explicitTypes);
            }
            else if (item.prefabDesc is { isAssembler: true } desc && ValidValue(desc.assemblerRecipeType))
            {
                AddMachineType(item.ID, ResolveValue(desc.assemblerRecipeType));
            }
        }
        foreach (var pair in MachineTypes)
            if (!MachineLists.ContainsKey(pair.Key)) MachineLists.Add(pair.Key, Array.AsReadOnly(pair.Value.ToArray()));
    }

    private static void AddMachineType(int itemId, RecipeType type)
    {
        if (!MachineTypes.TryGetValue(itemId, out var types)) MachineTypes.Add(itemId, types = new());
        types.Add(type);
    }

    private static bool ValidValue(ERecipeType value) => (int)value is > 0 and <= byte.MaxValue && value != Marker;

    private static RecipeType ResolveValue(ERecipeType value) =>
        DedicatedTypes.TryGetValue((int)value, out var type) ? type : new RecipeType(value);

    internal static bool HasLegacyMachineOverrides(int recipeId) => LegacyMachines.ContainsKey(recipeId);

    internal static bool IsCustomRecipe(int recipeId) => TryGetRecipeType(recipeId, out _);

    internal static bool TryGetRecipeType(int recipeId, out RecipeTypeDescriptor descriptor)
    {
        if (RecipeTypes.TryGetValue(recipeId, out descriptor!) && LDB.recipes?.Select(recipeId) is { } recipe &&
            OriginalTypes.ContainsKey(recipe)) return true;
        descriptor = null!;
        return false;
    }

    internal static bool TryResolveRecipeType(int recipeId, out RecipeType type)
    {
        type = default;
        if (recipeId is <= 0 or >= 12000 || LDB.recipes?.Select(recipeId) is not { } recipe) return false;
        if (RecipeTypes.TryGetValue(recipeId, out var descriptor) && OriginalTypes.ContainsKey(recipe)) type = new RecipeType(descriptor.Id);
        else if (ValidValue(recipe.Type)) type = ResolveValue(recipe.Type);
        else return false;
        return true;
    }

    internal static bool TryGetAssemblerRecipeTypes(int machineItemId, out IReadOnlyList<RecipeType> types)
    {
        if (MachineLists.TryGetValue(machineItemId, out types!) &&
            ProjectedMachines.TryGetValue(machineItemId, out var projected) && ReferenceEquals(projected, LDB.items?.Select(machineItemId)) && projected.prefabDesc?.isAssembler == true) return true;
        types = Array.Empty<RecipeType>();
        return false;
    }

    public static bool CanMachineTypeUseRecipeType(ERecipeType machineType, ERecipeType recipeType) =>
        ValidValue(machineType) && ValidValue(recipeType) &&
        (machineType == recipeType || AcceptsByRegisteredMatcher(machineType, recipeType));

    internal static bool CanMachineUseRecipe(int machineItemId, int recipeId)
    {
        if (machineItemId is <= 0 or >= 12000 || !TryResolveRecipeType(recipeId, out var type)) return false;
        var item = LDB.items?.Select(machineItemId);
        if (item?.prefabDesc is not { isAssembler: true } desc) return false;
        bool projected = ProjectedMachines.TryGetValue(machineItemId, out var original) && ReferenceEquals(original, item);
        if (projected && MachineTypes.TryGetValue(machineItemId, out var types) && types.Contains(type)) return true;
        if (projected && type.Id != null && LegacyMachines.TryGetValue(recipeId, out var allowed) && allowed.Contains(machineItemId) &&
            DspCore.GameEnums.GetAssemblerTypes(item) == null) return true;
        var recipeType = type.Id == null ? type.Native : LDB.recipes.Select(recipeId)!.Type;
        if (type.Id == null && DspCore.GameEnums.GetAssemblerTypes(item) == null)
            return CanMachineTypeUseRecipeType(desc.assemblerRecipeType, recipeType);
        return AcceptsByRegisteredMatcher(desc.assemblerRecipeType, recipeType);
    }

    // Copy only transports settings. Writes must first pass the ID-aware guard on the target object.
    private static bool CopyMachineFirst(ERecipeType machine, ERecipeType recipe) =>
        machine == Marker || recipe == Marker || DedicatedTypes.ContainsKey((int)recipe) || CanMachineTypeUseRecipeType(machine, recipe);
    private static bool CopyRecipeFirst(ERecipeType recipe, ERecipeType machine) => CopyMachineFirst(machine, recipe);
    private static bool PasteMachineFirst(ERecipeType machine, ERecipeType recipe) =>
        approvedRecipe || CanMachineTypeUseRecipeType(machine, recipe);
    private static bool PasteRecipeFirst(ERecipeType recipe, ERecipeType machine) => PasteMachineFirst(machine, recipe);

    internal static IEnumerable<CodeInstruction> PatchBuildingParameterRecipeChecks(IEnumerable<CodeInstruction> instructions, bool copying = false)
    {
        var machineTypeField = AccessTools.Field(typeof(PrefabDesc), nameof(PrefabDesc.assemblerRecipeType));
        var recipeTypeField = AccessTools.Field(typeof(BuildingParameters), nameof(BuildingParameters.recipeType));
        var machineFirst = AccessTools.Method(typeof(RecipeTypeRuntime), copying ? nameof(CopyMachineFirst) : nameof(PasteMachineFirst));
        var recipeFirst = AccessTools.Method(typeof(RecipeTypeRuntime), copying ? nameof(CopyRecipeFirst) : nameof(PasteRecipeFirst));

        var code = new List<CodeInstruction>(instructions);
        for (var i = 0; i < code.Count - 1; i++)
        {
            if (!code[i].LoadsField(machineTypeField))
            {
                continue;
            }

            var reversed = i + 3 < code.Count && code[i + 2].LoadsField(recipeTypeField);
            var branchIndex = i + (reversed ? 3 : 1);
            var branch = code[branchIndex];
            var isEqual = branch.opcode == OpCodes.Beq || branch.opcode == OpCodes.Beq_S;
            var isNotEqual = branch.opcode == OpCodes.Bne_Un || branch.opcode == OpCodes.Bne_Un_S;
            if (!isEqual && !isNotEqual)
            {
                continue;
            }

            var call = new CodeInstruction(OpCodes.Call, reversed ? machineFirst : recipeFirst);
            if (branch.labels.Count > 0)
            {
                call.labels.AddRange(branch.labels);
                branch.labels.Clear();
            }

            branch.opcode = isEqual ? OpCodes.Brtrue : OpCodes.Brfalse;
            code.Insert(branchIndex, call);
            i = branchIndex + 1;
        }

        return code;
    }

    public static bool CanAssemblerUseRecipe(int assemblerEntityId, int recipeId, PlanetFactory? factory = null)
    {
        if (recipeId == 0) return true;
        var resolvedFactory = factory ?? scopedFactory ?? GameMain.localPlanet?.factory;
        return assemblerEntityId > 0 && CanUseObjectRecipe(resolvedFactory, assemblerEntityId, recipeId);
    }

    private static bool CanUseObjectRecipe(PlanetFactory? factory, int objectId, int recipeId)
    {
        if (objectId > 0 && factory?.entityPool is { } entities && objectId < entities.Length)
        {
            ref var entity = ref entities[objectId];
            return entity.id == objectId && CanMachineUseRecipe(entity.protoId, recipeId);
        }
        if (objectId is < 0 and > int.MinValue && factory?.prebuildPool is { } prebuilds && -objectId < prebuilds.Length)
        {
            ref var prebuild = ref prebuilds[-objectId];
            return prebuild.id == -objectId && CanMachineUseRecipe(prebuild.protoId, recipeId);
        }
        return false;
    }

    public static bool CanAssemblerUseRecipe(int assemblerEntityId, int recipeId, SignData[]? signPool)
    {
        if (recipeId == 0) return true;
        var factory = scopedFactory;
        if (signPool != null && !ReferenceEquals(factory?.entitySignPool, signPool)) factory = ResolveFactoryBySignPool(signPool);
        if (signPool == null) factory ??= GameMain.localPlanet?.factory;
        return factory != null && assemblerEntityId > 0 && CanUseObjectRecipe(factory, assemblerEntityId, recipeId);
    }

    internal static bool CanPasteRecipe(BuildingParameters parameters, int objectId, PlanetFactory? factory) =>
        parameters.type != BuildingType.Assembler || parameters.recipeId == 0 || CanUseObjectRecipe(factory, objectId, parameters.recipeId);

    internal static bool MatchesPicker(RecipeProto recipe, ERecipeType filter) =>
        currentAssemblerEntityId > 0 ? CanCurrentAssemblerUseRecipe(recipe.ID) :
        filter == ERecipeType.None || CanMachineTypeUseRecipeType(filter, recipe.Type);

    public static bool CanCurrentAssemblerUseRecipe(int recipeId)
    {
        return currentAssemblerEntityId <= 0 || CanAssemblerUseRecipe(currentAssemblerEntityId, recipeId, currentAssemblerFactory);
    }

    public static void SetCurrentAssembler(UIAssemblerWindow window)
    {
        currentAssemblerEntityId = 0;
        currentAssemblerFactory = null;
        if (window == null || window.assemblerId <= 0 || window.factory == null || window.factorySystem?.assemblerPool == null ||
            window.assemblerId >= window.factorySystem.assemblerPool.Length)
        {
            return;
        }

        ref var assembler = ref window.factorySystem.assemblerPool[window.assemblerId];
        if (assembler.id != window.assemblerId)
        {
            return;
        }

        currentAssemblerEntityId = assembler.entityId;
        currentAssemblerFactory = window.factory;
    }

    public static void ClearCurrentAssembler()
    {
        currentAssemblerEntityId = 0;
        currentAssemblerFactory = null;
    }

    public static PlanetFactory? PushScopedFactory(PlanetFactory? factory)
    {
        var previous = scopedFactory;
        scopedFactory = factory;
        return previous;
    }

    public static void PopScopedFactory(PlanetFactory? previous)
    {
        scopedFactory = previous;
    }

    internal readonly record struct PasteScope(bool Active, PlanetFactory? Factory, bool Approved);

    internal static PasteScope BeginPaste(PlanetFactory factory, bool approved)
    {
        var previous = new PasteScope(true, PushScopedFactory(factory), approvedRecipe);
        approvedRecipe = approved;
        return previous;
    }

    internal static void EndPaste(PasteScope scope)
    {
        if (!scope.Active) return;
        PopScopedFactory(scope.Factory);
        approvedRecipe = scope.Approved;
    }

    internal static bool AcceptsByRegisteredMatcher(ERecipeType machineType, ERecipeType recipeType)
    {
        if (!ValidValue(machineType) || !ValidValue(recipeType))
        {
            return false;
        }

        var matchers = DspCore.GameEnums.GetRecipeTypeMatchers(machineType);
        if (matchers == null)
        {
            return false;
        }

        for (var i = 0; i < matchers.Length; i++)
        {
            try
            {
                if (matchers[i].Accepts(recipeType))
                {
                    return true;
                }
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.GameEnums", ex);
            }
        }

        return false;
    }

    private static PlanetFactory? ResolveFactoryBySignPool(SignData[]? signPool)
    {
        if (signPool == null)
        {
            return null;
        }

        var localFactory = GameMain.localPlanet?.factory;
        if (localFactory != null && ReferenceEquals(localFactory.entitySignPool, signPool))
        {
            return localFactory;
        }

        var data = GameMain.data;
        if (data?.factories == null)
        {
            return null;
        }

        for (var i = 0; i < data.factoryCount && i < data.factories.Length; i++)
        {
            var factory = data.factories[i];
            if (factory != null && ReferenceEquals(factory.entitySignPool, signPool))
            {
                return factory;
            }
        }

        return null;
    }
}

internal static class RecipeTypeRuntimePatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(AssemblerComponent), nameof(AssemblerComponent.SetRecipe))]
    private static bool SetRecipe(ref AssemblerComponent __instance, int recpId, SignData[] signPool)
    {
        if (recpId == 0)
        {
            return true;
        }

        return RecipeTypeRuntime.CanAssemblerUseRecipe(__instance.entityId, recpId, signPool);
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromFactoryObject))]
    private static IEnumerable<CodeInstruction> CopyObject(IEnumerable<CodeInstruction> instructions) =>
        RecipeTypeRuntime.PatchBuildingParameterRecipeChecks(instructions, copying: true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromBuildPreview))]
    private static IEnumerable<CodeInstruction> CopyPreview(IEnumerable<CodeInstruction> instructions) =>
        RecipeTypeRuntime.PatchBuildingParameterRecipeChecks(instructions, copying: true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    private static IEnumerable<CodeInstruction> Paste(IEnumerable<CodeInstruction> instructions) =>
        RecipeTypeRuntime.PatchBuildingParameterRecipeChecks(instructions);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CanPasteToFactoryObject))]
    private static IEnumerable<CodeInstruction> CanPaste(IEnumerable<CodeInstruction> instructions) =>
        RecipeTypeRuntime.PatchBuildingParameterRecipeChecks(instructions);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    private static IEnumerable<CodeInstruction> ApplyPrebuild(IEnumerable<CodeInstruction> instructions) =>
        RecipeTypeRuntime.PatchBuildingParameterRecipeChecks(instructions);

    private const int BeforeNormal = 600;

    [HarmonyPrefix, HarmonyPriority(BeforeNormal)]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    private static bool BeforePaste(ref BuildingParameters __instance, int objectId, PlanetFactory factory, bool __runOriginal, out RecipeTypeRuntime.PasteScope __state) =>
        GuardPaste(__instance, objectId, factory, __runOriginal, out __state);

    [HarmonyPrefix, HarmonyPriority(BeforeNormal)]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CanPasteToFactoryObject))]
    private static bool BeforeCanPaste(ref BuildingParameters __instance, int objectId, PlanetFactory factory, bool __runOriginal, out RecipeTypeRuntime.PasteScope __state) =>
        GuardPaste(__instance, objectId, factory, __runOriginal, out __state);

    internal static bool GuardPaste(BuildingParameters source, int objectId, PlanetFactory factory, bool runOriginal, out RecipeTypeRuntime.PasteScope state)
    {
        state = default;
        if (!runOriginal || !RecipeTypeRuntime.CanPasteRecipe(source, objectId, factory)) return false;
        state = RecipeTypeRuntime.BeginPaste(factory, source.type == BuildingType.Assembler && source.recipeId != 0);
        return true;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    private static void AfterPaste(RecipeTypeRuntime.PasteScope __state) => RecipeTypeRuntime.EndPaste(__state);

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CanPasteToFactoryObject))]
    private static void AfterCanPaste(RecipeTypeRuntime.PasteScope __state) => RecipeTypeRuntime.EndPaste(__state);

    [HarmonyPrefix, HarmonyPriority(BeforeNormal)]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    internal static bool BeforeApplyPrebuild(PlanetFactory factory, int entityId, int recipeId, bool __runOriginal, out RecipeTypeRuntime.PasteScope __state)
    {
        __state = default;
        if (!__runOriginal || factory?.entityPool is not { } entities || entityId <= 0 || entityId >= entities.Length ||
            entities[entityId].id != entityId) return false;
        var itemId = entities[entityId].protoId;
        bool assembler = itemId is > 0 and < 12000 && LDB.items?.Select(itemId)?.prefabDesc?.isAssembler == true;
        if (assembler && !RecipeTypeRuntime.CanAssemblerUseRecipe(entityId, recipeId, factory)) return false;
        __state = RecipeTypeRuntime.BeginPaste(factory!, assembler && recipeId != 0);
        return true;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    private static void AfterApplyPrebuild(RecipeTypeRuntime.PasteScope __state) => RecipeTypeRuntime.EndPaste(__state);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIAssemblerWindow), "OnSelectRecipeClick")]
    private static void BeforeAssemblerRecipePicker(UIAssemblerWindow __instance)
    {
        RecipeTypeRuntime.SetCurrentAssembler(__instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIAssemblerWindow), "OnRecipePickerReturn")]
    private static void BeforeAssemblerRecipePickerReturn(UIAssemblerWindow __instance, out PlanetFactory? __state)
    {
        __state = RecipeTypeRuntime.PushScopedFactory(__instance?.factory);
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(UIAssemblerWindow), "OnRecipePickerReturn")]
    private static void AfterAssemblerRecipePicker(PlanetFactory? __state)
    {
        RecipeTypeRuntime.PopScopedFactory(__state);
        RecipeTypeRuntime.ClearCurrentAssembler();
    }
}
