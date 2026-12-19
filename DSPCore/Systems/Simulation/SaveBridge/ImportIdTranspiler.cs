using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

// 只在读取原始编号时转换。原版后续赋值、缓存和旧版兼容分支都继续使用本机编号。
internal static class ImportIdTranspiler
{
    internal static readonly MethodInfo[] Targets =
    {
        AccessTools.Method(typeof(GameHistoryData), nameof(GameHistoryData.Import)),
        AccessTools.Method(typeof(AssemblerComponent), nameof(AssemblerComponent.Import)),
        AccessTools.Method(typeof(LabComponent), nameof(LabComponent.Import)),
        AccessTools.Method(typeof(StorageComponent), nameof(StorageComponent.Import)),
        AccessTools.Method(typeof(DeliveryPackage), nameof(DeliveryPackage.Import)),
        AccessTools.Method(typeof(ControlPanelFilter), nameof(ControlPanelFilter.Import)),
        AccessTools.Method(typeof(PowerGeneratorComponent), nameof(PowerGeneratorComponent.Import)),
        AccessTools.Method(typeof(UnitComponent), nameof(UnitComponent.Import)),
        AccessTools.Method(typeof(LocalDisturbingWave), nameof(LocalDisturbingWave.Import)),
        AccessTools.Method(typeof(Bomb_Liquid), nameof(Bomb_Liquid.Import)),
        AccessTools.Method(typeof(Bomb_Explosive), nameof(Bomb_Explosive.Import)),
        AccessTools.Method(typeof(Bomb_EMCapsule), nameof(Bomb_EMCapsule.Import))
    };

    internal static void Install(Harmony harmony)
    {
        try
        {
            var patch = new HarmonyMethod(typeof(ImportIdTranspiler), nameof(Rewrite));
            foreach (var target in Targets) harmony.Patch(target, transpiler: patch);
            harmony.PatchAll(typeof(WorldIdPatches));
            harmony.PatchAll(typeof(FactoryIdPatches));
            harmony.PatchAll(typeof(StatisticIdPatches));
            ProtoIdLoadContext.Unavailable = null;
        }
        catch (Exception ex) { Disable(ex); }
    }

    private static void Disable(Exception ex)
    {
        ProtoIdLoadContext.Unavailable = ex.GetBaseException().Message;
        DspCore.Logger?.LogError($"原型迁移补丁不完整，已禁用跨编号读档。{ex}");
    }

    internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        try { return Plan(instructions.ToList(), original.DeclaringType!); }
        catch (Exception ex) { Disable(ex); throw; }
    }

    private static int Item(int id) => ProtoIdLoadContext.Current?.MapItem(id) ?? id;
    private static int Recipe(int id) => ProtoIdLoadContext.Current?.MapRecipe(id) ?? id;
    private static int Tech(int id) => ProtoIdLoadContext.Current?.MapTech(id) ?? id;
    private static int Tutorial(int id) => ProtoIdLoadContext.Current?.MapTutorial(id) ?? id;

    private static int Local(CodeInstruction op)
    {
        if (op.opcode == OpCodes.Ldloc_0 || op.opcode == OpCodes.Stloc_0) return 0;
        if (op.opcode == OpCodes.Ldloc_1 || op.opcode == OpCodes.Stloc_1) return 1;
        if (op.opcode == OpCodes.Ldloc_2 || op.opcode == OpCodes.Stloc_2) return 2;
        if (op.opcode == OpCodes.Ldloc_3 || op.opcode == OpCodes.Stloc_3) return 3;
        if (op.opcode != OpCodes.Ldloc && op.opcode != OpCodes.Ldloc_S && op.opcode != OpCodes.Stloc && op.opcode != OpCodes.Stloc_S) return -1;
        return op.operand is LocalBuilder local ? local.LocalIndex : Convert.ToInt32(op.operand);
    }

    private static List<CodeInstruction> Plan(List<CodeInstruction> code, Type type)
    {
        var insertions = new Dictionary<int, string>();
        bool Member(int i, string name) => i >= 0 && i < code.Count && code[i].operand is MemberInfo m && m.Name == name;
        bool Read(int i) => (Member(i, nameof(BinaryReader.ReadInt32)) || Member(i, nameof(BinaryReader.ReadInt16))) &&
            ((MethodInfo)code[i].operand).DeclaringType == typeof(BinaryReader);
        void Expect(string site, int count, int expected)
        {
            if (count != expected) throw new InvalidOperationException($"{type.Name}.Import {site} matched {count}, expected {expected}.");
        }
        void Match(string site, string helper, int expected, Func<int, bool> pattern, string? before = null)
        {
            int end = before == null ? code.Count : code.FindIndex(c => c.operand is MemberInfo m && m.Name == before);
            int count = 0;
            for (int i = 3; i + 1 < end; i++)
            {
                if (!Read(i) || !pattern(i)) continue;
                insertions.Add(i, helper);
                count++;
            }
            Expect(site, count, expected);
        }
        void Field(string name, string helper, string before, int expected = 1) =>
            Match(name, helper, expected, i => code[i + 1].opcode == OpCodes.Stfld && Member(i + 1, name), before);
        void ArrayField(string name, int expected, string? before = null) => Match(name, nameof(Item), expected,
            i => code[i + 1].opcode == OpCodes.Stelem_I4 && Member(i - 3, name), before);

        if (type == typeof(GameHistoryData))
        {
            Match("techStates", nameof(Tech), 1, i => Member(i + 2, "get_techs") && Member(i + 4, "Select") &&
                Local(code[i + 1]) >= 0 && Local(code[i + 1]) == Local(code[i + 3]));
            Match("currentTech", nameof(Tech), 1, i => Member(i + 1, "set_currentTech"));
            Match("techQueue", nameof(Tech), 1, i => Member(i + 3, nameof(GameHistoryData.techStates)) && Member(i + 5, "ContainsKey") &&
                Local(code[i + 1]) >= 0 && Local(code[i + 1]) == Local(code[i + 4]));
            void Unlock(string field, string helper) => Match(field, helper, 1, i => Member(i + 3, field) && Member(i + 5, "Add") &&
                Local(code[i + 1]) >= 0 && Local(code[i + 1]) == Local(code[i + 4]));
            Unlock(nameof(GameHistoryData.recipeUnlocked), nameof(Recipe));
            Unlock(nameof(GameHistoryData.enemyDropItemUnlocked), nameof(Item));
            Unlock(nameof(GameHistoryData.tutorialUnlocked), nameof(Tutorial));
        }
        else if (type == typeof(AssemblerComponent) || type == typeof(LabComponent))
        {
            bool assembler = type == typeof(AssemblerComponent);
            Field("recipeId", nameof(Recipe), assembler ? "Select" : "get_matrixMode", assembler ? 2 : 1);
            if (!assembler) Field("techId", nameof(Tech), "get_matrixMode");
            ArrayField("needs", 2);
            // 从与执行缓存逐元素比较的分支反查保存数组的局部变量，避免把数量、增产点数和矩阵库存当编号。
            foreach (string field in new[] { "requires", "products" })
            {
                var arrays = new HashSet<int>();
                int comparisons = 0;
                for (int i = 5; i + 3 < code.Count; i++)
                {
                    if (!Member(i, field) || !Member(i - 1, "recipeExecuteData") || code[i - 3].opcode != OpCodes.Ldelem_I4 ||
                        code[i + 2].opcode != OpCodes.Ldelem_I4 || code[i + 3].opcode.FlowControl != FlowControl.Cond_Branch ||
                        Local(code[i - 4]) != Local(code[i + 1]) || Local(code[i - 5]) < 0) continue;
                    arrays.Add(Local(code[i - 5]));
                    comparisons++;
                }
                Expect(field + " comparisons", comparisons, assembler ? 2 : 1);
                Match(field, nameof(Item), assembler ? 3 : 1, i => code[i + 1].opcode == OpCodes.Stelem_I4 && arrays.Contains(Local(code[i - 3])));
            }
        }
        else if (type == typeof(StorageComponent) || type == typeof(DeliveryPackage))
        {
            string before = type == typeof(StorageComponent) ? "Select" : "count";
            Field("itemId", nameof(Item), before);
            if (type == typeof(StorageComponent)) Field("filter", nameof(Item), before);
        }
        else if (type == typeof(ControlPanelFilter)) ArrayField("itemsFilter", 1, "ValidateItemsFilter");
        else if (type == typeof(PowerGeneratorComponent))
        {
            // 旧版存档从已转换的 catalystId 推导 curCatalystId，只转换实际读取的编号。
            foreach (var field in new[] { "curFuelId", "fuelId", "catalystId", "curCatalystId", "productId" })
                Field(field, nameof(Item), "CheckOldVersionProductive");
        }
        else if (type == typeof(UnitComponent)) Field(nameof(UnitComponent.protoId), nameof(Item), nameof(UnitComponent.hatred));
        else if (type == typeof(LocalDisturbingWave)) Field(nameof(LocalDisturbingWave.protoId), nameof(Item), nameof(LocalDisturbingWave.center));
        else Field("protoId", nameof(Item), "ApplyConfigs");

        // 在 Read 返回值后插入，保留原指令上的标签和异常边界，其他分支跳过此转换。
        foreach (var pair in insertions.OrderByDescending(p => p.Key))
            code.Insert(pair.Key + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ImportIdTranspiler), pair.Value)));
        return code;
    }
}
