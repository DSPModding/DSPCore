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
            var a = DspCore.Mod("proto.a", ModKind.Standard, "alpha");
            var b = DspCore.Mod("proto.b", ModKind.Standard, "beta");
            var guide = new TutorialProto { ID = 9501 };
            var stable = new TutorialProto();
            True(ReferenceEquals(guide, a.RegisterTutorial(guide, CoreDataPhase.DataFinalFixes, "guide")), "same tutorial returned");
            b.RegisterTutorial(stable, ProtoStableId.Of("guide", 9502));
            var item = new ItemProto { ID = 9503 };
            b.RegisterProto(typeof(ItemProto), item, CoreDataPhase.DataUpdates, ProtoKind.Item, "part");
            var entries = ProtoRegistration.GetAll();
            var first = entries.Single(x => x.Proto == guide);
            Equal("proto.a", first.OwnerModGuid, "tutorial owner");
            Equal(CoreDataPhase.DataFinalFixes, first.Phase, "tutorial phase");
            Equal("proto.b", entries.Single(x => x.Proto == stable).OwnerModGuid, "stable tutorial owner");
            var part = entries.Single(x => x.Proto == item);
            Equal("proto.b", part.OwnerModGuid, "generic owner");
            Equal(ProtoKind.Item, part.Kind, "generic kind");
            Equal("part", part.Purpose, "generic purpose");

            var machines = a.RegisterFeature("machines", "Machines", null, priority: 100);
            Equal("proto.a.machines", machines, "feature identity");
            Equal("proto.b.machines", b.RegisterFeature("machines", "Machines", null), "independent feature");
            var compat = a.RegisterModule("compat", "Compatibility", null, new[] { machines, "external.module" });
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
