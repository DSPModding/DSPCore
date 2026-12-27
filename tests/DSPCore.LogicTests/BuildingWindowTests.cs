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
            Reject<ArgumentOutOfRangeException>(() => a.BindBuildingWindow<UiWindow>(0, (_, _, _) => { }));
            Reject<ArgumentOutOfRangeException>(() => a.BindBuildingWindow<UiWindow>(12000, (_, _, _) => { }));
            Reject<ArgumentNullException>(() => a.BindBuildingWindow<UiWindow>(2303, null!));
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
            var bindings = new List<(PlanetFactory Factory, int Id, bool WasOpen)>();
            using var first = a.BindBuildingWindow<UiWindow>("mill", (window, planet, id) =>
            {
                bindings.Add((planet, id, window.active));
                opened.Add(window);
            });
            UiWindow? failed = null;
            using var second = b.BindBuildingWindow<UiWindow>("mill", (window, _, _) =>
            {
                failed = window;
                throw new InvalidOperationException("bad binding");
            });
            UiWindow? foreign = null;
            using var crossMod = a.BindBuildingWindow<UiWindow>("windows.b:mill", (window, _, _) => foreign = window);
            int missing = 0;
            using var unresolved = a.BindBuildingWindow<UiWindow>("absent.mod:mill", (_, _, _) => missing++);
            var mill = new ItemProto();
            var other = new ItemProto();
            a.TestPhase().RegisterItem("mill", mill);
            b.TestPhase().RegisterItem("mill", other);
            var factory = new PlanetFactory { entityPool = [default, new() { id = 1, protoId = mill.ID },
                new() { id = 2, protoId = mill.ID }, new() { id = 3, protoId = other.ID }, new() { id = 4, protoId = 2303 }] };
            var host = new InspectorStub();
            host._Open();
            var removed = new List<int>();
            RectTransform? panel = null;
            var mounts = new List<(InspectorStub Inspector, PlanetFactory Factory, int Id)>();
            using var mount = b.BindBuildingInspector<InspectorStub>((inspector, root, planet, id) =>
            {
                mounts.Add((inspector, planet, id));
                panel = root;
                return () => removed.Add(id);
            });
            void Inspect(int id) => BuildingWindowRuntime.Inspect(factory, id, host);
            Inspect(1);
            Inspect(1);
            Equal(1, opened.Count, "repeated selection creates a single window");
            True(opened[0].active, "binding opens its window");
            var old = panel!;
            Equal(1, mounts.Count, "duplicate selection mounts one inspector panel");
            Equal((host, factory, 1), mounts[0], "inspector receives the same selection as the window");
            True(ReferenceEquals(host.transform, old.parent), "panel belongs to the selected vanilla inspector");
            Inspect(2);
            True(opened[0].destroyed && opened[1].active, "same proto on a new entity replaces the window");
            False(old.gameObject.activeSelf, "stale panel hidden immediately");
            Equal("1", string.Join(",", removed), "old cleanup runs once");
            BuildingWindowRuntime.Remove(new PlanetFactory(), 2);
            BuildingWindowRuntime.Remove(factory, 1);
            True(opened[1].active, "late or foreign removal preserves current selection");
            BuildingWindowRuntime.Remove(factory, 2);
            True(opened[1].destroyed && host.active, "dismantle releases only mod content");
            BuildingWindowRuntime.Remove(factory, 2);
            Equal("1,2", string.Join(",", removed), "duplicate dismantle cannot unmount twice");
            Equal((factory, 1, false), bindings[0], "first building is bound before opening");
            Equal((factory, 2, false), bindings[1], "replacement receives the new entity before opening");
            True(foreign == null, "qualified key ignores the caller's same-named building");
            Inspect(3);
            Equal(2, opened.Count, "other owner's stable key cannot match");
            Equal("windows.b", DspCore.Errors.GetReports()[1].OwnerModGuid, "failed binding attributed to owner");
            True(failed is { destroyed: true } && host.active && panel!.gameObject.activeSelf,
                "failed window is destroyed without taking down the vanilla inspector or its extension");
            True(foreign is { active: true } && ReferenceEquals(a, foreign.Owner),
                "a deferred cross-mod match opens under the subscriber even if the target owner's callback fails");
            Equal(0, missing, "an absent target never falls back to a local item");
            Inspect(4);
            Equal(2, opened.Count, "vanilla proto has no dedicated window");
            True(foreign!.destroyed, "switching to a vanilla building releases the cross-mod window");
            var vanilla = new List<UiWindow>();
            using var numeric = b.BindBuildingWindow<UiWindow>(2303, (window, planet, id) =>
            {
                vanilla.Add(window);
                bindings.Add((planet, id, window.active));
            });
            Inspect(4);
            Equal(1, vanilla.Count, "a late numeric binding attaches once to the current vanilla selection");
            Equal((factory, 4, false), bindings[2], "item ID matches the prototype and passes the entity ID before opening");
            True(vanilla[0].active && ReferenceEquals(b, vanilla[0].Owner), "numeric binding retains its owner");
            host._Close();
            BuildingWindowRuntime.Tick(factory);
            True(vanilla[0].destroyed, "closing the host releases the numeric window");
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
            int beforeSwitch = removed.Count;
            var neighbour = new PlanetFactory { entityPool = [default, new() { id = 1, protoId = mill.ID }] };
            BuildingWindowRuntime.Inspect(neighbour, 1, host);
            True(!attached.gameObject.activeSelf && panel!.gameObject.activeSelf, "same entity ID on another planet replaces the panel");
            Equal(beforeSwitch + 1, removed.Count, "planet switch unmounts once");
            Equal((host, neighbour, 1), mounts[mounts.Count - 1], "new panel receives the destination planet");
            Equal(7, opened.Count, "disposed window binding cannot reactivate on another planet");
            attached = panel!;
            BuildingWindowRuntime.Remove(factory, 1);
            True(attached.gameObject.activeSelf, "late removal on the old planet cannot detach the new panel");
            Inspect(int.MaxValue);
            False(attached.gameObject.activeSelf, "invalid selection clears the remaining panel");
            Equal(1, vanilla.Count, "unrelated mod buildings cannot trigger the numeric binding");
            Inspect(4);
            Equal(2, vanilla.Count, "the numeric binding survives UI recreation");
            numeric.Dispose();
            numeric.Dispose();
            True(vanilla[1].destroyed && host.active && panel!.gameObject.activeSelf,
                "numeric unregistration releases only its own window");
        }
        finally { UiWindowManager.FreeAllWindows(); }
    }

    private sealed class InspectorStub : ManualBehaviour { }
}
