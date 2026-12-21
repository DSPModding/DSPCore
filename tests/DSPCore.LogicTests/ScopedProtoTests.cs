using System;
using System.Collections.Generic;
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
            var second = b.GetData().RegisterTech("guide", new TechProto());
            var updates = b.GetData(CoreDataPhase.DataUpdates);
            True(ReferenceEquals(second, updates.GetTech("guide")), "local lookup selects B despite A registering first");
            True(ReferenceEquals(tech, updates.GetTech("proto.a:guide")), "qualified lookup preserves the author's object");
            updates.GetTech("proto.a:guide")!.Name = "Shared guide";
            Equal("Shared guide", tech.Name, "mutation reaches author");
            False(second.Name == "Shared guide", "same local key stays independent");
            True(ProtoIds.TryGetTechId("proto.a:guide", out var techA) && techA == tech.ID, "bound tech ID");
            True(ProtoIds.TryGetTechId("proto.b:guide", out var techB) && techB == second.ID && techB != techA, "independent tech IDs");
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

            var calls = new List<string>();
            a.RegisterModule("consumer", "Consumer", () => calls.Add("consumer"), o => o.After(machines));
            a.RegisterModule("machines", "Machines", () => calls.Add("producer"));
            DspCore.Modules.InitializeAll();
            DspCore.Modules.InitializeAll();
            SequenceEqual(new[] { "producer", "consumer" }, calls, "replacement before init keeps dependencies and does not double run");

            var error = a.ReportError("Example", "message", "trace");
            var exception = b.ReportException(new InvalidOperationException("failure"));
            Equal("proto.a", error.OwnerModGuid, "error owner");
            Equal("proto.b", exception.OwnerModGuid, "exception owner");
            var reports = Errors.GetReports();
            Equal(1, reports.Count(r => r.Equals(error)), "report appears once");
            Equal(1, reports.Count(r => r.Equals(exception)), "exception appears once");
            DspCore.ResetForTests();
            False(ProtoIds.TryGetTechId("proto.b:guide", out _), "next session drops forward lookup");
            False(ProtoIds.TryGetStableKey(ProtoKind.Tech, techA, out _), "next session drops reverse lookup");
            False(Modules.TryGet(compat, out _), "module ownership ends with session");
            False(Errors.GetReports().Any(), "reports cannot leak to later session");
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }
}
