using System;
using System.Reflection.Emit;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ResearchChainTests()
    {
        Matrices.ResetForTests();
        try
        {
            var firstMod = DspCore.Bind("research.a", ModKind.Standard);
            var a = firstMod.TestPhase();
            var secondMod = DspCore.Bind("research.b", ModKind.Standard);
            var b = secondMod.TestPhase();
            var first = a.CreateItem("lab").ResearchSpeedMultiplier(1.5f).ResearchSpeedMultiplier(1.5f);
            var second = b.CreateItem("lab").ResearchSpeedMultiplier(2f);
            Reject<InvalidOperationException>(() => first.ResearchSpeedMultiplier(3));
            Reject<ArgumentOutOfRangeException>(() => second.ResearchSpeedMultiplier(float.PositiveInfinity));
            var tech = a.CreateTech("after").PreTech("research.b:before").Matrix(8801, 1).Proto;
            var parent = b.CreateTech("before").Proto;
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
            ProtoRegistrationRuntime.RebuildDerivedCaches();
            var system = new FactorySystem { factory = new PlanetFactory { entityPool = [default,
                new() { id = 1, labId = 2, protoId = first.Id, modelIndex = 1001 }] } };
            var lab = new LabComponent { id = 2, entityId = 1 };
            ref var entity = ref system.factory.entityPool[1];
            False(Matrices.HasCustom, "lab declarations do not add matrices");
            Equal(6f, Matrices.ResearchSpeed(4, system, ref lab), "item rate before any matrix registration");
            entity.protoId = second.Id;
            Equal(8f, Matrices.ResearchSpeed(4, system, ref lab), "same model, different mod and item");
            entity.protoId = 2901;
            Equal(4f, Matrices.ResearchSpeed(4, system, ref lab), "unconfigured vanilla lab");
            DspCore.Bind("research", ModKind.Standard).SetResearchSpeedMultiplier(1001, 3f);
            Equal(12f, Matrices.ResearchSpeed(4, system, ref lab), "legacy model fallback");
            entity.protoId = first.Id;
            var matrix = secondMod.RegisterMatrix(8801, new UnityEngine.Color32(0x10, 0x20, 0x30, 0xFF));
            MatrixRuntime.EnsureInitialized();
            matrix.SetShaderState(0.75f);
            Equal(matrix.Index + 1, MatrixRuntime.ProductShaderSlot(8801), "late matrix shader slot");
            Equal(0.75f, LabComponent.matrixShaderStates[matrix.Index + 1], "late shader declaration refreshes the production table");
            True(MatrixRuntime.TryGetColorRgba(matrix.Index, out uint color) && color == 0x102030FFu, "progress bar color independent of shader");
            Equal(6f, Matrices.ResearchSpeed(4, system, ref lab), "item overrides model after matrix refresh");
            lab.id++;
            Equal(4f, Matrices.ResearchSpeed(4, system, ref lab), "reused lab slot");

            bool unlocked = false;
            int firstCalls = 0, secondCalls = 0;
            using var subscription = firstMod.OnTechUnlocked((id, level, direct) =>
            {
                firstCalls++;
                unlocked = id == parent.ID && level == 2 && direct;
            });
            using var observer = secondMod.OnTechUnlocked((_, _, _) => secondCalls++);
            TechPageRuntime.NotifyUnlock(tech.ID, 2, true);
            int installs = 0;
            TechPageRuntime.OnFirstNodeRefresh(() => installs++);
            Equal(1, installs, "unlock subscription before startup installs history hook");
            tech.VisibleWhen(_ => unlocked);
            var node = new UITechNode { techProto = tech };
            bool visible = true;
            False(TechVisibilityPatch.Prefix(node, ref visible), "custom node visibility");
            False(visible || node.active, "hidden before history notification");
            False(TechPageRuntime.ConnectionVisible(tech, true), "hide even an unlocked target's arrow");
            True(TechPageRuntime.ConnectionVisible(parent, true), "vanilla sibling stays visible");
            False(TechPageRuntime.ConnectionVisible(parent, false), "vanilla hidden sibling stays hidden");
            var source = new UITechNode { techProto = new TechProto { postTechArray = [tech, parent] },
                connGroup = (UnityEngine.RectTransform)new UnityEngine.GameObject().transform };
            UnityEngine.RectTransform[] arrows = [(UnityEngine.RectTransform)new UnityEngine.GameObject().transform,
                (UnityEngine.RectTransform)new UnityEngine.GameObject().transform];
            arrows[0].gameObject.SetActive(false);
            TechVisibilityPatch.RefreshGroup(source, arrows);
            True(source.connGroup.gameObject.activeSelf, "visible sibling keeps shared stem");
            arrows[1].gameObject.SetActive(false);
            TechVisibilityPatch.RefreshGroup(source, arrows);
            False(source.connGroup.gameObject.activeSelf, "no dangling stem when both branches are hidden");
            TechPageRuntime.NotifyUnlock(parent.ID, 2, true);
            TechVisibilityPatch.Prefix(node, ref visible);
            True(visible && node.active, "history notification while tree closed reveals node");
            True(TechPageRuntime.ConnectionVisible(tech, false), "show the arrow despite vanilla restrictions");
            arrows[0].gameObject.SetActive(true);
            TechVisibilityPatch.RefreshGroup(source, arrows);
            True(source.connGroup.gameObject.activeSelf, "unlock restores shared stem");
            SequenceEqual(new[] { parent }, tech.preTechArray, "visibility leaves resolved prerequisites intact");
            subscription.Dispose();
            TechPageRuntime.NotifyUnlock(tech.ID, 1, false);
            Equal(2, firstCalls, "disposed owner stops receiving history events");
            Equal(3, secondCalls, "peer still receives every unlock once");
            True(TechPageRuntime.ConnectionVisible(tech, false), "last observed unlock remains effective");
            VerifyConnectionBranches();
        }
        finally { Matrices.ResetForTests(); }
    }

    private static void VerifyConnectionBranches()
    {
        var skip = new object();
        HarmonyLib.CodeInstruction[] code = [
            new(OpCodes.Stloc_S, 16), new(OpCodes.Stloc_S, 18), new(OpCodes.Ldloc_S, 17),
            new(OpCodes.Brtrue_S, new object()), new(OpCodes.Ldloc_S, 18), new(OpCodes.Brfalse, skip),
            new(OpCodes.Stloc_S, 33), new(OpCodes.Stloc_S, 35), new(OpCodes.Ldarg_0),
            new(OpCodes.Ldloc_S, 34), new(OpCodes.Ldloc_S, 35), new(OpCodes.Or)];
        var patched = TechVisibilityPatch.RewriteConnections(code);
        Equal(2, patched.FindAll(i => i.opcode == OpCodes.Call).Count, "layout and arrow gates both filtered");
        True(patched.Exists(i => i.opcode == OpCodes.Brfalse && i.operand == skip), "layout skip target retained");
        Reject<InvalidOperationException>(() => TechVisibilityPatch.RewriteConnections([]));
    }
}
