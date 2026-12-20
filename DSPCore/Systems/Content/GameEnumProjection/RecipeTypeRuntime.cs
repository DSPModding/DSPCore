using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class RecipeTypeRuntime
{
    private static readonly Dictionary<int, List<RecipeTypeDescriptor>> RecipeToTypes = new();
    private static int currentAssemblerEntityId;
    private static PlanetFactory? currentAssemblerFactory;
    [ThreadStatic]
    private static PlanetFactory? scopedFactory;

    public static void Apply()
    {
        RecipeToTypes.Clear();
        foreach (var descriptor in DspCore.GameEnums.GetRecipeTypes())
        {
            DspCore.GameEnums.GetOrAssignRecipeTypeRuntimeId(descriptor.Id);
            if (descriptor.RecipeIds == null)
            {
                continue;
            }

            var recipeType = (ERecipeType)(descriptor.CustomEnumValue ?? GameEnums.CustomRecipeTypeValue);
            foreach (var recipeId in descriptor.RecipeIds)
            {
                var recipe = LDB.recipes.Select(recipeId);
                if (recipe == null)
                {
                    DspCore.Logger?.LogWarning($"Recipe type {descriptor.Id} references missing recipe {recipeId}.");
                    continue;
                }

                RecipeProjectionRuntime.RecordBaseRecipeType(recipe, recipe.Type);
                recipe.Type = recipeType;
                if (!RecipeToTypes.TryGetValue(recipeId, out var descriptors))
                {
                    descriptors = new List<RecipeTypeDescriptor>();
                    RecipeToTypes[recipeId] = descriptors;
                }

                descriptors.Add(descriptor);
            }
        }
    }

    public static bool CanMachineTypeUseRecipeType(ERecipeType machineType, ERecipeType recipeType)
    {
        if (machineType == recipeType)
        {
            return true;
        }

        return AcceptsByRegisteredMatcher(machineType, recipeType);
    }

    internal static bool CanRecipeBeUsedByMachineType(ERecipeType recipeType, ERecipeType machineType)
    {
        return CanMachineTypeUseRecipeType(machineType, recipeType);
    }

    internal static IEnumerable<CodeInstruction> PatchBuildingParameterRecipeChecks(IEnumerable<CodeInstruction> instructions)
    {
        var machineTypeField = AccessTools.Field(typeof(PrefabDesc), nameof(PrefabDesc.assemblerRecipeType));
        var recipeTypeField = AccessTools.Field(typeof(BuildingParameters), nameof(BuildingParameters.recipeType));
        var machineFirst = AccessTools.Method(typeof(RecipeTypeRuntime), nameof(CanMachineTypeUseRecipeType));
        var recipeFirst = AccessTools.Method(typeof(RecipeTypeRuntime), nameof(CanRecipeBeUsedByMachineType));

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
        if (!RecipeToTypes.TryGetValue(recipeId, out var descriptors) || descriptors.Count == 0)
        {
            return true;
        }

        var resolvedFactory = factory ?? scopedFactory ?? GameMain.localPlanet?.factory;
        if (resolvedFactory?.entityPool == null || assemblerEntityId <= 0 || assemblerEntityId >= resolvedFactory.entityPool.Length)
        {
            return true;
        }

        var protoId = resolvedFactory.entityPool[assemblerEntityId].protoId;
        var machineProto = LDB.items?.Select(protoId);
        var machineType = machineProto?.prefabDesc?.assemblerRecipeType ?? ERecipeType.None;
        var recipeType = LDB.recipes?.Select(recipeId)?.Type
            ?? (ERecipeType)(descriptors[descriptors.Count - 1].CustomEnumValue ?? GameEnums.CustomRecipeTypeValue);
        bool unrestricted = false;
        for (var i = 0; i < descriptors.Count; i++)
        {
            var descriptor = descriptors[i];
            if (descriptor.AssemblerItemIds == null || descriptor.AssemblerItemIds.Count == 0)
            {
                unrestricted = true;
                continue;
            }

            if (descriptor.AssemblerItemIds.Contains(protoId))
            {
                return true;
            }
        }

        return (unrestricted && (recipeType == (ERecipeType)GameEnums.CustomRecipeTypeValue || machineType == recipeType))
            || AcceptsByRegisteredMatcher(machineType, recipeType);
    }

    public static bool CanAssemblerUseRecipe(int assemblerEntityId, int recipeId, SignData[]? signPool)
    {
        var factory = scopedFactory ?? ResolveFactoryBySignPool(signPool) ?? GameMain.localPlanet?.factory;
        return CanAssemblerUseRecipe(assemblerEntityId, recipeId, factory);
    }

    internal static bool CanPasteRecipe(BuildingParameters parameters, int objectId, PlanetFactory? factory)
    {
        if (objectId <= 0 || parameters.recipeId <= 0 || parameters.type != BuildingType.Assembler)
        {
            return true;
        }

        return CanAssemblerUseRecipe(objectId, parameters.recipeId, factory);
    }

    public static bool TryGetRecipeType(int recipeId, out RecipeTypeDescriptor descriptor)
    {
        if (RecipeToTypes.TryGetValue(recipeId, out var descriptors) && descriptors.Count > 0)
        {
            descriptor = descriptors[descriptors.Count - 1];
            return true;
        }

        descriptor = null!;
        return false;
    }

    public static bool CanCurrentAssemblerUseRecipe(int recipeId)
    {
        return currentAssemblerEntityId <= 0 || CanAssemblerUseRecipe(currentAssemblerEntityId, recipeId, currentAssemblerFactory);
    }

    public static void SetCurrentAssembler(UIAssemblerWindow window)
    {
        currentAssemblerEntityId = 0;
        currentAssemblerFactory = null;
        if (window == null || window.assemblerId == 0 || window.factory == null || window.factorySystem == null)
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

    internal static bool AcceptsByRegisteredMatcher(ERecipeType machineType, ERecipeType recipeType)
    {
        if (machineType == ERecipeType.None)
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

        for (var i = 0; i < data.factoryCount; i++)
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
        if (recpId <= 0)
        {
            return true;
        }

        return RecipeTypeRuntime.CanAssemblerUseRecipe(__instance.entityId, recpId, signPool);
    }

    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromFactoryObject))]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromBuildPreview))]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CanPasteToFactoryObject))]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> MatchAssemblerRecipes(IEnumerable<CodeInstruction> instructions)
    {
        return RecipeTypeRuntime.PatchBuildingParameterRecipeChecks(instructions);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    internal static bool BeforePasteToFactoryObjectRecipe(ref BuildingParameters __instance, int objectId, PlanetFactory factory)
    {
        return RecipeTypeRuntime.CanPasteRecipe(__instance, objectId, factory);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CanPasteToFactoryObject))]
    internal static bool BeforeCanPasteToFactoryObjectRecipe(ref BuildingParameters __instance, int objectId, PlanetFactory factory)
    {
        return RecipeTypeRuntime.CanPasteRecipe(__instance, objectId, factory);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    private static void BeforePasteToFactoryObject(PlanetFactory factory, out PlanetFactory? __state)
    {
        __state = RecipeTypeRuntime.PushScopedFactory(factory);
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    private static void AfterPasteToFactoryObject(PlanetFactory? __state)
    {
        RecipeTypeRuntime.PopScopedFactory(__state);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    private static void BeforeApplyPrebuildParametersToEntity(PlanetFactory factory, out PlanetFactory? __state)
    {
        __state = RecipeTypeRuntime.PushScopedFactory(factory);
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    private static void AfterApplyPrebuildParametersToEntity(PlanetFactory? __state)
    {
        RecipeTypeRuntime.PopScopedFactory(__state);
    }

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
