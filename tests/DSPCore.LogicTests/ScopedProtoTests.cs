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
            True(ReferenceEquals(guide, a.GetData(CoreDataPhase.DataFinalFixes).RegisterTutorial(guide, "guide")), "same tutorial returned");
            b.GetData().RegisterTutorial(new ProtoStableId("guide", 9502), stable);
            Equal(9502, stable.ID, "stable tutorial receives its preferred ID immediately");
            var item = new ItemProto { ID = 9503 };
            b.GetData(CoreDataPhase.DataUpdates).RegisterItem(item, "part");
            var tech = new TechProto();
            True(ReferenceEquals(tech, a.GetData().RegisterTech("guide", tech)), "same tech returned");
            b.GetData().RegisterTech("guide", new TechProto());
            True(ProtoIds.TryGetTechId("proto.a:guide", out var techA) && techA == tech.ID, "bound tech ID");
            True(ProtoIds.TryGetTechId("proto.b:guide", out var techB) && techB != techA, "independent tech IDs");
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

            var machines = a.RegisterModule("machines", "Machines", configure: b => b.Priority(100));
            Equal("proto.a.machines", machines, "module identity");
            Equal("proto.b.machines", b.RegisterModule("machines", "Machines"), "independent module");
            var compat = a.RegisterModule("compat", "Compatibility", configure: b => b.After(machines, "external.module"));
            True(Modules.TryGet("proto.a.compat", out var module), "module registered");
            Equal(compat, module.Id, "module identity");
            True(module.Dependencies!.SequenceEqual(new[] { machines, "external.module" }), "dependency IDs unchanged");
            Reject<ArgumentException>(() => a.RegisterModule(" ", "Invalid"));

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
