using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 超过 6 种原料的配方槽位运行时补丁：仅在 requires.Length 大于 6 或 needs.Length 大于 6 时介入，
/// 对 ≤6 种原料的原版配方保持零分配和原版快速路径。
/// Runtime patches for recipes with more than 6 ingredients; stays on the vanilla zero-allocation fast path whenever 6 or fewer ingredients are used.
/// </summary>
internal static class RecipeSlotRuntimePatches
{
    private const uint AssemblerTargetTag = (uint)EFactoryIOTargetType.Assembler;
    private const uint LabTargetTag = (uint)EFactoryIOTargetType.Lab;

    private static readonly AccessTools.FieldRef<CargoPath, int> CargoPathBufferLength =
        AccessTools.FieldRefAccess<CargoPath, int>("bufferLength");

    private static readonly AccessTools.FieldRef<CargoPath, int> CargoPathUpdateLen =
        AccessTools.FieldRefAccess<CargoPath, int>("updateLen");

    private static readonly AccessTools.FieldRef<UILabWindow, FactorySystem?> LabWindowFactorySystem =
        AccessTools.FieldRefAccess<UILabWindow, FactorySystem?>("factorySystem");

    private static readonly MethodInfo HasNeedFromSlot5Method =
        AccessTools.Method(typeof(RecipeSlotRuntime), nameof(RecipeSlotRuntime.HasNeedFromSlot5));

    private static readonly MethodInfo? TechNodeOnOtherIconClickMethod =
        AccessTools.Method(typeof(UITechNode), "OnOtherIconClick", new[] { typeof(int) });

    private static readonly MethodInfo? LabWindowOnItemButtonClickMethod =
        AccessTools.Method(typeof(UILabWindow), "OnItemButtonClick", new[] { typeof(int) });

    internal static int PatchedInserterNeedCheckCount;
    private static int updateSites;
    private static int bidirectionalSites;
    private static int noAnimSites;

    // ──────────────────── 1. AssemblerComponent & LabComponent needs 扩容与广播 ────────────────────

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AssemblerComponent), nameof(AssemblerComponent.SetRecipe))]
    private static void AssemblerSetRecipePostfix(ref AssemblerComponent __instance)
    {
        var requires = __instance.recipeExecuteData?.requires;
        if (requires != null && requires.Length > RecipeSlotRuntime.VanillaNeedSlots)
        {
            RecipeSlotRuntime.EnsureNeedsLength(ref __instance.needs, requires.Length);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AssemblerComponent), nameof(AssemblerComponent.Import))]
    private static void AssemblerImportPostfix(ref AssemblerComponent __instance)
    {
        var requires = __instance.recipeExecuteData?.requires;
        if (requires != null)
        {
            RecipeSlotRuntime.RestoreNeedsLength(ref __instance.needs, requires.Length);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(AssemblerComponent), nameof(AssemblerComponent.UpdateNeeds))]
    private static bool AssemblerUpdateNeedsPrefix(ref AssemblerComponent __instance)
    {
        var data = __instance.recipeExecuteData;
        var requires = data?.requires;
        if (requires == null || requires.Length <= RecipeSlotRuntime.VanillaNeedSlots)
        {
            return true;
        }

        var requireCounts = data!.requireCounts;
        var served = __instance.served;
        if (requireCounts == null || served == null) return true;

        RecipeSlotRuntime.EnsureNeedsLength(ref __instance.needs, requires.Length);
        RecipeSlotRuntime.FillAssemblerNeeds(requires, requireCounts, served, __instance.needs!, __instance.speedOverride, data.timeSpend);
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.SetFunction))]
    private static void LabSetFunctionPostfix(ref LabComponent __instance)
    {
        if (__instance.researchMode) return;
        var requires = __instance.recipeExecuteData?.requires;
        if (requires != null && requires.Length > RecipeSlotRuntime.VanillaNeedSlots)
        {
            RecipeSlotRuntime.EnsureNeedsLength(ref __instance.needs, requires.Length);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.Import))]
    private static void LabImportPostfix(ref LabComponent __instance)
    {
        if (__instance.researchMode) return;
        var requires = __instance.recipeExecuteData?.requires;
        if (requires != null)
        {
            RecipeSlotRuntime.RestoreNeedsLength(ref __instance.needs, requires.Length);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.UpdateNeedsAssemble))]
    private static bool LabUpdateNeedsAssemblePrefix(ref LabComponent __instance)
    {
        var data = __instance.recipeExecuteData;
        var requires = data?.requires;
        var served = __instance.served;
        if (requires == null || served == null || data!.requireCounts == null) return true;

        RecipeSlotRuntime.EnsureNeedsLength(ref __instance.needs, requires.Length);
        return !RecipeSlotRuntime.FillLabAssembleNeeds(requires, data.requireCounts, served, __instance.needs!,
            __instance.speedOverride, data.timeSpend, __instance.nextLabId > 0);
    }

    // ──────────────────── 2. 分拣器抓取匹配（传送带 / 箱子 / 物流站 / 机器直连） ────────────────────

    [HarmonyPrefix]
    [HarmonyPatch(typeof(CargoPath), nameof(CargoPath.TryPickItem),
        new[] { typeof(int), typeof(int), typeof(int), typeof(int[]), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out })]
    private static bool CargoPathTryPickItemPrefix(
        CargoPath __instance,
        int index,
        int length,
        int filter,
        int[]? needs,
        out byte stack,
        out byte inc,
        ref int __result)
    {
        stack = 1;
        inc = 0;
        if (needs == null || needs.Length <= RecipeSlotRuntime.VanillaNeedSlots) return true;

        var buffer = __instance.buffer;
        var cargo = __instance.cargoContainer;
        lock (buffer)
        {
            int bl = CargoPathBufferLength(__instance);
            if (index < 0) index = 0;
            else if (index >= bl) index = bl - 1;
            int end = index + length;
            if (end > bl) end = bl;

            for (int i = index; i < end; i++)
            {
                if (buffer[i] < 246) continue;
                i += 250 - buffer[i];
                int ci = buffer[i + 1] - 1
                       + (buffer[i + 2] - 1) * 100
                       + (buffer[i + 3] - 1) * 10000
                       + (buffer[i + 4] - 1) * 1000000;
                int item = cargo.cargoPool[ci].item;
                stack = cargo.cargoPool[ci].stack;
                inc = cargo.cargoPool[ci].inc;
                if ((filter == 0 || item == filter) && RecipeSlotRuntime.ContainsNeed(needs, item))
                {
                    Array.Clear(buffer, i - 4, 10);
                    int nextUpd = i + 6;
                    if (CargoPathUpdateLen(__instance) < nextUpd) CargoPathUpdateLen(__instance) = nextUpd;
                    cargo.RemoveCargo(ci);
                    __result = item;
                    return false;
                }
                __result = 0;
                return false;
            }
        }

        __result = 0;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(CargoPath), nameof(CargoPath.TryPickItemAtRear))]
    private static bool CargoPathTryPickItemAtRearPrefix(
        CargoPath __instance,
        int[]? needs,
        out int needIdx,
        out byte stack,
        out byte inc,
        ref int __result)
    {
        needIdx = -1;
        stack = 1;
        inc = 0;
        if (needs == null || needs.Length <= RecipeSlotRuntime.VanillaNeedSlots) return true;

        var buffer = __instance.buffer;
        var cargo = __instance.cargoContainer;
        lock (buffer)
        {
            int bl = CargoPathBufferLength(__instance);
            int pos = bl - 6;
            if (pos >= 0 && pos < buffer.Length && buffer[pos] == 250)
            {
                int ci = buffer[pos + 1] - 1
                       + (buffer[pos + 2] - 1) * 100
                       + (buffer[pos + 3] - 1) * 10000
                       + (buffer[pos + 4] - 1) * 1000000;
                int item = cargo.cargoPool[ci].item;
                stack = cargo.cargoPool[ci].stack;
                inc = cargo.cargoPool[ci].inc;
                int idx = RecipeSlotRuntime.IndexOfNeed(needs, item);
                if (idx >= 0)
                {
                    Array.Clear(buffer, pos - 4, 10);
                    int nextUpd = pos + 6;
                    if (CargoPathUpdateLen(__instance) < nextUpd) CargoPathUpdateLen(__instance) = nextUpd;
                    cargo.RemoveCargo(ci);
                    needIdx = idx;
                    __result = item;
                    return false;
                }
            }
        }

        __result = 0;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(CargoPath), nameof(CargoPath.CanPickItemFromRear))]
    private static bool CargoPathCanPickItemFromRearPrefix(CargoPath __instance, int[]? needs, ref bool __result)
    {
        if (needs == null || needs.Length <= RecipeSlotRuntime.VanillaNeedSlots) return true;

        var buffer = __instance.buffer;
        var cargo = __instance.cargoContainer;
        int bl = CargoPathBufferLength(__instance);
        int pos = bl - 6;
        if (pos >= 0 && pos < buffer.Length && buffer[pos] == 250)
        {
            int ci = buffer[pos + 1] - 1
                   + (buffer[pos + 2] - 1) * 100
                   + (buffer[pos + 3] - 1) * 10000
                   + (buffer[pos + 4] - 1) * 1000000;
            int item = cargo.cargoPool[ci].item;
            if (item != 0 && RecipeSlotRuntime.ContainsNeed(needs, item))
            {
                __result = true;
                return false;
            }
        }

        __result = false;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(StorageComponent), nameof(StorageComponent.TakeTailItems),
        new[] { typeof(int), typeof(int), typeof(int[]), typeof(int), typeof(bool) },
        new[] { ArgumentType.Ref, ArgumentType.Ref, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
    private static bool StorageTakeTailItemsPrefix(
        StorageComponent __instance,
        ref int itemId,
        ref int count,
        int[]? needs,
        out int inc,
        bool useBan,
        ref bool __result)
    {
        inc = 0;
        if (needs == null || needs.Length <= RecipeSlotRuntime.VanillaNeedSlots) return true;

        if (count == 0)
        {
            itemId = 0;
            count = 0;
            __result = false;
            return false;
        }

        bool foundAny = false;
        int remaining = count;
        count = 0;
        var grids = __instance.grids;
        int start = useBan ? __instance.size - __instance.bans - 1 : __instance.size - 1;
        if (start >= grids.Length) start = grids.Length - 1;

        for (int i = start; i >= 0; i--)
        {
            if (grids[i].itemId == 0 || grids[i].count == 0) continue;
            if (itemId != 0 && grids[i].itemId != itemId) continue;
            foundAny = true;
            if (!RecipeSlotRuntime.ContainsNeed(needs, grids[i].itemId)) continue;

            itemId = grids[i].itemId;
            if (grids[i].count > remaining)
            {
                inc += RecipeSlotRuntime.SplitInc(ref grids[i].count, ref grids[i].inc, remaining);
                count += remaining;
                remaining = 0;
                break;
            }

            inc += grids[i].inc;
            count += grids[i].count;
            remaining -= grids[i].count;
            grids[i].itemId = grids[i].filter;
            grids[i].count = 0;
            grids[i].inc = 0;
            if (grids[i].filter == 0) grids[i].stackSize = 0;
        }

        if (count == 0)
        {
            itemId = 0;
            count = 0;
        }
        else
        {
            __instance.lastFullItem = -1;
            __instance.NotifyStorageChange();
        }

        __result = foundAny;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(StationComponent), nameof(StationComponent.TakeItem),
        new[] { typeof(int), typeof(int), typeof(int[]), typeof(int) },
        new[] { ArgumentType.Ref, ArgumentType.Ref, ArgumentType.Normal, ArgumentType.Out })]
    private static bool StationTakeItemPrefix(
        StationComponent __instance,
        ref int _itemId,
        ref int _count,
        int[]? _needs,
        out int _inc)
    {
        _inc = 0;
        if (_needs == null || _needs.Length <= RecipeSlotRuntime.VanillaNeedSlots) return true;

        if (_itemId > 0 && _count > 0 && RecipeSlotRuntime.ContainsNeed(_needs, _itemId))
        {
            var storage = __instance.storage;
            if (storage != null)
            {
                lock (storage)
                {
                    for (int i = 0; i < storage.Length; i++)
                    {
                        if (storage[i].itemId == _itemId && storage[i].count > 0)
                        {
                            _count = _count < storage[i].count ? _count : storage[i].count;
                            _itemId = storage[i].itemId;
                            _inc = RecipeSlotRuntime.SplitInc(ref storage[i].count, ref storage[i].inc, _count);
                            return false;
                        }
                    }
                }
            }
        }

        _itemId = 0;
        _count = 0;
        _inc = 0;
        return false;
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.PickFrom),
        new[] { typeof(int), typeof(int), typeof(int), typeof(int[]), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out })]
    private static IEnumerable<CodeInstruction> PickFromIntTranspiler(IEnumerable<CodeInstruction> instructions) => ExtendBulletNeeds(instructions);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.PickFrom),
        new[] { typeof(uint), typeof(int), typeof(int), typeof(int[]), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out })]
    private static IEnumerable<CodeInstruction> PickFromUIntTranspiler(IEnumerable<CodeInstruction> instructions) => ExtendBulletNeeds(instructions);

    private static IEnumerable<CodeInstruction> ExtendBulletNeeds(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var tail = AccessTools.Method(typeof(RecipeSlotRuntime), nameof(RecipeSlotRuntime.MatchesBulletNeedTail));
        int sites = 0;
        // 仅扩展弹射器和发射井最后一次比较，保留原版锁、库存门槛、过滤及增产点分摊。
        for (int i = 1; i + 10 < code.Count; i++)
        {
            if (!code[i - 1].IsLdarg(4) || code[i].opcode != OpCodes.Ldc_I4_5 || code[i + 1].opcode != OpCodes.Ldelem_I4 ||
                code[i + 2].opcode != OpCodes.Ldloc_S || (code[i + 3].opcode != OpCodes.Bne_Un && code[i + 3].opcode != OpCodes.Bne_Un_S) ||
                code[i + 10].operand is not MethodInfo take || take.Name != nameof(EjectorComponent.TakeOneBulletUnsafe) ||
                (take.DeclaringType != typeof(EjectorComponent) && take.DeclaringType != typeof(SiloComponent))) continue;
            code[i].opcode = code[i + 2].opcode;
            code[i].operand = code[i + 2].operand;
            code[i + 1].opcode = OpCodes.Call;
            code[i + 1].operand = tail;
            code[i + 2].opcode = OpCodes.Nop;
            code[i + 2].operand = null;
            code[i + 3].opcode = OpCodes.Brfalse;
            sites++;
        }
        if (sites != 2) throw new InvalidOperationException($"Expected two PickFrom bullet checks, found {sites}.");
        return code;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.PickFrom),
        new[] { typeof(int), typeof(int), typeof(int), typeof(int[]), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out })]
    private static bool PlanetFactoryPickFromIntPrefix(
        PlanetFactory __instance,
        int entityId,
        int filter,
        int[]? needs,
        out byte stack,
        out byte inc,
        ref int __result)
    {
        stack = 1;
        inc = 0;
        if (needs == null || needs.Length <= RecipeSlotRuntime.VanillaNeedSlots) return true;
        if (entityId <= 0 || entityId >= __instance.entityCursor) return true;

        int aid = __instance.entityPool[entityId].assemblerId;
        int lid = __instance.entityPool[entityId].labId;
        if (aid <= 0 && lid <= 0) return true;

        lock (__instance.entityMutexs[entityId])
        {
            if (aid > 0)
            {
                ref AssemblerComponent a = ref __instance.factorySystem.assemblerPool[aid];
                __result = RecipeSlotRuntime.TryPickFromProduced(a.recipeExecuteData?.products, a.produced, filter, needs);
            }
            else
            {
                ref LabComponent l = ref __instance.factorySystem.labPool[lid];
                __result = RecipeSlotRuntime.TryPickFromProduced(l.recipeExecuteData?.products, l.produced, filter, needs);
            }
        }
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.PickFrom),
        new[] { typeof(uint), typeof(int), typeof(int), typeof(int[]), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out })]
    private static bool PlanetFactoryPickFromUIntPrefix(
        PlanetFactory __instance,
        uint ioTargetTypedId,
        int filter,
        int[]? needs,
        out byte stack,
        out byte inc,
        ref int __result)
    {
        stack = 1;
        inc = 0;
        if (needs == null || needs.Length <= RecipeSlotRuntime.VanillaNeedSlots) return true;

        uint tag = ioTargetTypedId & 0xFF000000u;
        if (tag != AssemblerTargetTag && tag != LabTargetTag) return true;

        int num = (int)(ioTargetTypedId & 0xFFFFFF);
        if (tag == AssemblerTargetTag)
        {
            if (num <= 0 || num >= __instance.factorySystem.assemblerCursor) return true;
            ref AssemblerComponent a = ref __instance.factorySystem.assemblerPool[num];
            if (a.id <= 0) return true;
            lock (__instance.entityMutexs[a.entityId])
            {
                __result = RecipeSlotRuntime.TryPickFromProduced(a.recipeExecuteData?.products, a.produced, filter, needs);
            }
            return false;
        }
        else
        {
            if (num <= 0 || num >= __instance.factorySystem.labCursor) return true;
            ref LabComponent l = ref __instance.factorySystem.labPool[num];
            if (l.id <= 0) return true;
            lock (__instance.entityMutexs[l.entityId])
            {
                __result = RecipeSlotRuntime.TryPickFromProduced(l.recipeExecuteData?.products, l.produced, filter, needs);
            }
            return false;
        }
    }

    // ──────────────────── 3. 机器受理（原版研究站已遍历全部原料，只需扩展装配器） ────────────────────

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.InsertInto),
        new[] { typeof(int), typeof(int), typeof(int), typeof(byte), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    private static bool PlanetFactoryInsertIntoIntPrefix(
        PlanetFactory __instance,
        int entityId,
        int itemId,
        byte itemCount,
        byte itemInc,
        out byte remainInc,
        ref int __result)
    {
        remainInc = itemInc;
        if (entityId <= 0 || entityId >= __instance.entityPool.Length) return true;
        if (__instance.entityPool[entityId].beltId > 0) return true;

        int aid = __instance.entityPool[entityId].assemblerId;
        if (aid <= 0 || __instance.entityNeeds[entityId] == null) return true;
        ref AssemblerComponent a = ref __instance.factorySystem.assemblerPool[aid];
        var requires = a.recipeExecuteData?.requires;
        if (requires == null || requires.Length <= RecipeSlotRuntime.VanillaNeedSlots) return true;
        lock (__instance.entityMutexs[entityId])
        {
            __result = a.served != null && a.incServed != null
                ? RecipeSlotRuntime.TryInsertIntoServed(requires, a.served, a.incServed, itemId, itemCount, itemInc, out remainInc)
                : 0;
        }
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.InsertInto),
        new[] { typeof(uint), typeof(int), typeof(int), typeof(byte), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    private static bool PlanetFactoryInsertIntoUIntPrefix(
        PlanetFactory __instance,
        uint ioTargetTypedId,
        int itemId,
        byte itemCount,
        byte itemInc,
        out byte remainInc,
        ref int __result)
    {
        remainInc = itemInc;
        if ((ioTargetTypedId & 0xFF000000u) != AssemblerTargetTag) return true;

        int num = (int)(ioTargetTypedId & 0xFFFFFF);
        var pool = __instance.factorySystem?.assemblerPool;
        if (pool == null || num <= 0 || num >= pool.Length) return true;
        ref AssemblerComponent a = ref pool[num];
        var requires = a.recipeExecuteData?.requires;
        if (a.id <= 0 || requires == null || requires.Length <= RecipeSlotRuntime.VanillaNeedSlots) return true;
        int eid = a.entityId;
        if (eid <= 0 || eid >= __instance.entityMutexs.Length) return true;
        lock (__instance.entityMutexs[eid])
        {
            __result = a.served != null && a.incServed != null
                ? RecipeSlotRuntime.TryInsertIntoServed(requires, a.served, a.incServed, itemId, itemCount, itemInc, out remainInc)
                : 0;
        }
        return false;
    }

    // ──────────────────── 4. 分拣器需求探测（将硬编码 needs[0..5] 链末尾替换为槽位 5+ 遍历） ────────────────────

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(InserterComponent), nameof(InserterComponent.InternalUpdate))]
    private static IEnumerable<CodeInstruction> InserterInternalUpdateTranspiler(IEnumerable<CodeInstruction> instructions)
        => PatchInserterNeedChecks(instructions, ref updateSites);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(InserterComponent), nameof(InserterComponent.InternalUpdate_Bidirectional))]
    private static IEnumerable<CodeInstruction> InserterBidirectionalTranspiler(IEnumerable<CodeInstruction> instructions)
        => PatchInserterNeedChecks(instructions, ref bidirectionalSites);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(InserterComponent), nameof(InserterComponent.InternalUpdateNoAnim))]
    private static IEnumerable<CodeInstruction> InserterNoAnimTranspiler(IEnumerable<CodeInstruction> instructions)
        => PatchInserterNeedChecks(instructions, ref noAnimSites);

    private static IEnumerable<CodeInstruction> PatchInserterNeedChecks(IEnumerable<CodeInstruction> instructions, ref int sites)
    {
        var code = new List<CodeInstruction>(instructions);
        int matches = 0;
        for (int i = 3; i + 1 < code.Count; i++)
        {
            if (code[i].opcode != OpCodes.Ldc_I4_5 || code[i + 1].opcode != OpCodes.Ldelem_I4)
            {
                continue;
            }

            // 确认前几条指令确实属于 needs[4] -> needs[5] 短路判断链
            bool followsSlot4 = false;
            int minIdx = i - 6 >= 0 ? i - 6 : 0;
            for (int j = i - 2; j >= minIdx; j--)
            {
                if (code[j].opcode == OpCodes.Ldc_I4_4 && code[j + 1].opcode == OpCodes.Ldelem_I4)
                {
                    followsSlot4 = true;
                    break;
                }
            }
            if (!followsSlot4) continue;

            code[i].opcode = OpCodes.Call;
            code[i].operand = HasNeedFromSlot5Method;
            code[i + 1].opcode = OpCodes.Nop;
            code[i + 1].operand = null;
            matches++;
        }
        // Harmony 重建某个方法时会重跑其 transpiler，每个方法只计最近一次结果。
        sites = matches;
        PatchedInserterNeedCheckCount = updateSites + bidirectionalSites + noAnimSites;
        return code;
    }

    // ──────────────────── 5. 研究站生产模式窗口 >6 原料槽位按需扩容 ────────────────────

    // 原版研究和待机界面按 itemButtons.Length 访问矩阵表。保留矩阵扩展后的原始布局。
    private sealed class LabLayout
    {
        internal readonly UIButton[] Buttons;
        internal readonly Vector2[] Positions;
        internal readonly Vector3[] Scales;
        internal readonly Vector2 Size;
        internal readonly Transform? Lines;
        internal readonly bool LinesVisible;
        internal readonly Action<int> OnClick;
        internal UIButton[] Expanded;
        internal int Visible;

        internal LabLayout(UILabWindow window)
        {
            Buttons = Expanded = window.itemButtons;
            Positions = new Vector2[Buttons.Length];
            Scales = new Vector3[Buttons.Length];
            for (int i = 0; i < Buttons.Length; i++)
            {
                Positions[i] = ((RectTransform)Buttons[i].transform).anchoredPosition;
                Scales[i] = Buttons[i].transform.localScale;
            }
            Size = ((RectTransform)window.transform).sizeDelta;
            Lines = window.transform.Find("matrix-group/matrix/lines");
            LinesVisible = Lines != null && Lines.gameObject.activeSelf;
            OnClick = (Action<int>)Delegate.CreateDelegate(typeof(Action<int>), window, LabWindowOnItemButtonClickMethod!);
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UILabWindow, LabLayout> LabLayouts = new();

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UILabWindow), "_OnClose")]
    [HarmonyPatch(typeof(UILabWindow), "_OnUnregEvent")]
    private static void RestoreLabLayout(UILabWindow __instance)
    {
        if (!LabLayouts.TryGetValue(__instance, out var layout) || layout.Visible == 0) return;
        __instance.itemButtons = layout.Buttons;
        for (int i = 0; i < layout.Buttons.Length; i++)
        {
            ((RectTransform)layout.Buttons[i].transform).anchoredPosition = layout.Positions[i];
            layout.Buttons[i].transform.localScale = layout.Scales[i];
        }
        for (int i = layout.Buttons.Length; i < layout.Visible; i++)
        {
            layout.Expanded[i].onClick -= layout.OnClick;
            layout.Expanded[i].gameObject.SetActive(false);
        }
        ((RectTransform)__instance.transform).sizeDelta = layout.Size;
        if (layout.Lines != null) layout.Lines.gameObject.SetActive(layout.LinesVisible);
        layout.Visible = 0;
    }

    // 只替换点击入口的长度检查。研究模式下读取矩阵物品本身仍使用 matrixProtos。
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILabWindow), "OnItemButtonClick")]
    private static IEnumerable<CodeInstruction> LabClickTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var protos = AccessTools.Field(typeof(UILabWindow), "matrixProtos");
        for (int i = 0; i + 1 < code.Count; i++)
        {
            if (!code[i].LoadsField(protos) || code[i + 1].opcode != OpCodes.Ldlen) continue;
            code[i].operand = AccessTools.Field(typeof(UILabWindow), nameof(UILabWindow.itemButtons));
            break;
        }
        return code;
    }

    // 原版按白矩阵是否解锁隐藏中心按钮。生产模式的第六种原料与白矩阵无关。
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UILabWindow), "_OnUpdate")]
    private static IEnumerable<CodeInstruction> LabCenterSlot(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        int center = code.FindIndex(op => op.LoadsField(AccessTools.Field(typeof(UILabWindow), nameof(UILabWindow.centerObjs))));
        var setActive = AccessTools.Method(typeof(GameObject), nameof(GameObject.SetActive));
        for (int i = center + 1; center >= 0 && i < code.Count; i++)
        {
            if (code[i].LoadsField(AccessTools.Field(typeof(UILabWindow), nameof(UILabWindow.backButton)))) break;
            if (!code[i].Calls(setActive)) continue;
            var window = new CodeInstruction(OpCodes.Ldarg_0);
            window.labels.AddRange(code[i].labels);
            code[i].labels.Clear();
            code[i].opcode = OpCodes.Call;
            code[i].operand = AccessTools.Method(typeof(RecipeSlotRuntimePatches), nameof(SetCenterActive));
            code.Insert(i, window);
            return code;
        }
        throw new InvalidOperationException("Missing UILabWindow center button visibility check.");
    }

    private static void SetCenterActive(GameObject target, bool unlocked, UILabWindow window)
    {
        if (!unlocked && window.itemButtons.Length >= 6 && target == window.itemButtons[5].gameObject)
        {
            ref var lab = ref LabWindowFactorySystem(window)!.labPool[window.labId];
            unlocked = lab.matrixMode && lab.served?.Length >= 6;
        }
        target.SetActive(unlocked);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UILabWindow), "_OnUpdate")]
    [HarmonyPatch(typeof(UILabWindow), "OnPlayerIntendToTransferItems")]
    [HarmonyPatch(typeof(UILabWindow), "OnItemButtonClick")]
    private static void LabWindowAssembleSlotsPrefix(UILabWindow __instance)
    {
        var factorySystem = LabWindowFactorySystem(__instance);
        int labId = __instance.labId;
        if (factorySystem == null || labId <= 0 || factorySystem.labPool == null || labId >= factorySystem.labPool.Length)
        {
            return;
        }

        ref LabComponent lab = ref factorySystem.labPool[labId];
        int count = lab.id == labId && lab.matrixMode ? lab.recipeExecuteData?.requires?.Length ?? 0 : 0;
        if (__instance.itemButtons == null || __instance.itemButtons.Length == 0) return;
        if (count <= MatrixRuntime.Count && __instance.itemButtons.Length == MatrixRuntime.Count) return;
        if (!LabLayouts.TryGetValue(__instance, out var layout))
        {
            if (count <= __instance.itemButtons.Length) return;
            layout = new LabLayout(__instance);
            LabLayouts.Add(__instance, layout);
        }
        if (count <= layout.Buttons.Length)
        {
            if (layout.Visible != 0) RestoreLabLayout(__instance);
            return;
        }
        if (layout.Visible == count) return;

        __instance.itemButtons = layout.Expanded;
        ExpandLabAssembleSlots(__instance, count);
        layout.Expanded = __instance.itemButtons;
        for (int i = layout.Buttons.Length; i < layout.Expanded.Length; i++)
        {
            var button = layout.Expanded[i];
            if (i >= layout.Visible && i < count) button.onClick += layout.OnClick;
            if (i < layout.Visible && i >= count) button.onClick -= layout.OnClick;
            button.gameObject.SetActive(i < count);
        }
        layout.Visible = count;
        if (layout.Lines != null) layout.Lines.gameObject.SetActive(false);
        PositionLabSlots(__instance, count);
    }

    private static void ExpandLabAssembleSlots(UILabWindow window, int targetCount)
    {
        var buttons = window.itemButtons;
        if (buttons == null || buttons.Length == 0 || buttons.Length >= targetCount) return;

        int oldLength = buttons.Length;
        Array.Resize(ref window.itemButtons, targetCount);
        Array.Resize(ref window.itemIcons, targetCount);
        Array.Resize(ref window.itemPercents, targetCount);
        Array.Resize(ref window.itemLocks, targetCount);
        Array.Resize(ref window.itemCountTexts, targetCount);
        Array.Resize(ref window.itemIncs, targetCount * 3);

        GameObject template = buttons[0].gameObject;
        Transform parent = template.transform.parent;
        for (int i = oldLength; i < targetCount; i++)
        {
            GameObject clone = UnityEngine.Object.Instantiate(template, parent, false);
            clone.name = template.name + "_recipe_" + i;
            var root = template.transform;
            var btn = window.itemButtons[i] = clone.GetComponent<UIButton>();
            btn.data = i;
            window.itemIcons[i] = ResolveRelativeComponent(root, window.itemIcons[0], clone.transform);
            window.itemPercents[i] = ResolveRelativeComponent(root, window.itemPercents[0], clone.transform);
            window.itemLocks[i] = ResolveRelativeComponent(root, window.itemLocks[0], clone.transform);
            window.itemCountTexts[i] = ResolveRelativeComponent(root, window.itemCountTexts[0], clone.transform);
            for (int j = 0; j < 3; j++)
                window.itemIncs[i * 3 + j] = ResolveRelativeComponent(root, window.itemIncs[j], clone.transform);
        }
    }

    private static void PositionLabSlots(UILabWindow window, int targetCount)
    {
        var winRect = (RectTransform)window.transform;
        winRect.sizeDelta = new Vector2(Mathf.Max(winRect.sizeDelta.x, 640f), Mathf.Max(winRect.sizeDelta.y, 430f));
        UILabWindowMatrixPatches.PositionMatrixSlots(window, targetCount);
    }

    // ──────────────────── 6. 科技树节点与提示框 >6 消耗物品槽位自动扩容（按真实层级单次克隆） ────────────────────

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.UpdateInfoComplete))]
    private static void TechNodeCostSlotsPrefix(UITechNode __instance)
    {
        var tech = __instance.techProto;
        if (tech == null) return;
        int itemLen = tech.itemArray?.Length ?? 0;
        int propLen = tech.PropertyOverrideItemArray?.Length ?? 0;
        int need = itemLen > propLen ? itemLen : propLen;
        if (need <= RecipeSlotRuntime.VanillaNeedSlots) return;

        int oldButtons = __instance.costButtons?.Length ?? 0;
        ExpandTechSlotGroup(
            need,
            ref __instance.costButtons,
            ref __instance.costIcons,
            ref __instance.costIconBds,
            ref __instance.costCountTexts);

        if (__instance.costButtons != null && __instance.costButtons.Length > oldButtons && TechNodeOnOtherIconClickMethod != null)
        {
            var onClick = (Action<int>)Delegate.CreateDelegate(typeof(Action<int>), __instance, TechNodeOnOtherIconClickMethod);
            for (int i = oldButtons; i < __instance.costButtons.Length; i++)
            {
                if (__instance.costButtons[i] != null) __instance.costButtons[i].onClick += onClick;
            }
        }

        ExpandPairedSlots(need, ref __instance.pCostIcons, ref __instance.pCostCountTexts);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.UpdateInfoComplete))]
    private static void TechNodeCostSlotsPostfix(UITechNode __instance)
    {
        var tech = __instance.techProto;
        if (tech == null) return;
        int itemLen = tech.itemArray?.Length ?? 0;
        int propLen = tech.PropertyOverrideItemArray?.Length ?? 0;
        int need = itemLen > propLen ? itemLen : propLen;
        if (need <= RecipeSlotRuntime.VanillaNeedSlots) return;

        WidenCostRects(__instance.costGroup, __instance.costBg, null, need);
        WidenCostRects(__instance.pCostGroup, null, null, need);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UITechTip), nameof(UITechTip.UpdateInfoComplete))]
    private static void TechTipCostSlotsPrefix(UITechTip __instance)
    {
        var tech = __instance.techProto;
        if (tech?.itemArray == null || tech.itemArray.Length <= RecipeSlotRuntime.VanillaNeedSlots) return;
        int need = tech.itemArray.Length;
        Image[]? unusedBds = null;
        ExpandTechSlotGroup(
            need,
            ref __instance.costButtons,
            ref __instance.costIcons,
            ref unusedBds,
            ref __instance.costCountTexts);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UITechTip), nameof(UITechTip.UpdateInfoComplete))]
    [HarmonyPatch(typeof(UITechTip), nameof(UITechTip.UpdateLayoutDynamic))]
    private static void TechTipCostSlotsPostfix(UITechTip __instance)
    {
        var tech = __instance.techProto;
        if (tech?.itemArray == null || tech.itemArray.Length <= RecipeSlotRuntime.VanillaNeedSlots) return;
        WidenCostRects(__instance.costGroup, null, __instance.panelRect, tech.itemArray.Length);
    }

    private static void ExpandTechSlotGroup(
        int need,
        ref UIButton[]? buttons,
        ref Image[]? icons,
        ref Image[]? iconBds,
        ref Text[]? countTexts)
    {
        // 选择槽位根节点（优先 buttons[0] 或 icons[0] 中更靠上层的对象）
        Component? primary = buttons != null && buttons.Length > 0 ? (Component?)buttons[0] : null;
        Component? icon0 = icons != null && icons.Length > 0 ? (Component?)icons[0] : null;
        if (primary == null) primary = icon0;
        if (primary == null) return;
        if (icon0 != null && primary.transform.IsChildOf(icon0.transform)) primary = icon0;

        int existing = buttons != null ? buttons.Length : (icons != null ? icons.Length : 0);
        if (existing <= 0 || existing >= need) return;

        Transform root0 = primary.transform;
        Transform? root1 = (buttons != null && buttons.Length > 1 && buttons[1] != null)
            ? (primary == buttons[0] ? buttons[1].transform : icons?[1]?.transform)
            : (icons != null && icons.Length > 1 && icons[1] != null ? icons[1].transform : null);

        Vector2 pos0 = root0 is RectTransform rt0 ? rt0.anchoredPosition : Vector2.zero;
        float step = 46f;
        if (root1 is RectTransform rt1)
        {
            float delta = rt1.anchoredPosition.x - pos0.x;
            if (Mathf.Abs(delta) >= 1f) step = delta;
        }

        bool btnInRoot = buttons != null && buttons.Length > 0 && buttons[0] != null && buttons[0].transform.IsChildOf(root0);
        bool iconInRoot = icons != null && icons.Length > 0 && icons[0] != null && icons[0].transform.IsChildOf(root0);
        bool bdInRoot = iconBds != null && iconBds.Length > 0 && iconBds[0] != null && iconBds[0].transform.IsChildOf(root0);
        bool textInRoot = countTexts != null && countTexts.Length > 0 && countTexts[0] != null && countTexts[0].transform.IsChildOf(root0);

        if (buttons != null) Array.Resize(ref buttons, need);
        if (icons != null) Array.Resize(ref icons, need);
        if (iconBds != null) Array.Resize(ref iconBds, need);
        if (countTexts != null) Array.Resize(ref countTexts, need);

        for (int i = existing; i < need; i++)
        {
            var go = UnityEngine.Object.Instantiate(root0.gameObject, root0.parent, false);
            go.name = root0.gameObject.name + "-dspcore-" + i;
            if (go.transform is RectTransform rt)
            {
                rt.anchoredPosition = new Vector2(pos0.x + step * i, pos0.y);
            }
            go.SetActive(false);

            if (buttons != null && btnInRoot)
            {
                buttons[i] = ResolveRelativeComponent(root0, buttons[0]!, go.transform);
            }
            if (icons != null && iconInRoot)
            {
                icons[i] = ResolveRelativeComponent(root0, icons[0]!, go.transform);
            }
            if (iconBds != null && bdInRoot)
            {
                iconBds[i] = ResolveRelativeComponent(root0, iconBds[0]!, go.transform);
            }
            if (countTexts != null && textInRoot)
            {
                countTexts[i] = ResolveRelativeComponent(root0, countTexts[0]!, go.transform);
            }
        }

        // 若某数组成员在 prefab 中是独立兄弟节点（不在 root0 子树内），单独按槽位克隆
        if (buttons != null && !btnInRoot) CloneStandaloneArray(buttons, existing, need);
        if (icons != null && !iconInRoot) CloneStandaloneArray(icons, existing, need);
        if (iconBds != null && !bdInRoot) CloneStandaloneArray(iconBds, existing, need);
        if (countTexts != null && !textInRoot) CloneStandaloneArray(countTexts, existing, need);
    }

    private static void ExpandPairedSlots(int need, ref Image[]? icons, ref Text[]? texts)
    {
        if (icons == null || icons.Length == 0 || icons.Length >= need) return;
        int existing = icons.Length;
        Transform? root0 = icons[0] != null ? icons[0].transform : null;
        if (root0 == null) return;
        bool textInRoot = texts != null && texts.Length > 0 && texts[0] != null && texts[0].transform.IsChildOf(root0);

        Vector2 pos0 = root0 is RectTransform rt0 ? rt0.anchoredPosition : Vector2.zero;
        float step = 46f;
        if (existing > 1 && icons[1] != null && icons[1].transform is RectTransform rt1)
        {
            float delta = rt1.anchoredPosition.x - pos0.x;
            if (Mathf.Abs(delta) >= 1f) step = delta;
        }

        Array.Resize(ref icons, need);
        if (texts != null) Array.Resize(ref texts, need);

        for (int i = existing; i < need; i++)
        {
            var go = UnityEngine.Object.Instantiate(root0.gameObject, root0.parent, false);
            go.name = root0.gameObject.name + "-dspcore-" + i;
            if (go.transform is RectTransform rt)
            {
                rt.anchoredPosition = new Vector2(pos0.x + step * i, pos0.y);
            }
            go.SetActive(false);
            icons[i] = ResolveRelativeComponent(root0, icons[0]!, go.transform);
            if (texts != null && textInRoot)
            {
                texts[i] = ResolveRelativeComponent(root0, texts[0]!, go.transform);
            }
        }

        if (texts != null && !textInRoot) CloneStandaloneArray(texts, existing, need);
    }

    private static void CloneStandaloneArray<T>(T[] arr, int existing, int need) where T : Component
    {
        var template = existing > 0 ? arr[0] : null;
        if (template == null) return;
        Transform t0 = template.transform;
        Vector2 pos0 = t0 is RectTransform rt0 ? rt0.anchoredPosition : Vector2.zero;
        float step = 46f;
        if (existing > 1 && arr[1] != null && arr[1].transform is RectTransform rt1)
        {
            float delta = rt1.anchoredPosition.x - pos0.x;
            if (Mathf.Abs(delta) >= 1f) step = delta;
        }

        for (int i = existing; i < need; i++)
        {
            var go = UnityEngine.Object.Instantiate(template.gameObject, t0.parent, false);
            go.name = template.gameObject.name + "-dspcore-" + i;
            if (go.transform is RectTransform rt)
            {
                rt.anchoredPosition = new Vector2(pos0.x + step * i, pos0.y);
            }
            go.SetActive(false);
            arr[i] = go.GetComponent<T>() ?? go.GetComponentInChildren<T>(true);
        }
    }

    private static T ResolveRelativeComponent<T>(Transform templateRoot, T templateMember, Transform cloneRoot) where T : Component
    {
        Transform target = templateMember.transform;
        if (target == templateRoot)
        {
            return cloneRoot.GetComponent<T>();
        }

        var indices = new List<int>(4);
        Transform? cur = target;
        while (cur != null && cur != templateRoot)
        {
            indices.Add(cur.GetSiblingIndex());
            cur = cur.parent;
        }

        Transform mapped = cloneRoot;
        for (int i = indices.Count - 1; i >= 0; i--)
        {
            int idx = indices[i];
            if (idx < 0 || idx >= mapped.childCount) break;
            mapped = mapped.GetChild(idx);
        }
        return mapped.GetComponent<T>() ?? cloneRoot.GetComponentInChildren<T>(true);
    }

    private static void WidenCostRects(RectTransform? group, RectTransform? bg, RectTransform? panel, int need)
    {
        float w = 46f * need + 10f;
        if (group != null && group.sizeDelta.x < w) group.sizeDelta = new Vector2(w, group.sizeDelta.y);
        if (bg != null && bg.sizeDelta.x < w) bg.sizeDelta = new Vector2(w, bg.sizeDelta.y);
        if (panel != null && panel.sizeDelta.x < w + 28f) panel.sizeDelta = new Vector2(w + 28f, panel.sizeDelta.y);
    }
}
