using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void BuildingWindowTests()
    {
        UiWindowManager.FreeAllWindows();
        var a = DspCore.Bind("windows.a", ModKind.Standard);
        var b = DspCore.Bind("windows.b", ModKind.Standard);
        try
        {
            UiWindowManager.InitAllWindows();
            Reject<ArgumentException>(() => a.CreateWindow<UiWindow>(" "));
            Reject<ArgumentException>(() => a.BindBuildingWindow<UiWindow>(" ", (_, _, _) => { }));
            Reject<ArgumentNullException>(() => a.BindBuildingInspector<InspectorStub>(null!));
            var lower = a.CreateWindow<UiWindow>("shared");
            var top = b.CreateWindow<ThrowingCloseWindow>("shared");
            lower.Open();
            top.Open();
            False(UiWindowManager.TryCloseForInventory(true, true, false), "typing bypasses E");
            False(UiWindowManager.TryCloseForInventory(true, false, true), "vanilla keeps E");
            False(UiWindowManager.TryCloseForInventory(false, false, false), "stopped game keeps E");
            Equal(0, top.CloseCalls, "priority checks leave both windows alone");
            True(UiWindowManager.TryCloseForInventory(true, false, false), "E suppresses the inventory toggle");
            Equal(1, top.CloseCalls, "only the top window receives E");
            True(lower.active, "lower window stays open");
            Equal("windows.b", DspCore.Errors.GetReports()[0].OwnerModGuid, "same window name preserves owner");
            True(DspCore.Errors.GetReports()[0].Message.Contains("shared"), "failure identifies the window");
            UiWindowManager.DestroyWindow(top);
            lower.Close();
            False(UiWindowManager.TryCloseForInventory(true, false, false), "unclaimed E opens the backpack");

            var opened = new List<UiWindow>();
            using var first = a.BindBuildingWindow<UiWindow>("mill", (window, _, _) => opened.Add(window));
            using var second = b.BindBuildingWindow<UiWindow>("mill", (_, _, _) => throw new InvalidOperationException("bad binding"));
            var mill = new ItemProto();
            var other = new ItemProto();
            a.RegisterItem(mill, ProtoStableId.Of("mill"));
            b.RegisterItem(other, ProtoStableId.Of("mill"));
            var factory = new PlanetFactory { entityPool = [default, new() { id = 1, protoId = mill.ID },
                new() { id = 2, protoId = mill.ID }, new() { id = 3, protoId = other.ID }, new() { id = 4, protoId = 2303 }] };
            var host = new InspectorStub();
            host._Open();
            var removed = new List<int>();
            RectTransform? panel = null;
            using var mount = b.BindBuildingInspector<InspectorStub>((inspector, root, _, id) =>
            {
                True(ReferenceEquals(inspector.transform, root.parent), "panel belongs to the vanilla inspector");
                panel = root;
                return () => removed.Add(id);
            });
            void Inspect(int id) => BuildingWindowRuntime.Inspect(factory, id, host);
            Inspect(1);
            Inspect(1);
            Equal(1, opened.Count, "repeated selection creates a single window");
            True(opened[0].active, "binding opens its window");
            var old = panel!;
            Inspect(2);
            True(opened[0].destroyed && opened[1].active, "same proto on a new entity replaces the window");
            False(old.gameObject.activeSelf, "stale panel hidden immediately");
            Equal("1", string.Join(",", removed), "old cleanup runs once");
            BuildingWindowRuntime.Remove(new PlanetFactory(), 2);
            BuildingWindowRuntime.Remove(factory, 1);
            True(opened[1].active, "late or foreign removal preserves current selection");
            BuildingWindowRuntime.Remove(factory, 2);
            True(opened[1].destroyed && host.active, "dismantle releases only mod content");
            Inspect(3);
            Equal(2, opened.Count, "other owner's stable key cannot match");
            Equal("windows.b", DspCore.Errors.GetReports()[1].OwnerModGuid, "failed binding attributed to owner");
            Inspect(4);
            Equal(2, opened.Count, "vanilla proto has no dedicated window");
            host._Close();
            BuildingWindowRuntime.Tick(factory);
            Equal("1,2,3,4", string.Join(",", removed), "closing the vanilla inspector releases its panel");
            host._Open();
            Inspect(1);
            UiWindowManager.FreeAllWindows();
            True(opened[2].destroyed, "UI teardown destroys the active window");
            Equal("1,2,3,4,1", string.Join(",", removed), "UI teardown releases the active panel");
            UiWindowManager.InitAllWindows();
            using var reentrant = a.BindBuildingInspector<InspectorStub>((_, _, _, id) =>
            {
                if (id == 1) Inspect(2);
                return () => removed.Add(-id);
            });
            Inspect(1);
            True(opened[3].destroyed && opened[4].active, "nested selection survives outer cleanup");
            Equal(-1, removed[removed.Count - 1], "late cleanup returned by stale mount runs immediately");
            host._Destroy();
            BuildingWindowRuntime.Tick(factory);
            True(opened[4].destroyed, "host destruction releases connected window");
            Equal(-2, removed[removed.Count - 1], "host destruction releases the new panel");

            reentrant.Dispose();
            host = new InspectorStub();
            host._Open();
            Inspect(2);
            using var reopen = a.BindBuildingInspector<InspectorStub>((_, _, _, id) => () =>
            {
                if (id == 2) Inspect(1);
            });
            UiWindowManager.CloseFunctionalWindows();
            True(opened[5].destroyed && opened[6].active, "unmount can open a new window during close-all");
            var attached = panel!;
            int frees = 0;
            opened[6].OnFree += () => { frees++; first.Dispose(); };
            UiWindowManager.DestroyWindow(opened[6]);
            Equal(1, frees, "disposing the binding from OnFree cannot free the same window twice");
            first.Dispose();
            True(opened[6].destroyed && attached.gameObject.activeSelf, "disposal affects only its own registration");
            Inspect(int.MaxValue);
            False(attached.gameObject.activeSelf, "invalid selection clears the remaining panel");
        }
        finally { UiWindowManager.FreeAllWindows(); }
    }

    private sealed class InspectorStub : ManualBehaviour { }
}
