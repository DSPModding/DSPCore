using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

internal static class BuildingWindowRuntime
{
    private static readonly List<Binding> Bindings = new();
    private static Selection? current;
    internal static bool HasBindings => Bindings.Count != 0;

    private sealed class Selection(PlanetFactory factory, int id, int proto, ManualBehaviour? inspector)
    {
        internal readonly PlanetFactory Factory = factory;
        internal readonly int Id = id;
        internal readonly int Proto = proto;
        internal readonly ManualBehaviour? Inspector = inspector;
        internal readonly List<Attachment> Attachments = new();
        internal readonly List<Binding> ClosedWindows = new();

        internal void Report(Binding binding, string stage, Exception ex) =>
            UiWindowManager.ReportFailure(binding.Owner, binding.Name, stage, ex,
                new ErrorDiagnosticContext(PlanetId: Factory.planet?.id, EntityId: Id, ProtoId: Proto));
    }

    private sealed class Binding(ModContext owner, string name, Action<Selection, Attachment> attach) : IDisposable
    {
        internal readonly ModContext Owner = owner;
        internal readonly string Name = name;
        internal bool Disposed { get; private set; }

        internal void Attach(Selection selection)
        {
            if (Disposed || current != selection) return;
            var item = new Attachment(this);
            try { attach(selection, item); }
            catch (Exception ex)
            {
                selection.Report(this, "binding", ex);
                item.Release(selection);
                return;
            }
            // A mount callback can change the selection or dispose its own registration.
            if (Disposed || current != selection) item.Release(selection);
            else if (item.Window != null || item.Panel != null) selection.Attachments.Add(item);
        }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            Bindings.Remove(this);
            var selection = current;
            if (selection == null) return;
            selection.ClosedWindows.Remove(this);
            for (int i = 0; i < selection.Attachments.Count; i++)
            {
                var item = selection.Attachments[i];
                if (item.Binding != this) continue;
                selection.Attachments.RemoveAt(i);
                item.Release(selection);
                break;
            }
            if (!HasBindings && current == selection) Clear();
        }
    }

    private sealed class Attachment(Binding binding)
    {
        internal readonly Binding Binding = binding;
        internal UiWindow? Window;
        internal GameObject? Panel;
        internal Action? Cleanup;

        internal bool IsAlive => Window is null ? Panel != null : Window != null && !Window.destroyed && Window.active;

        internal void Release(Selection selection)
        {
            if (!ReferenceEquals(Window, null)) UiWindowManager.DestroyWindow(Window);
            try { Cleanup?.Invoke(); }
            catch (Exception ex) { selection.Report(Binding, "unmount", ex); }
            finally
            {
                if (Panel != null)
                {
                    Panel.SetActive(false);
                    UnityEngine.Object.Destroy(Panel);
                }
            }
        }
    }

    internal static IDisposable RegisterWindow<T>(ModContext mod, int itemId, Action<T, PlanetFactory, int> bind)
        where T : UiWindow => RegisterWindow(mod, "building-id-" + itemId, proto => proto == itemId, bind);

    internal static IDisposable RegisterWindow<T>(ModContext mod, string key, Action<T, PlanetFactory, int> bind)
        where T : UiWindow => RegisterWindow(mod, "building-" + key, proto =>
            ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, mod.Guid, key, out var id) && id == proto, bind);

    private static IDisposable RegisterWindow<T>(ModContext mod, string name, Func<int, bool> matches,
        Action<T, PlanetFactory, int> bind) where T : UiWindow
    {
        return Register(new Binding(mod, name, (selection, item) =>
        {
            if (!matches(selection.Proto)) return;
            var window = UiWindowManager.CreateWindow<T>(mod, name, "");
            item.Window = window;
            if (current != selection || item.Binding.Disposed || window == null || window.destroyed) return;
            bind(window, selection.Factory, selection.Id);
            if (current == selection && !item.Binding.Disposed && window != null && !window.destroyed) window.Open();
        }));
    }

    internal static IDisposable RegisterInspector<T>(ModContext mod, Func<T, RectTransform, PlanetFactory, int, Action?> mount)
        where T : ManualBehaviour
    {
        return Register(new Binding(mod, typeof(T).Name, (selection, item) =>
        {
            if (selection.Inspector is not T inspector || !inspector || !inspector.active || inspector.destroyed) return;
            var panel = new GameObject(mod.Guid + "-inspector", typeof(RectTransform));
            item.Panel = panel;
            var root = (RectTransform)panel.transform;
            root.SetParent(inspector.transform, false);
            item.Cleanup = mount(inspector, root, selection.Factory, selection.Id);
        }));
    }

    private static IDisposable Register(Binding binding)
    {
        Bindings.Add(binding);
        if (current != null) binding.Attach(current);
        return binding;
    }

    internal static void Inspect(PlanetFactory? factory, int id, ManualBehaviour? inspector)
    {
        if (!HasBindings || factory == null || !TryGetProto(factory, id, out int proto))
        {
            Clear();
            return;
        }
        if (current != null && current.Factory == factory && current.Id == id && current.Proto == proto &&
            ReferenceEquals(current.Inspector, inspector))
        {
            var existing = current;
            ReleaseClosed(existing);
            if (current != existing || existing.ClosedWindows.Count == 0) return;
            // A fresh inspection reopens closed windows without remounting the surviving inspectors.
            var closed = existing.ClosedWindows.ToArray();
            existing.ClosedWindows.Clear();
            foreach (var binding in closed) binding.Attach(existing);
            return;
        }
        var selection = new Selection(factory, id, proto, inspector);
        var bindings = Bindings.ToArray();
        Replace(selection);
        foreach (var binding in bindings) binding.Attach(selection);
    }

    private static bool TryGetProto(PlanetFactory factory, int id, out int proto)
    {
        proto = 0;
        var pool = factory.entityPool;
        if (id <= 0 || pool == null || id >= pool.Length || pool[id].id != id) return false;
        proto = pool[id].protoId;
        return proto > 0;
    }

    internal static void Tick(PlanetFactory? factory)
    {
        var selection = current;
        if (selection == null) return;
        var inspector = selection.Inspector;
        if (factory == null || factory != selection.Factory || !TryGetProto(factory, selection.Id, out int proto) ||
            proto != selection.Proto || (inspector is not null && (inspector == null || inspector.destroyed || !inspector.active)))
        {
            Clear();
            return;
        }
        ReleaseClosed(selection);
    }

    private static void ReleaseClosed(Selection selection)
    {
        for (int i = 0; current == selection && i < selection.Attachments.Count;)
        {
            var item = selection.Attachments[i];
            if (item.IsAlive)
            {
                i++;
                continue;
            }
            selection.Attachments.RemoveAt(i);
            if (item.Window is not null) selection.ClosedWindows.Add(item.Binding);
            item.Release(selection);
        }
    }

    internal static void Remove(PlanetFactory factory, int id)
    {
        if (current != null && current.Factory == factory && current.Id == id) Clear();
    }

    internal static void Clear() => Replace(null);

    private static void Replace(Selection? next)
    {
        var previous = current;
        current = next;
        if (previous == null) return;
        foreach (var item in previous.Attachments) item.Release(previous);
    }
}
