using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ScopedProtoTests()
    {
        DspCore.ResetForTests();
        try
        {
            var a = DspCore.Bind("proto.a", ModKind.Standard);
            var b = DspCore.Bind("proto.b", ModKind.Standard);
            var guide = new TutorialProto { ID = 9501 };
            var stable = new TutorialProto();
            True(ReferenceEquals(guide, a.RegisterTutorial(guide, CoreDataPhase.DataFinalFixes, "guide")), "same tutorial returned");
            b.RegisterTutorial(stable, ProtoStableId.Of("guide", 9502));
            var item = new ItemProto { ID = 9503 };
            b.RegisterItem(item, CoreDataPhase.DataUpdates, "part");
            var tech = new TechProto();
            True(ReferenceEquals(tech, a.RegisterTech(tech, ProtoStableId.Of("guide"))), "same tech returned");
            b.RegisterTech(new TechProto(), ProtoStableId.Of("guide"));
            True(ProtoIds.TryResolveTechId("proto.a:guide", out var techA) && techA == tech.ID, "bound tech ID");
            True(ProtoIds.TryResolveTechId("proto.b:guide", out var techB) && techB != techA, "independent tech IDs");
            True(ProtoIds.TryGetStableKey(ProtoKind.Tech, techA, out var key) && key == "proto.a:guide", "reverse lookup");
            var entries = DspCore.ProtoRegistration.GetAll();
            var first = entries.Single(x => x.Proto == guide);
            Equal("proto.a", first.OwnerModGuid, "tutorial owner");
            Equal(CoreDataPhase.DataFinalFixes, first.Phase, "tutorial phase");
            Equal("proto.b", entries.Single(x => x.Proto == stable).OwnerModGuid, "stable tutorial owner");
            var part = entries.Single(x => x.Proto == item);
            Equal("proto.b", part.OwnerModGuid, "typed item owner");
            Equal(ProtoKind.Item, part.Kind, "typed item kind");
            Equal("part", part.Purpose, "typed item purpose");

            var machines = a.RegisterModule("machines", "Machines", null, priority: 100);
            Equal("proto.a.machines", machines, "module identity");
            Equal("proto.b.machines", b.RegisterModule("machines", "Machines", null), "independent module");
            var compat = a.RegisterModule("compat", "Compatibility", null, dependencies: new[] { machines, "external.module" });
            True(Modules.TryGet("proto.a.compat", out var module), "module registered");
            Equal(compat, module.Id, "module identity");
            True(module.Dependencies!.SequenceEqual(new[] { machines, "external.module" }), "dependency IDs unchanged");
            Reject<ArgumentException>(() => a.RegisterModule(" ", "Invalid", null));

            var error = a.ReportError("Example", "message", "trace");
            var exception = b.ReportException(new InvalidOperationException("failure"));
            Equal("proto.a", error.OwnerModGuid, "error owner");
            Equal("proto.b", exception.OwnerModGuid, "exception owner");
            True(Errors.GetReports().Contains(error) && Errors.GetReports().Contains(exception), "both reports recorded");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
