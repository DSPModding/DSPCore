using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void TechPageWithoutDatabaseRegression()
    {
        TechPageRuntime.ResetForTests();
        var savedTechs = LDB.techs;
        try
        {
            TechPageRuntime.Rebuild();
            LDB.techs = null!;

            // 科技数据库尚未建立时设置页面不能抛异常，且仍按对象跟踪最终页码。
            var tech = new TechProto { ID = 1500 };
            tech.SetPage(TechPage.Upgrade);
            Equal(1, TechPageRuntime.PageForProto(tech), "page choice survives a missing tech database");
            TechPageRuntime.Rebuild();
            Equal(0, TechPageRuntime.PageForId(1500), "page is not projected into a missing tech database");

            tech.SetPage(TechPage.Technology);
            Equal(0, TechPageRuntime.PageForProto(tech), "later page choice wins without the tech database");
        }
        finally
        {
            LDB.techs = savedTechs;
            TechPageRuntime.ResetForTests();
        }
    }

    private static void MatrixLateRegistrationRegression()
    {
        Matrices.ResetForTests();
        var savedIds = LabComponent.matrixIds;
        var savedTechIds = TechProto.matrixIds;
        var savedPoints = LabComponent.matrixPoints;
        var savedShader = (float[])LabComponent.matrixShaderStates.Clone();
        try
        {
            var lab = new LabComponent
            {
                id = 7,
                needs = new int[6],
                matrixServed = new int[6],
                matrixIncServed = new int[6]
            };
            lab.matrixServed[2] = 7200;
            lab.matrixIncServed[2] = 3600;

            var factorySystem = new FactorySystem { labPool = new LabComponent[8] };
            factorySystem.labPool[7] = lab;
            var factory = new PlanetFactory
            {
                entityPool = new EntityData[2],
                factorySystem = factorySystem
            };
            factory.entityPool[1] = new EntityData { id = 1, labId = 7 };

            // 模拟启动后的原版状态：静态表已初始化且只有六槽。
            MatrixRuntime.EnsureInitialized();
            False(MatrixRuntime.HasCustom, "no custom matrix before late registration");
            Equal(6, LabComponent.matrixIds.Length, "vanilla static matrix table length");
            Equal(6, factory.factorySystem!.labPool[7].matrixServed!.Length, "old lab keeps six stock slots");

            // 晚注册发生在 Tick/Import 之前；EntityFastFillIn 原版会按新 matrixIds 遍历旧六槽。
            Matrices.Register("mod.late", 6278, 0x112233FFu);
            MatrixRuntime.EnsureEntityLabResearchArrays(factory, 1);

            Equal(7, LabComponent.matrixIds.Length, "late matrix expands static table before the vanilla fill loop");
            LabComponent expanded = factory.factorySystem!.labPool[7];
            Equal(7, expanded.matrixServed!.Length, "old lab stock expands before vanilla fill");
            Equal(7, expanded.matrixIncServed!.Length, "old lab inc stock expands before vanilla fill");
            Equal(7, expanded.needs!.Length, "old lab needs expands before vanilla fill");
            Equal(7200, expanded.matrixServed[2], "existing served stock is preserved");
            Equal(3600, expanded.matrixIncServed[2], "existing inc stock is preserved");
            Equal(0, expanded.matrixServed[6], "new matrix slot starts empty");
            int total = 0, spray = 0;
            for (int i = 0; i < LabComponent.matrixIds.Length; i++)
            {
                total += expanded.matrixServed[i];
                spray += expanded.matrixIncServed[i];
            }
            Equal((7200, 3600), (total, spray), "fill traverses all slots without inventing stock or spray");

            expanded.matrixServed[6] = 10800;
            expanded.matrixIncServed[6] = 21600;
            Matrices.Register("mod.peer", 8812, 0x667788FFu);
            MatrixRuntime.EnsureEntityLabResearchArrays(factory, 1);
            MatrixRuntime.EnsureEntityLabResearchArrays(factory, 1);
            var reopened = factorySystem.labPool[7];
            Equal(6278, LabComponent.matrixIds[6], "first late matrix retains its slot");
            Equal(8812, LabComponent.matrixIds[7], "second owner gets next slot");
            SequenceEqual(new[] { 0, 0, 7200, 0, 0, 0, 10800, 0 }, reopened.matrixServed!, "repeat fill keeps vanilla and custom stocks separate");
            SequenceEqual(new[] { 0, 0, 3600, 0, 0, 0, 21600, 0 }, reopened.matrixIncServed!, "spray points stay with the correct matrix");

            // 无效实体、越界 labId 与空工厂必须安全跳过。
            MatrixRuntime.EnsureEntityLabResearchArrays(factory, 0);
            factory.entityPool[1].labId = factorySystem.labPool.Length;
            MatrixRuntime.EnsureEntityLabResearchArrays(factory, 1);
            Equal(10800, factorySystem.labPool[7].matrixServed![6], "out-of-range lab cannot touch last valid slot");
            MatrixRuntime.EnsureEntityLabResearchArrays(factory, 2);
            MatrixRuntime.EnsureEntityLabResearchArrays(null, 1);

            // 矩阵物品原型缺失时窗口初始化读取配方应为空而不是抛错。
            Equal<RecipeProto?>(null, MatrixRuntime.GetMatrixRecipe(null), "missing matrix proto has no recipe");
            var recipe = new RecipeProto { ID = 700 };
            var matrixProto = new ItemProto { ID = 6278, maincraft = recipe };
            True(ReferenceEquals(recipe, MatrixRuntime.GetMatrixRecipe(matrixProto)), "present matrix proto keeps its recipe");
        }
        finally
        {
            Matrices.ResetForTests();
            LabComponent.matrixIds = savedIds;
            TechProto.matrixIds = savedTechIds;
            LabComponent.matrixPoints = savedPoints;
            LabComponent.matrixShaderStates = savedShader;
        }
    }
}
