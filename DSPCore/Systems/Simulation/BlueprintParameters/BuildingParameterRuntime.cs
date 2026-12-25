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
            // Prebuild copy preserves blocks before callbacks run. Merge updates by id so blocks from
            // unregistered mods or callbacks returning null are not dropped.
            var existing = ReadBlocks(parameters.parameters);
            parameters.parameters = AppendBlocks(parameters.parameters, existing.Count > 0 ? MergeBlocks(existing, blocks) : blocks);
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

        // Vanilla BuildingType.Miner returns without resetting _paramCount; a reused buffer must not prepend stale zeros.
        var length = parameters.type == BuildingType.Miner
            ? 0
            : Math.Min(Math.Max(0, paramCount), rawParameters?.Length ?? 0);
        rawParameters = AppendBlocks(rawParameters, blocks, length);
        paramCount = rawParameters.Length;
    }

    public static bool CanPaste(BuildingParameters parameters, int objectId, PlanetFactory factory, bool requireApproval = false)
    {
        bool approved = !requireApproval;
        var blocks = ReadBlocks(parameters.parameters);
        if (blocks.Count == 0 && HasBlocks(parameters.parameters)) return false;
        foreach (var block in blocks)
        {
            if (!DspCore.Blueprints.TryGet(block.BlockId, out var descriptor))
            {
                continue;
            }

            if (descriptor.CanPaste == null)
            {
                if (requireApproval) return false;
                continue;
            }

            try
            {
                if (!descriptor.CanPaste(factory, objectId, block)) return false;
                approved = true;
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
                return false;
            }
        }

        return approved;
    }

    internal static bool TryGetTarget(PlanetFactory? factory, int objectId, out int itemId)
    {
        itemId = 0;
        if (objectId < 0)
        {
            if (objectId == int.MinValue) return false;
            var pool = factory?.prebuildPool;
            int index = -objectId;
            if (pool == null || (uint)index >= (uint)pool.Length || pool[index].id != index) return false;
            itemId = pool[index].protoId;
            return true;
        }
        if (!IsValidEntity(factory, objectId, requirePrefab: false)) return false;
        itemId = factory!.entityPool[objectId].protoId;
        return true;
    }

    internal static bool ApprovalStillValid(BuildingParameterDescriptor[] registrations, PlanetFactory factory, int objectId, int itemId) =>
        ReferenceEquals(registrations, DspCore.Blueprints.GetSnapshot()) &&
        TryGetTarget(factory, objectId, out var currentItem) && currentItem == itemId;

    public static void Paste(BuildingParameters parameters, int objectId, PlanetFactory factory, BuildingParameterDescriptor[]? validated = null, int targetItem = 0)
    {
        if (objectId <= 0) return;
        foreach (var block in ReadBlocks(parameters.parameters))
        {
            if (!DspCore.Blueprints.TryGet(block.BlockId, out var descriptor))
            {
                continue;
            }

            try
            {
                // A preceding callback may replace a handler or remove the target.
                if (validated != null && !ApprovalStillValid(validated, factory, objectId, targetItem)) return;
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
        if (!IsValidEntity(factory, entityId, requirePrefab: true)) return;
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

    internal static bool IsValidEntity(PlanetFactory? factory, int entityId, bool requirePrefab)
    {
        if (factory == null || entityId <= 0) return false;
        var pool = factory.entityPool;
        if (pool == null || entityId >= pool.Length) return false;
        var entity = pool[entityId];
        if (entity.id != entityId) return false;
        if (!requirePrefab) return true;
        return LDB.items.Select(entity.protoId)?.prefabDesc != null;
    }

    internal static int[]? DetachBlocks(ref int[] source)
    {
        if (source == null) return null;
        var start = PayloadStart(source, source.Length);
        if (start == source.Length) return null;
        var original = source;
        if (start == 0)
        {
            // Preserve the null-array branch used by vanilla BattleBase and Marker defaults.
            source = null!;
            return original;
        }
        source = new int[start];
        Array.Copy(original, source, start);
        return original;
    }

    private static List<BuildingParameterBlock> MergeBlocks(IReadOnlyList<BuildingParameterBlock> existing, IReadOnlyList<BuildingParameterBlock> updates)
    {
        var merged = new List<BuildingParameterBlock>(existing.Count + updates.Count);
        for (var i = 0; i < existing.Count; i++) merged.Add(existing[i]);
        for (var i = 0; i < updates.Count; i++)
        {
            var update = updates[i];
            var replaced = false;
            for (var j = 0; j < merged.Count; j++)
            {
                if (DspCore.Blueprints.Keys.Resolve(merged[j].BlockId) != update.BlockId) continue;
                merged[j] = update;
                replaced = true;
                break;
            }
            if (!replaced) merged.Add(update);
        }
        return merged;
    }

    private static int PayloadStart(int[] source, int length)
    {
        if (length < 5 || source[length - 1] != MagicEnd) return length;
        var size = source[length - 2];
        if (size < 3 || size > length - 2) return length;
        var start = length - 2 - size;
        return source[start] == MagicStart ? start : length;
    }

    internal static bool HasBlocks(int[]? source) => source != null && PayloadStart(source, source.Length) != source.Length;

    internal static bool NeedsSlice(int[] buffer, int count) => (uint)count < (uint)buffer.Length &&
        (PayloadStart(buffer, count) != count || HasBlocks(buffer));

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
    internal sealed record PrebuildParameterState(PlanetFactory Factory, int EntityId, int PrebuildId, int[] OriginalParameters, int OriginalParamCount, int[] TaggedParameters, int[]? DetachedParameters, PrebuildParameterState? Previous)
    {
        public bool ApplyPending { get; set; } = true;
        public bool ReadyForComponents { get; set; }
    }

    [ThreadStatic]
    private static PrebuildParameterState? activePrebuildState;

    // FromParamsArray has no count argument. Restrict the prebuild buffer at its caller.
    internal sealed record CopyState(int Index, int[] Buffer, int[] Slice);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromFactoryObject))]
    internal static bool BeforeCopy(int objectId, PlanetFactory factory, out CopyState? __state, bool __runOriginal = true)
    {
        __state = null;
        if (!__runOriginal) return false;
        if (objectId >= 0) return true;
        if (!BuildingParameterRuntime.TryGetTarget(factory, objectId, out _)) return false;
        ref var prebuild = ref factory.prebuildPool[-objectId];
        if (prebuild.parameters == null) return prebuild.paramCount == 0;
        if ((uint)prebuild.paramCount > (uint)prebuild.parameters.Length) return false;
        if (!BuildingParameterRuntime.NeedsSlice(prebuild.parameters, prebuild.paramCount)) return true;
        var slice = prebuild.parameters;
        Array.Resize(ref slice, prebuild.paramCount);
        __state = new CopyState(-objectId, prebuild.parameters, slice);
        prebuild.parameters = slice;
        return true;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromFactoryObject))]
    internal static void RestoreCopy(PlanetFactory factory, CopyState? __state)
    {
        if (__state == null || factory.prebuildPool == null || __state.Index >= factory.prebuildPool.Length) return;
        ref var prebuild = ref factory.prebuildPool[__state.Index];
        if (prebuild.id == __state.Index && ReferenceEquals(prebuild.parameters, __state.Slice))
            prebuild.parameters = __state.Buffer;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromFactoryObject))]
    private static void CopyFromFactoryObject(ref BuildingParameters __instance, bool __result, int objectId, PlanetFactory factory, CopyState? __state, bool __runOriginal)
    {
        RestoreCopy(factory, __state);
        if (__runOriginal && __result)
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
    internal static void CanPasteToFactoryObject(BuildingParameters __instance, ref bool __result, int objectId, PlanetFactory factory,
        bool __runOriginal = true)
    {
        if (!__runOriginal || !BuildingParameterRuntime.HasBlocks(__instance.parameters)) return;
        __result = Approve(__instance, objectId, factory, __result, out _);
    }

    internal sealed record PasteState(int[] Original, BuildingParameterDescriptor[] Registrations, int TargetItem, bool AllowFallback);

    private static bool Approve(BuildingParameters source, int objectId, PlanetFactory factory, bool vanillaAccepted, out PasteState? state)
    {
        state = null;
        if (!BuildingParameterRuntime.TryGetTarget(factory, objectId, out var item)) return false;
        bool receiver = MegaStructureSync.CanPasteTagged(source.parameters, factory, objectId);
        bool other = objectId > 0 && source.type == BuildingType.Other && source.itemId > 0 && item == source.itemId;
        if (!receiver && !other && (!vanillaAccepted || objectId > 0 && source.type == BuildingType.Other)) return false;
        var registrations = DspCore.Blueprints.GetSnapshot();
        if (!BuildingParameterRuntime.CanPaste(source, objectId, factory, other && !receiver) ||
            !BuildingParameterRuntime.ApprovalStillValid(registrations, factory, objectId, item)) return false;
        state = new PasteState(source.parameters, registrations, item, receiver || other);
        return true;
    }

    private static bool HasOtherSettings(BuildingParameters source)
    {
        if (source.type != BuildingType.Other || source.itemId <= 0) return false;
        foreach (var block in BuildingParameterRuntime.ReadBlocks(source.parameters))
            if (DspCore.Blueprints.TryGet(block.BlockId, out var descriptor) && descriptor.CanPaste != null) return true;
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopiedTipText))]
    internal static void CopiedTipText(BuildingParameters __instance, ref string? __result)
    {
        if (string.IsNullOrEmpty(__result) && HasOtherSettings(__instance)) __result = "设置已复制".Translate();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PastedTipText))]
    internal static void PastedTipText(BuildingParameters __instance, ref string? __result)
    {
        if (string.IsNullOrEmpty(__result) && HasOtherSettings(__instance)) __result = "设置已粘贴".Translate();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    internal static bool BeforePaste(ref BuildingParameters __instance, int objectId, PlanetFactory factory, out PasteState? __state,
        bool __runOriginal = true)
    {
        __state = null;
        if (!__runOriginal) return false;
        if (!BuildingParameterRuntime.HasBlocks(__instance.parameters)) return true;
        // Validate before vanilla can transfer items or write into a prebuild. Negative IDs serialize the complete array.
        if (!Approve(__instance, objectId, factory, true, out __state)) return false;
        if (objectId > 0) BuildingParameterRuntime.DetachBlocks(ref __instance.parameters);
        return true;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    private static void RestoreAfterPasteFailure(ref BuildingParameters __instance, PasteState? __state, Exception? __exception)
    {
        RestoreAfterFailure(ref __instance, __state?.Original, __exception);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
    internal static void PasteToFactoryObject(ref BuildingParameters __instance, ref bool __result, int objectId, PlanetFactory factory,
        PasteState? __state, bool __runOriginal = true)
    {
        if (__state == null) return;
        __instance.parameters = __state.Original;
        if (!__runOriginal || objectId <= 0 || (!__result && !__state.AllowFallback)) return;
        __result = BuildingParameterRuntime.ApprovalStillValid(__state.Registrations, factory, objectId, __state.TargetItem);
        if (__result) BuildingParameterRuntime.Paste(__instance, objectId, factory, __state.Registrations, __state.TargetItem);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.SimpleParamFromParamsArray))]
    private static void BeforeSimpleParams(ref int[] _parameters)
    {
        BuildingParameterRuntime.DetachBlocks(ref _parameters);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    internal static void BeforeApplyPrebuild(PlanetFactory factory, int entityId, ref int[] parameters, out int[]? __state, bool __runOriginal = true)
    {
        if (!__runOriginal) { __state = null; return; }
        var active = activePrebuildState;
        // 原版会把多槽分拣器参数改写为一个时长值。保留改写结果，扩展块只交给后置回调。
        if (active != null && active.ApplyPending && ReferenceEquals(factory, active.Factory) && entityId == active.EntityId &&
            ReferenceEquals(parameters, factory.prebuildPool[active.PrebuildId].parameters))
        {
            active.ApplyPending = false;
            __state = active.TaggedParameters;
            return;
        }
        __state = BuildingParameterRuntime.DetachBlocks(ref parameters);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
    internal static void ApplyPrebuildParametersToEntity(int entityId, int[]? __state, PlanetFactory factory, bool __runOriginal = true)
    {
        if (!__runOriginal || entityId <= 0 || __state == null) return;
        var active = activePrebuildState;
        if (active != null && entityId == active.EntityId && ReferenceEquals(factory, active.Factory) && ReferenceEquals(__state, active.TaggedParameters))
        {
            RestorePrebuild(factory, active);
            // 原版在创建逻辑组件的中途应用参数，模组组件要等外层建造完成才可用。
            active.ReadyForComponents = true;
            return;
        }
        BuildingParameterRuntime.ApplyPrebuild(entityId, __state, factory);
    }

    internal static int[]? TakePrebuildParameters(PlanetFactory factory, int entityId, int prebuildId)
    {
        var active = activePrebuildState;
        if (active == null || !active.ReadyForComponents || active.EntityId != entityId ||
            active.PrebuildId != prebuildId || !ReferenceEquals(active.Factory, factory)) return null;
        active.ReadyForComponents = false;
        return active.TaggedParameters;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.CreateEntityLogicComponents))]
    internal static void BeforeCreateEntityLogicComponents(PlanetFactory __instance, int entityId, int prebuildId, out PrebuildParameterState? __state, bool __runOriginal = true)
    {
        __state = null;
        if (!__runOriginal || prebuildId <= 0 || __instance?.prebuildPool == null || prebuildId >= __instance.prebuildPool.Length) return;
        ref var prebuild = ref __instance.prebuildPool[prebuildId];
        if (prebuild.id != prebuildId || prebuild.parameters == null) return;
        var original = prebuild.parameters;
        var originalParamCount = prebuild.paramCount;
        if ((uint)originalParamCount > (uint)original.Length) return;
        var tagged = original;
        if (originalParamCount < original.Length)
        {
            if (!BuildingParameterRuntime.NeedsSlice(original, originalParamCount)) return;
            Array.Resize(ref tagged, originalParamCount);
        }
        var detached = tagged;
        if (BuildingParameterRuntime.DetachBlocks(ref detached) == null && ReferenceEquals(original, tagged)) return;
        __state = new PrebuildParameterState(__instance, entityId, prebuildId, original, originalParamCount, tagged, detached, activePrebuildState);
        activePrebuildState = __state;
        prebuild.parameters = detached;
        prebuild.paramCount = Math.Min(Math.Max(0, originalParamCount), detached?.Length ?? 0);
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.CreateEntityLogicComponents))]
    internal static void RestoreCreateEntityLogicComponents(PlanetFactory __instance, PrebuildParameterState? __state)
    {
        if (__state == null) return;
        activePrebuildState = __state.Previous;
        RestorePrebuild(__instance, __state);
    }

    internal static void RestorePrebuild(PlanetFactory? factory, PrebuildParameterState state)
    {
        if (factory?.prebuildPool == null || state.PrebuildId >= factory.prebuildPool.Length) return;
        ref var prebuild = ref factory.prebuildPool[state.PrebuildId];
        if (prebuild.id != state.PrebuildId || !ReferenceEquals(prebuild.parameters, state.DetachedParameters)) return;
        prebuild.parameters = state.OriginalParameters;
        prebuild.paramCount = state.OriginalParamCount;
    }
}
