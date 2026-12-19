using System;
using System.Collections.Generic;
using HarmonyLib;

namespace DSPCore;

internal static class BuildingParameterRuntime
{
    private const int MagicStart = 0x44535043;
    private const int MagicEnd = 0x43505344;
    private const int FormatVersion = 1;

    public static void AddCopiedBlocks(ref BuildingParameters parameters, int objectId, PlanetFactory factory)
    {
        var descriptors = DspCore.Blueprints.GetSnapshot();
        if (descriptors.Length == 0)
        {
            return;
        }

        List<BuildingParameterBlock>? blocks = null;
        for (var i = 0; i < descriptors.Length; i++)
        {
            var descriptor = descriptors[i];
            try
            {
                var block = descriptor.Copy(factory, objectId);
                if (block != null)
                {
                    if (block.BlockId?.Trim() != descriptor.BlockId)
                        throw new InvalidOperationException($"Copied block must use the registered id '{descriptor.BlockId}'.");
                    blocks ??= new List<BuildingParameterBlock>(2);
                    blocks.Add(block.BlockId == descriptor.BlockId ? block : block with { BlockId = descriptor.BlockId });
                }
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            }
        }

        if (blocks != null && blocks.Count > 0)
        {
            // A belt without a signal has no vanilla array. Its tips and previews still read slots 0 and 1.
            if (parameters.type == BuildingType.Belt && (parameters.parameters == null || parameters.parameters.Length < 2))
                Array.Resize(ref parameters.parameters, 2);
            parameters.parameters = AppendBlocks(parameters.parameters, blocks);
        }
    }

    public static void PreserveBlocksFromParamsArray(ref BuildingParameters parameters, int[] rawParameters)
    {
        var blocks = ReadBlocks(rawParameters);
        if (blocks.Count > 0)
        {
            parameters.parameters = AppendBlocks(parameters.parameters, blocks);
        }
    }

    public static void AppendBlocksToParamsArray(BuildingParameters parameters, ref int[] rawParameters, ref int paramCount)
    {
        var blocks = ReadBlocks(parameters.parameters);
        if (blocks.Count == 0)
        {
            return;
        }

        var length = Math.Min(Math.Max(0, paramCount), rawParameters?.Length ?? 0);
        rawParameters = AppendBlocks(rawParameters, blocks, length);
        paramCount = rawParameters.Length;
    }

    public static bool CanPaste(BuildingParameters parameters, int objectId, PlanetFactory factory)
    {
        foreach (var block in ReadBlocks(parameters.parameters))
        {
            if (!DspCore.Blueprints.TryGet(block.BlockId, out var descriptor))
            {
                continue;
            }

            try
            {
                if (descriptor.CanPaste != null && !descriptor.CanPaste(factory, objectId, block))
                {
                    return false;
                }
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
                return false;
            }
        }

        return true;
    }

    public static void Paste(BuildingParameters parameters, int objectId, PlanetFactory factory)
    {
        foreach (var block in ReadBlocks(parameters.parameters))
        {
            if (!DspCore.Blueprints.TryGet(block.BlockId, out var descriptor))
            {
                continue;
            }

            try
            {
                descriptor.Paste(factory, objectId, block);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            }
        }
    }

    public static void ApplyPrebuild(int entityId, int[] parameters, PlanetFactory factory)
    {
        foreach (var block in ReadBlocks(parameters))
        {
            if (!DspCore.Blueprints.TryGet(block.BlockId, out var descriptor) || descriptor.ApplyPrebuild == null)
            {
                continue;
            }

            try
            {
                descriptor.ApplyPrebuild(factory, entityId, block);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            }
        }
    }

    internal static int[]? DetachBlocks(ref int[] source)
    {
        if (source == null) return null;
        var start = PayloadStart(source, source.Length);
        if (start == source.Length) return null;
        var original = source;
        source = new int[start];
        Array.Copy(original, source, start);
        return original;
    }

    private static int PayloadStart(int[] source, int length)
    {
        if (length < 5 || source[length - 1] != MagicEnd) return length;
        var size = source[length - 2];
        if (size < 3 || size > length - 2) return length;
        var start = length - 2 - size;
        return source[start] == MagicStart ? start : length;
    }

    internal static IReadOnlyList<BuildingParameterBlock> ReadBlocks(int[]? source)
    {
        if (source == null) return Array.Empty<BuildingParameterBlock>();
        var start = PayloadStart(source, source.Length);
        if (start == source.Length) return Array.Empty<BuildingParameterBlock>();
        var end = source.Length - 2;

        var index = start + 1;
        var version = source[index++];
        if (version > FormatVersion)
        {
            DspCore.Logger?.LogWarning($"DSPCore blueprint parameter format {version} is newer than runtime format {FormatVersion}.");
        }

        var count = source[index++];
        if (count < 0 || count > (end - index) / 2) return Array.Empty<BuildingParameterBlock>();
        var blocks = new List<BuildingParameterBlock>(count);
        for (var i = 0; i < count; i++)
        {
            if (end - index < 2) return Array.Empty<BuildingParameterBlock>();
            var idLength = source[index++];
            if (idLength < 0 || idLength > end - index - 1) return Array.Empty<BuildingParameterBlock>();

            var chars = new char[idLength];
            for (var c = 0; c < idLength; c++)
            {
                chars[c] = (char)source[index++];
            }

            var dataLength = source[index++];
            if (dataLength < 0 || dataLength > end - index) return Array.Empty<BuildingParameterBlock>();

            var data = new int[dataLength];
            Array.Copy(source, index, data, 0, dataLength);
            index += dataLength;
            blocks.Add(new BuildingParameterBlock(new string(chars), data));
        }

        return index == end ? blocks : Array.Empty<BuildingParameterBlock>();
    }

    internal static int[] AppendBlocks(int[]? source, IReadOnlyList<BuildingParameterBlock> blocks, int? validLength = null)
    {
        source ??= Array.Empty<int>();
        var baseLength = PayloadStart(source, validLength ?? source.Length);
        // BlueprintBuilding.Export writes the total array length as a signed Int16.
        long totalLength = baseLength + 5L;
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            totalLength += 2L + block.BlockId.Length + (block.Data?.Length ?? 0);
        }

        if (totalLength > short.MaxValue)
        {
            DspCore.Logger?.LogWarning($"Blueprint needs {totalLength} parameters (limit {short.MaxValue}). Skipping DSPCore blocks.");
            if (baseLength == source.Length) return source;
            var vanilla = new int[baseLength];
            Array.Copy(source, vanilla, baseLength);
            return vanilla;
        }

        var values = new int[(int)totalLength];
        Array.Copy(source, values, baseLength);
        var cursor = baseLength;
        values[cursor++] = MagicStart;
        values[cursor++] = FormatVersion;
        values[cursor++] = blocks.Count;
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            var blockId = block.BlockId;
            values[cursor++] = blockId.Length;
            for (var c = 0; c < blockId.Length; c++)
            {
                values[cursor++] = blockId[c];
            }

            var data = block.Data;
            var dataLength = data?.Length ?? 0;
            values[cursor++] = dataLength;
            if (data != null && dataLength > 0)
            {
                Array.Copy(data, 0, values, cursor, dataLength);
                cursor += dataLength;
            }
        }

        values[cursor] = cursor - baseLength;
        values[cursor + 1] = MagicEnd;
        return values;
    }
}

internal static class BuildingParameterRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromFactoryObject))]
    private static void CopyFromFactoryObject(ref BuildingParameters __instance, bool __result, int objectId, PlanetFactory factory)
    {
        if (__result)
        {
            BuildingParameterRuntime.AddCopiedBlocks(ref __instance, objectId, factory);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.FromParamsArray))]
    internal static void BeforeFromParamsArray(ref int[] _parameters, out int[]? __state)
    {
        __state = BuildingParameterRuntime.DetachBlocks(ref _parameters);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.FromParamsArray))]
    internal static void FromParamsArray(ref BuildingParameters __instance, int[]? __state)
    {
        if (__state != null) BuildingParameterRuntime.PreserveBlocksFromParamsArray(ref __instance, __state);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ToParamsArray))]
    internal static void BeforeToParamsArray(ref BuildingParameters __instance, out int[]? __state)
    {
        // Vanilla copies parameters.Length entries into fixed-size buffers for some building types.
        __state = BuildingParameterRuntime.DetachBlocks(ref __instance.parameters);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ToParamsArray))]
    internal static void ToParamsArray(ref BuildingParameters __instance, ref int[] _parameters, ref int _paramCount, int[]? __state)
    {
        if (__state == null) return;
        __instance.parameters = __state;
        BuildingParameterRuntime.AppendBlocksToParamsArray(__instance, ref _parameters, ref _paramCount);
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ToParamsArray))]
    internal static void RestoreAfterFailure(ref BuildingParameters __instance, int[]? __state, Exception? __exception)
    {
        if (__exception != null && __state != null) __instance.parameters = __state;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CanPasteToFactoryObject))]
    internal static void CanPasteToFactoryObject(BuildingParameters __instance, ref bool __result, int objectId, PlanetFactory factory)
    {
        if (objectId <= 0) return;
        if (__result || MegaStructureSync.CanPasteTagged(__instance.parameters, factory, objectId))
        {
            __result = BuildingParameterRuntime.CanPaste(__instance, objectId, factory);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    internal static void BeforePaste(ref BuildingParameters __instance, int objectId, out int[]? __state)
    {
        // Negative IDs serialize through ToParamsArray, which needs the original blocks.
        __state = objectId > 0 ? BuildingParameterRuntime.DetachBlocks(ref __instance.parameters) : null;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    private static void RestoreAfterPasteFailure(ref BuildingParameters __instance, int[]? __state, Exception? __exception)
    {
        RestoreAfterFailure(ref __instance, __state, __exception);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    internal static void PasteToFactoryObject(ref BuildingParameters __instance, ref bool __result, int objectId, PlanetFactory factory, int[]? __state)
    {
        if (__state != null) __instance.parameters = __state;
        if (objectId <= 0) return;
        // Vanilla only accepts the prefab's product. A validated tagged receiver may select a different one.
        if (!__result && MegaStructureSync.CanPasteTagged(__instance.parameters, factory, objectId))
            __result = BuildingParameterRuntime.CanPaste(__instance, objectId, factory);
        if (__result)
        {
            BuildingParameterRuntime.Paste(__instance, objectId, factory);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.SimpleParamFromParamsArray))]
    private static void BeforeSimpleParams(ref int[] _parameters)
    {
        BuildingParameterRuntime.DetachBlocks(ref _parameters);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    internal static void BeforeApplyPrebuild(ref int[] parameters, out int[]? __state)
    {
        __state = BuildingParameterRuntime.DetachBlocks(ref parameters);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    internal static void ApplyPrebuildParametersToEntity(int entityId, int[]? __state, PlanetFactory factory)
    {
        if (entityId > 0 && __state != null) BuildingParameterRuntime.ApplyPrebuild(entityId, __state, factory);
    }
}
